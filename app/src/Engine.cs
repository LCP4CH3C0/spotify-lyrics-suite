using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace SpotifyLyrics
{
    public enum Problem { Elevated, NoSpotify, NotLoggedIn, Download, SpicetifyInstall, Patch, Restore, SpotifyOpen, Busy, NothingInstalled, SpotifyDownload, SpotifySetup, StoreStays }
    public enum Step { Checking, Downloading, InstallingSpicetify, Preparing, ClosingSpotify, Patching, Removing, Restoring, Repairing, DownloadingSpotify, InstallingSpotify, RemovingStore }
    public enum SpotifyKind { None, Site, Store }

    public sealed class EngineException : Exception
    {
        public readonly Problem Problem;
        public EngineException(Problem problem, string detail = null, Exception inner = null) : base(detail ?? problem.ToString(), inner) { Problem = problem; }
    }

    public sealed class Status
    {
        public SpotifyKind Kind;
        public bool LoggedIn;
        public string SpotifyVersion;
        public List<string> Installed = new List<string>();
        /// <summary>Installed, but not in the files Spotify loads: it was updated or reinstalled.</summary>
        public bool Lost;
        public bool AutoRepair;
        public DateTime? LastCheck;
        public bool LastCheckOk;
    }

    public sealed class RepairResult { public bool Acted; public bool Ok; public string Message; }

    /// <summary>
    /// Installs, repairs and removes the extensions. The same rules as scripts/install.ps1,
    /// repair.ps1 and uninstall.ps1, and it takes over what those scripts installed.
    /// </summary>
    public sealed class Engine
    {
        // Files that the scripts, and Lyrics Color 1.1.0 and older, leave next to the
        // Spicetify config. The app replaces all of them.
        private static readonly string[] ScriptFiles =
        {
            "spotify-lyrics-uninstall.ps1", "spotify-lyrics-uninstall-all.cmd", "spotify-lyrics-repair.ps1",
            "lyrics-color-uninstall.cmd", "lyrics-study-uninstall.cmd", "audio-visualizer-uninstall.cmd",
            "lyrics-color-uninstall.ps1", "lyrics-color-repair.ps1", "lyrics-color-repair.log",
        };
        private const string OldTask = "Lyrics Color - repair after Spotify update";
        private const string Marker = "spotify-lyrics-installed-spicetify";
        private const string OldMarker = "lyrics-color-installed-spicetify";
        private const string RepairLog = "spotify-lyrics-repair.log";
        private const string StoreShortcut = "Spotify (Spicetify).lnk";
        private const string AppShortcut = "Spotify Lyrics Extensions.lnk";

        private readonly Host host;
        public event Action<string> Log;
        public event Action<Step> Progress;

        public Engine(Host host) { this.host = host; }
        private void Write(string text) => Log?.Invoke(text);
        private void At(Step step) { Write("== " + step); Progress?.Invoke(step); }

        // ---------------------------------------------------------------- status

        public Status GetStatus()
        {
            var status = new Status { Kind = FindSpotify(out var storeFolder) };
            status.LoggedIn = FindPrefs(status.Kind) != null;
            var exe = status.Kind == SpotifyKind.Site ? host.SpotifyExe : storeFolder == null ? null : Path.Combine(storeFolder, "Spotify.exe");
            if (exe != null && File.Exists(exe)) status.SpotifyVersion = FileVersionInfo.GetVersionInfo(exe).ProductVersion;

            var spicetify = Spicetify.Find(host, Write);
            if (spicetify != null)
            {
                status.Installed = InstalledIds(spicetify);
                var enabled = EnabledFamily(spicetify);
                status.Lost = status.Kind == SpotifyKind.Site && enabled.Count > 0 && Missing(enabled).Count > 0;
                var last = ReadLines(Path.Combine(spicetify.ConfigDir, RepairLog)).LastOrDefault();
                if (last != null && last.Length > 16 && DateTime.TryParseExact(last.Substring(0, 16), "yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var when))
                {
                    status.LastCheck = when;
                    status.LastCheckOk = !last.Contains("Result: failed") && !last.Contains("NOT in Spotify");
                }
            }
            status.AutoRepair = RepairTask.Exists(host.TaskName);
            return status;
        }

        private SpotifyKind FindSpotify(out string storeFolder)
        {
            storeFolder = null;
            if (File.Exists(host.SpotifyExe)) return SpotifyKind.Site; // it wins when both are present
            storeFolder = host.FindStoreSpotify();
            return storeFolder != null ? SpotifyKind.Store : SpotifyKind.None;
        }

        private string FindPrefs(SpotifyKind kind)
        {
            if (kind == SpotifyKind.Site)
            {
                var file = Path.Combine(host.SpotifyDir, "prefs");
                return File.Exists(file) ? file : null;
            }
            var packages = Path.Combine(host.Local, "Packages");
            if (kind == SpotifyKind.None || !Directory.Exists(packages)) return null;
            return Directory.GetDirectories(packages, "SpotifyAB.SpotifyMusic_*")
                .Select(folder => Path.Combine(folder, "LocalState", "Spotify", "prefs")).FirstOrDefault(File.Exists);
        }

        private static List<string> EnabledFamily(Spicetify spicetify) =>
            spicetify.EnabledExtensions().Where(file => Catalog.All.Any(e => e.File == file)).ToList();

        /// <summary>Enabled, or with their file still in place.</summary>
        private static List<string> InstalledIds(Spicetify spicetify)
        {
            var enabled = spicetify.EnabledExtensions();
            return Catalog.All.Where(e => enabled.Contains(e.File) || File.Exists(Path.Combine(spicetify.ExtensionsDir, e.File))).Select(e => e.Id).ToList();
        }

        /// <summary>
        /// Which of these files Spotify does not load: the file must be there, index.html must
        /// name it, and the original xpui.spa must not be there to be loaded instead.
        /// </summary>
        private List<string> Missing(List<string> files)
        {
            var index = Path.Combine(host.SpotifyApps, "xpui", "index.html");
            var html = File.Exists(index) ? File.ReadAllText(index) : "";
            var original = File.Exists(Path.Combine(host.SpotifyApps, "xpui.spa"));
            return files.Where(f => original || !html.Contains("extensions/" + f) || !File.Exists(Path.Combine(host.SpotifyApps, "xpui", "extensions", f))).ToList();
        }

        // ---------------------------------------------------------------- install

        public void Install(IReadOnlyCollection<string> ids, bool autoRepair) => Exclusive(() =>
        {
            At(Step.Checking);
            var chosen = Catalog.All.Where(e => ids.Contains(e.Id)).ToList();
            var kind = RequireSpotify();

            // Everything is downloaded before anything on the computer changes.
            At(Step.Downloading);
            var downloads = Path.Combine(host.Temp, "spotify-lyrics-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(downloads);
            try
            {
                foreach (var extension in chosen)
                {
                    var url = $"{host.RawBase}/{extension.Repo}/main/extension/{extension.File}";
                    Write("Downloading " + url);
                    try
                    {
                        var file = Path.Combine(downloads, extension.File);
                        Web.Download(url, file);
                        if (new FileInfo(file).Length == 0) throw new InvalidDataException("The downloaded file is empty.");
                    }
                    catch (Exception e) { throw new EngineException(Problem.Download, $"{extension.Name}: {e.Message}", e); }
                }

                var ownsSpicetify = false;
                var spicetify = Spicetify.Find(host, Write);
                if (spicetify == null)
                {
                    At(Step.InstallingSpicetify);
                    try { SpicetifyInstaller.Install(host, Write); }
                    catch (Exception e) { throw new EngineException(Problem.SpicetifyInstall, e.Message, e); }
                    ownsSpicetify = true;
                    spicetify = Spicetify.Find(host, Write) ?? throw new EngineException(Problem.SpicetifyInstall, "spicetify.exe is not there after the install.");
                }

                At(Step.Preparing);
                Directory.CreateDirectory(spicetify.ExtensionsDir);
                // Remember that Spicetify came with this app: removing the last extension then
                // removes it too. A Spicetify that was here before is never removed.
                if (ownsSpicetify || File.Exists(Path.Combine(spicetify.ConfigDir, OldMarker)))
                {
                    File.WriteAllText(Path.Combine(spicetify.ConfigDir, Marker), "Spicetify was installed by the installer of the Spotify lyrics extensions.\r\n");
                    File.Delete(Path.Combine(spicetify.ConfigDir, OldMarker));
                }
                foreach (var extension in chosen)
                    File.Copy(Path.Combine(downloads, extension.File), Path.Combine(spicetify.ExtensionsDir, extension.File), true);

                // Before patching, so that there is a way to uninstall even if patching fails.
                InstallApp(spicetify);
                SetTask(kind == SpotifyKind.Site && autoRepair);

                foreach (var extension in chosen)
                    if (!spicetify.EnabledExtensions().Contains(extension.File)
                        && spicetify.Run(true, "config", "extensions", extension.File).Code != 0)
                        throw new EngineException(Problem.Patch, "Could not update the Spicetify config.");

                if (kind == SpotifyKind.Site) LeaveStorePaths(spicetify);
                WithSpotifyClosed(false, () =>
                {
                    At(Step.Patching);
                    var result = spicetify.Run(true, "backup", "apply", "--no-restart");
                    // A backup already exists from an earlier run: apply alone is enough.
                    if (result.Code != 0) result = spicetify.Run(true, "apply", "--no-restart");
                    if (result.Code != 0) throw new EngineException(Problem.Patch, Tail(result));
                });
                if (kind == SpotifyKind.Site)
                {
                    // Spicetify can end without an error and leave Spotify unpatched.
                    var missing = Missing(chosen.Select(e => e.File).ToList());
                    if (missing.Count > 0) throw new EngineException(Problem.Patch, "Not in Spotify after patching: " + string.Join(", ", missing));
                    RemoveStoreShortcuts(spicetify);
                }
                else
                    StoreVersion.CreateShortcuts(host, spicetify, FindStoreFolder(), StoreShortcut, Write);
                Write("Done: " + string.Join(", ", chosen.Select(e => e.Name)));
            }
            finally { TryDeleteFolder(downloads); }
        });

        /// <summary>
        /// Spicetify can restart Spotify itself, but it starts the new one while the old one is
        /// still closing, and Spotify then says "The Spotify application is not responding". So
        /// Spotify is closed first, all the way, and every command runs with --no-restart.
        /// The person opens it again: it may need a login. Only the repair at logon, which
        /// nobody asked for at that moment, brings back the Spotify it closed, minimized and
        /// also when the change failed.
        /// </summary>
        private void WithSpotifyClosed(bool bringBack, Action change)
        {
            var wasOpen = host.SpotifyRunning;
            if (wasOpen)
            {
                At(Step.ClosingSpotify);
                if (!host.CloseSpotify()) throw new EngineException(Problem.SpotifyOpen);
            }
            try { change(); }
            finally
            {
                if (bringBack && wasOpen)
                    try { host.StartSpotify(); Write("Spotify opened"); }
                    catch (Exception e) { Write("Could not open Spotify: " + e.Message); }
            }
        }

        /// <summary>
        /// Replaces the Microsoft Store version of Spotify by the one from spotify.com. Windows
        /// protects the folder of the Store version, so its normal icon can never open it with
        /// extensions. Spotify's installer refuses to run while the Store version is there, so
        /// that one goes first; before that, the installer is already downloaded and checked.
        /// The person then has to open the new one and log in.
        /// </summary>
        public void SwitchToSite() => Exclusive(() =>
        {
            At(Step.Checking);
            if (host.IsElevated) throw new EngineException(Problem.Elevated);
            if (host.FindStoreSpotify() == null) throw new EngineException(Problem.NoSpotify);

            var folder = Path.Combine(host.Temp, "spotify-lyrics-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                At(Step.DownloadingSpotify);
                var name = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "SpotifyFullSetupARM64.exe"
                    : RuntimeInformation.OSArchitecture == Architecture.X64 ? "SpotifyFullSetupX64.exe" : "SpotifySetup.exe";
                var setup = Path.Combine(folder, name);
                try
                {
                    Write($"Downloading {host.SpotifySetups}/{name}");
                    Web.Download($"{host.SpotifySetups}/{name}", setup);
                }
                catch (Exception e) { throw new EngineException(Problem.SpotifyDownload, e.Message, e); }
                if (!host.IsFromSpotify(setup)) throw new EngineException(Problem.SpotifyDownload, name + " is not signed by Spotify AB.");
                Write("Signature of Spotify AB checked");

                WithSpotifyClosed(false, () =>
                {
                    At(Step.RemovingStore);
                    try { host.RemoveStoreSpotify(); }
                    catch (Exception e) { Write(e.Message); }
                    if (host.FindStoreSpotify() != null) throw new EngineException(Problem.StoreStays);

                    At(Step.InstallingSpotify);
                    // Code 29: "A Windows Store install of Spotify is already on the system".
                    // Windows may need a moment to forget it, so try more than once.
                    for (var attempt = 1; ; attempt++)
                    {
                        string problem;
                        try { problem = "Spotify's installer ended with code " + host.RunSpotifySetup(setup); }
                        catch (Exception e) { problem = e.Message; }
                        Write(problem);
                        if (File.Exists(host.SpotifyExe) && File.Exists(Path.Combine(host.SpotifyApps, "xpui.spa"))) break;
                        if (attempt == 4) throw new EngineException(Problem.SpotifySetup, problem);
                        Thread.Sleep(host.SetupRetryDelay);
                    }
                });
                var spicetify = Spicetify.Find(host, Write);
                RemoveStoreShortcuts(spicetify);
                // The copy of the interface Spicetify made because it could not change the Store version.
                if (spicetify != null) TryDeleteFolder(Path.Combine(spicetify.ConfigDir, "AppX"));
                Write("Spotify from spotify.com is installed");
            }
            finally { TryDeleteFolder(folder); }
        });

        /// <summary>
        /// Spicetify remembers where Spotify is. While one of the two paths is of the Store
        /// version, it goes on treating Spotify as that one.
        /// </summary>
        private void LeaveStorePaths(Spicetify spicetify)
        {
            if (!new[] { "spotify_path", "prefs_path" }.Any(name => spicetify.ReadConfig("Setting", name).Contains("SpotifyAB.SpotifyMusic"))) return;
            if (spicetify.Run(true, "config", "spotify_path", host.SpotifyDir, "prefs_path", FindPrefs(SpotifyKind.Site)).Code != 0)
                throw new EngineException(Problem.Patch, "Could not update the Spicetify config.");
        }

        private string FindStoreFolder() { FindSpotify(out var folder); return folder; }

        private SpotifyKind RequireSpotify()
        {
            if (host.IsElevated) throw new EngineException(Problem.Elevated);
            var kind = FindSpotify(out _);
            if (kind == SpotifyKind.None) throw new EngineException(Problem.NoSpotify);
            if (FindPrefs(kind) == null) throw new EngineException(Problem.NotLoggedIn);
            return kind;
        }

        /// <summary>
        /// Puts a copy of this .exe in its own folder, with a Start menu entry and an entry in
        /// Settings > Apps, and removes what the scripts had put in their place.
        /// </summary>
        private void InstallApp(Spicetify spicetify)
        {
            Directory.CreateDirectory(host.InstallDir);
            if (!string.Equals(Path.GetFullPath(host.SelfPath), Path.GetFullPath(host.InstalledExe), StringComparison.OrdinalIgnoreCase))
            {
                // A running .exe cannot be overwritten, but it can be moved out of the way.
                if (File.Exists(host.InstalledExe))
                    try { File.Delete(host.InstalledExe); }
                    catch (UnauthorizedAccessException) { MoveToTemp(host.InstalledExe); }
                File.WriteAllBytes(host.InstalledExe, File.ReadAllBytes(host.SelfPath));
            }
            Shortcut.Create(Path.Combine(host.StartMenu, AppShortcut), host.InstalledExe, "", "Install, repair or remove the lyrics extensions for Spotify");

            var version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            using (var key = Registry.CurrentUser.CreateSubKey(host.UninstallKey))
            {
                key.SetValue("DisplayName", "Spotify Lyrics Extensions");
                key.SetValue("DisplayVersion", version);
                key.SetValue("Publisher", "LCP4CH3C0");
                key.SetValue("DisplayIcon", host.InstalledExe);
                key.SetValue("InstallLocation", host.InstallDir);
                key.SetValue("UninstallString", $"\"{host.InstalledExe}\" --uninstall");
                key.SetValue("QuietUninstallString", $"\"{host.InstalledExe}\" --uninstall --quiet");
                key.SetValue("ModifyPath", $"\"{host.InstalledExe}\"");
                key.SetValue("URLInfoAbout", "https://github.com/LCP4CH3C0/spotify-lyrics-suite");
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", (int)(new FileInfo(host.InstalledExe).Length / 1024), RegistryValueKind.DWord);
            }

            RemoveScriptLeftovers(spicetify);
            // The Lyrics Color panel names this entry.
            var color = Catalog.Find("lyricsColor");
            if (File.Exists(Path.Combine(spicetify.ExtensionsDir, color.File)))
                Shortcut.Create(UninstallEntry(color), host.InstalledExe, "--remove " + color.Id, "Remove the Lyrics Color extension from Spotify");
            Write("App installed in " + host.InstallDir);
        }

        private string UninstallEntry(Extension extension) => Path.Combine(host.StartMenu, $"Uninstall {extension.Name}.lnk");

        private void RemoveScriptLeftovers(Spicetify spicetify)
        {
            foreach (var file in ScriptFiles) DeleteFile(Path.Combine(spicetify.ConfigDir, file));
            foreach (var extension in Catalog.All) DeleteFile(UninstallEntry(extension));
            DeleteFile(Path.Combine(host.StartMenu, "Uninstall all Spotify lyrics extensions.lnk"));
            RepairTask.Remove(OldTask);
        }

        private void RemoveStoreShortcuts(Spicetify spicetify)
        {
            foreach (var folder in new[] { host.Desktop, host.StartMenu })
                foreach (var name in new[] { StoreShortcut, "Spotify (Lyrics Color).lnk" })
                    DeleteFile(Path.Combine(folder, name));
            if (spicetify == null || !Directory.Exists(spicetify.ConfigDir)) return;
            foreach (var pattern in new[] { "spotify-lyrics-icon*.ico", "lyrics-color-spotify*.ico" })
                foreach (var icon in Directory.GetFiles(spicetify.ConfigDir, pattern)) DeleteFile(icon);
        }

        // ---------------------------------------------------------------- automatic repair

        public void SetAutoRepair(bool on) => Exclusive(() =>
        {
            if (host.IsElevated) throw new EngineException(Problem.Elevated);
            if (on)
            {
                var spicetify = Spicetify.Find(host, Write);
                if (spicetify == null || InstalledIds(spicetify).Count == 0) throw new EngineException(Problem.NothingInstalled);
                InstallApp(spicetify); // the task needs the app in its folder
            }
            SetTask(on);
        });

        private void SetTask(bool on)
        {
            if (on) RepairTask.Register(host.TaskName, host.InstalledExe); else RepairTask.Remove(host.TaskName);
            Write("Repair after Spotify updates: " + (on ? "on" : "off"));
        }

        /// <summary>
        /// Puts the extensions back when Spotify lost them. The scheduled task calls it with
        /// asked = false; the "Repair now" button with true, which also repairs a Spotify that
        /// was not updated but misses an extension.
        /// </summary>
        public RepairResult Repair(bool asked)
        {
            RepairResult result = null;
            Exclusive(() => result = RepairNow(asked));
            return result;
        }

        private RepairResult RepairNow(bool asked)
        {
            RepairResult Nothing(string text) { Write(text); return new RepairResult { Ok = !asked, Message = text }; }

            if (host.IsElevated) throw new EngineException(Problem.Elevated);
            At(Step.Repairing);
            var spicetify = Spicetify.Find(host, Write);
            if (spicetify == null) return Nothing("Spicetify not found: nothing to do.");
            if (!File.Exists(host.SpotifyExe)) return Nothing("Spotify from spotify.com not found: nothing to do.");
            if (FindPrefs(SpotifyKind.Site) == null)
            {
                if (asked) throw new EngineException(Problem.NotLoggedIn);
                return Nothing("Spotify was never opened: nothing to do.");
            }
            var version = FileVersionInfo.GetVersionInfo(host.SpotifyExe).ProductVersion ?? "";
            // The backup says 1.3.14.3042.gfdd7fef95d9f where Spotify.exe says 1.3.14.3042.
            var backup = spicetify.ReadConfig("Backup", "version");
            if (backup.Length == 0 && !asked) return Nothing("Spicetify has no backup: nothing to do.");
            var enabled = EnabledFamily(spicetify);
            if (enabled.Count == 0) return Nothing("None of the Spotify lyrics extensions is enabled: nothing to do.");

            var sameVersion = backup == version || backup.StartsWith(version + ".", StringComparison.Ordinal);
            // Spotify's own installer puts xpui.spa back and leaves Spicetify's folder beside it.
            var original = File.Exists(Path.Combine(host.SpotifyApps, "xpui.spa"));
            var log = Path.Combine(spicetify.ConfigDir, RepairLog);
            string plan;
            string[] commands;
            if (!sameVersion)
            {
                plan = $"Spotify was updated ({backup} -> {version}): running spicetify backup apply.";
                commands = new[] { "backup", "apply" };
            }
            else if (original)
            {
                plan = $"Spotify {version} was reinstalled (its original files are back): running spicetify apply.";
                commands = new[] { "apply" };
            }
            else if (asked && Missing(enabled).Count > 0)
            {
                plan = $"Spotify {version} misses an extension: running spicetify apply.";
                commands = new[] { "apply" };
            }
            else
            {
                var text = $"Spotify {version} has not changed: nothing to do. {Describe(enabled)}";
                WriteRepairLog(log, text, !asked);
                Write(text);
                return new RepairResult { Ok = Missing(enabled).Count == 0, Message = text };
            }

            Write(plan);
            LeaveStorePaths(spicetify);
            Spicetify.Result run = null;
            WithSpotifyClosed(!asked, () => run = spicetify.Run(true, commands.Concat(new[] { "--no-restart" }).ToArray()));
            var ok = run.Code == 0 && Missing(enabled).Count == 0;
            var outcome = ok ? "done." : run.Code != 0 ? $"failed (exit code {run.Code})." : "failed (extensions missing).";
            var message = $"{plan} Result: {outcome} {Describe(enabled)}";
            if (!ok) message += " Spicetify said: " + Tail(run);
            WriteRepairLog(log, message, false);
            Write(message);
            return new RepairResult { Acted = true, Ok = ok, Message = message };
        }

        private string Describe(List<string> enabled)
        {
            var missing = Missing(enabled);
            return missing.Count > 0 ? $"NOT in Spotify: {string.Join(", ", missing)}." : $"In Spotify: {string.Join(", ", enabled)}.";
        }

        /// <summary>Keeps the last 50 lines. With onlyIfNew, a line equal to the last one is not repeated.</summary>
        private static void WriteRepairLog(string file, string text, bool onlyIfNew)
        {
            var lines = ReadLines(file).ToList();
            if (onlyIfNew && lines.Count > 0 && lines[lines.Count - 1].Length > 17 && lines[lines.Count - 1].Substring(17) == text) return;
            lines.Add($"{DateTime.Now:yyyy-MM-dd HH:mm} {text.Replace("\r", " ").Replace("\n", " ")}");
            File.WriteAllLines(file, lines.Skip(Math.Max(0, lines.Count - 50)));
        }

        // ---------------------------------------------------------------- uninstall

        /// <summary>Removes these extensions; with the last one goes everything else, this app included.</summary>
        public void Uninstall(IReadOnlyCollection<string> ids) => Exclusive(() =>
        {
            if (host.IsElevated) throw new EngineException(Problem.Elevated);
            At(Step.Removing);
            var chosen = Catalog.All.Where(e => ids.Contains(e.Id)).ToList();
            var files = chosen.Select(e => e.File).ToList();
            var spicetify = Spicetify.Find(host, Write);
            var last = true;
            if (spicetify != null)
            {
                last = InstalledIds(spicetify).All(id => chosen.Any(e => e.Id == id));
                var otherUse = spicetify.EnabledExtensions().Any(f => !files.Contains(f))
                    || spicetify.ReadList("AdditionalOptions", "custom_apps").Count > 0
                    || spicetify.ReadConfig("Setting", "current_theme").Length > 0;
                var owns = File.Exists(Path.Combine(spicetify.ConfigDir, Marker)) || File.Exists(Path.Combine(spicetify.ConfigDir, OldMarker));
                var removeSpicetify = last && owns && !otherUse;

                var changed = false;
                foreach (var file in files.Where(f => spicetify.EnabledExtensions().Contains(f)))
                {
                    // A trailing "-" removes the entry from the list.
                    if (spicetify.Run(true, "config", "extensions", file + "-").Code != 0) throw new EngineException(Problem.Patch, "Could not update the Spicetify config.");
                    changed = true;
                }
                if (removeSpicetify) RestoreSpotify(spicetify);
                else if (changed)
                {
                    WithSpotifyClosed(false, () =>
                    {
                        var result = spicetify.Run(true, "apply", "--no-restart");
                        if (result.Code != 0) throw new EngineException(Problem.Patch, Tail(result));
                    });
                }

                foreach (var file in files) DeleteFile(Path.Combine(spicetify.ExtensionsDir, file));
                foreach (var extension in chosen)
                {
                    DeleteFile(UninstallEntry(extension));
                    DeleteFile(Path.Combine(spicetify.ConfigDir, extension.Slug + "-uninstall.cmd"));
                }
                if (last)
                {
                    RemoveScriptLeftovers(spicetify);
                    RemoveStoreShortcuts(spicetify);
                    DeleteFile(Path.Combine(spicetify.ConfigDir, RepairLog));
                    if (removeSpicetify) RemoveSpicetify(spicetify);
                    else Write(owns ? "Spicetify was kept: a theme, a custom app or another extension uses it." : "Spicetify was here before these extensions, so it was kept.");
                }
            }
            else
            {
                Write("Spicetify was not found: removing only the app.");
                foreach (var extension in Catalog.All) DeleteFile(UninstallEntry(extension));
                RemoveStoreShortcuts(null);
            }
            if (last) RemoveApp();
            Write("Removed: " + string.Join(", ", chosen.Select(e => e.Name)));
        });

        private void RestoreSpotify(Spicetify spicetify)
        {
            At(Step.Restoring);
            // Nothing was ever patched: there is nothing to put back.
            if (spicetify.ReadConfig("Backup", "version").Length == 0) return;
            // "restore" replaces files that an open Spotify keeps locked.
            WithSpotifyClosed(false, () =>
            {
                var result = spicetify.Run(true, "restore", "--no-restart");
                var restored = result.Code == 0;
                // On the spotify.com version the original interface is the file xpui.spa.
                if (restored && Directory.Exists(host.SpotifyApps) && !File.Exists(Path.Combine(host.SpotifyApps, "xpui.spa"))) restored = false;
                // Spicetify holds the only copy of the original files, so it must not be deleted now.
                if (!restored) throw new EngineException(Problem.Restore, Tail(result));
            });
        }

        private void RemoveSpicetify(Spicetify spicetify)
        {
            var bin = Path.GetDirectoryName(spicetify.Exe);
            bool Ours(string folder) => string.Equals(Path.GetFileName(folder), "spicetify", StringComparison.OrdinalIgnoreCase);
            if (Ours(spicetify.ConfigDir)) TryDeleteFolder(spicetify.ConfigDir);
            if (Ours(bin) && bin.StartsWith(host.Local, StringComparison.OrdinalIgnoreCase)) TryDeleteFolder(bin);
            if (host.RemoveFromUserPath(bin)) Write("Removed Spicetify from the PATH");
        }

        private void RemoveApp()
        {
            RepairTask.Remove(host.TaskName);
            DeleteFile(Path.Combine(host.StartMenu, AppShortcut));
            Registry.CurrentUser.DeleteSubKeyTree(host.UninstallKey, false);
            if (!Directory.Exists(host.InstallDir)) return;
            // Windows does not delete a running .exe, but lets it be moved. It goes to the
            // temporary folder (cleaned later, see CleanTemp), and the app's folder can go.
            if (File.Exists(host.InstalledExe))
                try { File.Delete(host.InstalledExe); }
                catch (UnauthorizedAccessException) { MoveToTemp(host.InstalledExe); }
            TryDeleteFolder(host.InstallDir);
        }

        private void MoveToTemp(string exe)
        {
            var target = Path.Combine(host.Temp, $"spotify-lyrics-removed-{Guid.NewGuid():N}.exe");
            File.Move(exe, target);
            if (string.Equals(exe, host.SelfPath, StringComparison.OrdinalIgnoreCase)) host.SelfPath = target;
        }

        /// <summary>Deletes copies of the app that earlier removals left in the temporary folder.</summary>
        public static void CleanTemp(string temp)
        {
            foreach (var file in Directory.GetFiles(temp, "spotify-lyrics-removed-*.exe"))
                try { File.Delete(file); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // still running
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>One change at a time: the window and the scheduled task may meet.</summary>
        private void Exclusive(Action action)
        {
            using (var mutex = new Mutex(false, host.WorkMutex))
            {
                bool mine;
                try { mine = mutex.WaitOne(TimeSpan.FromSeconds(60)); }
                catch (AbandonedMutexException) { mine = true; }
                if (!mine) throw new EngineException(Problem.Busy);
                try { action(); }
                finally { mutex.ReleaseMutex(); }
            }
        }

        private static string Tail(Spicetify.Result result) =>
            string.Join(" | ", result.Output.Skip(Math.Max(0, result.Output.Count - 3)));

        private static string[] ReadLines(string file)
        {
            try { return File.Exists(file) ? File.ReadAllLines(file) : new string[0]; }
            catch (IOException) { return new string[0]; }
        }

        private void DeleteFile(string file)
        {
            if (!File.Exists(file)) return;
            try { File.Delete(file); Write("Removed " + file); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Write($"Could not remove {file}: {e.Message}"); }
        }

        private void TryDeleteFolder(string folder)
        {
            if (!Directory.Exists(folder)) return;
            for (var i = 0; ; i++)
            {
                try { Directory.Delete(folder, true); Write("Removed " + folder); return; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    if (i == 4) { Write($"Could not remove {folder}: {e.Message}"); return; }
                    Thread.Sleep(400); // Spotify or an antivirus may still hold a file for a moment
                }
            }
        }
    }
}
