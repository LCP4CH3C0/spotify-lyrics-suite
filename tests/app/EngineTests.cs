// Tests of the app's engine on a made-up computer: a temporary folder in place of
// %APPDATA% and the Start menu, a fake spicetify.exe, "downloads" from local files, and
// test names for the scheduled task and the registry keys. The real Spotify, Spicetify
// and PATH are never touched.
//
//   dotnet run --project tests/app           all of them
//   dotnet run --project tests/app -- real   with the real Spicetify, see RealSpicetify
//   dotnet run --project tests/app -- 0 3    the first of three parts, to run them side by side
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using SpotifyLyrics;

internal static class Tests
{
    private static readonly string[] All = Catalog.All.Select(e => e.Id).ToArray();
    private static int passed, failed, scenario, part, parts = 1;

    private static void Check(string name, bool ok, string detail = "")
    {
        if (ok) passed++; else failed++;
        Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name + (ok || detail.Length == 0 ? "" : "  (" + detail + ")"));
    }

    private static Problem? Fails(Action action)
    {
        try { action(); return null; }
        catch (EngineException e) { return e.Problem; }
    }

    private static void Scenario(string name, Action<TestHost, Engine> test)
    {
        if (scenario++ % parts != part) return;
        Console.WriteLine("--- " + name);
        var host = new TestHost();
        var log = new List<string>();
        var engine = new Engine(host);
        engine.Log += line => { lock (log) log.Add(line); };
        var before = failed;
        try { test(host, engine); }
        catch (Exception e) { Check(name, false, e.ToString()); }
        if (failed > before) lock (log) Console.WriteLine("      " + string.Join("\n      ", log));
        host.CleanUp();
    }

    /// <summary>
    /// The real Spicetify and extensions, downloaded from GitHub, on a copy of the Spotify of
    /// this computer (spotify.com version) in the temporary folder. The real Spotify is only
    /// read, and may be open: with --no-restart Spicetify never closes it. The copy is logged
    /// out, the harder case, and so the account stays out of the temporary folder.
    /// </summary>
    private static int RealSpicetify()
    {
        var real = new Host();
        Scenario("Spotify's installer, downloaded but not run", (h, e) =>
        {
            var setup = Path.Combine(h.Temp, "setup.exe");
            Web.Download(real.SpotifySetups + "/SpotifyFullSetupX64.exe", setup);
            Check("signed by Spotify", real.IsFromSpotify(setup));
            using (var file = File.OpenWrite(setup)) { file.Position = file.Length / 2; file.WriteByte(1); file.WriteByte(2); file.WriteByte(3); }
            Check("not after one change in it", !real.IsFromSpotify(setup));
            Check("nor is a file signed by somebody else, or by nobody", !real.IsFromSpotify(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe")) && !real.IsFromSpotify(TestHost.Fake));
        });
        Scenario("the real Spicetify on a copy of Spotify where nobody is logged in", (h, e) =>
        {
            Directory.Delete(h.SpotifyDir, true);
            foreach (var file in Directory.GetFiles(real.SpotifyDir, "*", SearchOption.AllDirectories))
            {
                var name = file.Substring(real.SpotifyDir.Length + 1);
                if (name.StartsWith(@"Apps\")) continue;
                if (name.StartsWith(@"Users\")) continue; // the account's data is not needed
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(h.SpotifyDir, name)));
                if (name != "prefs") File.Copy(file, Path.Combine(h.SpotifyDir, name));
            }
            var prefs = Path.Combine(h.SpotifyDir, "prefs");
            File.WriteAllLines(prefs, File.ReadAllLines(Path.Combine(real.SpotifyDir, "prefs")).Where(line => !line.StartsWith("autologin.")));
            var loggedOut = File.ReadAllText(prefs);
            // The original interface: in place, or in the backup when Spotify is patched now.
            Directory.CreateDirectory(h.SpotifyApps);
            var original = new[] { real.SpotifyApps, Path.Combine(real.Roaming, "spicetify", "Backup") }.First(f => File.Exists(Path.Combine(f, "xpui.spa")));
            foreach (var spa in Directory.GetFiles(original, "*.spa")) File.Copy(spa, Path.Combine(h.SpotifyApps, Path.GetFileName(spa)));
            var hash = Hash(Path.Combine(h.SpotifyApps, "xpui.spa"));

            var online = new Host();
            h.RawBase = online.RawBase; h.SpicetifyRelease = online.SpicetifyRelease;
            h.SpicetifyFlags = new[] { "--no-restart", "--bypass-admin" };
            Environment.SetEnvironmentVariable("APPDATA", h.Roaming);
            Environment.SetEnvironmentVariable("LOCALAPPDATA", h.Local);

            e.Install(All, true);
            Check("Spicetify downloaded, checked and working in the copy", File.ReadAllText(h.Config).Contains(h.SpotifyDir), File.ReadAllText(h.Config));
            Check("the three are in the copy of Spotify", Catalog.All.All(x => h.Loaded(x.File)) && !e.GetStatus().Lost);
            Check("and the settings of Spotify were not touched", File.ReadAllText(prefs) == loggedOut);
            Check("repair: nothing to do", !e.Repair(false).Acted);
            File.Copy(Path.Combine(h.ConfigDir, "Backup", "xpui.spa"), Path.Combine(h.SpotifyApps, "xpui.spa"));
            Check("after a reinstall: repaired", e.GetStatus().Lost && e.Repair(false).Ok && Catalog.All.All(x => h.Loaded(x.File)));
            File.Copy(Path.Combine(h.ConfigDir, "Backup", "xpui.spa"), Path.Combine(h.SpotifyApps, "xpui.spa"));
            Directory.Delete(Path.Combine(h.SpotifyApps, "xpui"), true);
            h.SetConfig("version", "1.3.13.1000.g0000000000");
            Check("after an update: repaired", e.Repair(false).Ok && Catalog.All.All(x => h.Loaded(x.File)));
            e.Uninstall(new[] { "lyricsStudy" });
            Check("one removed, two stay", !h.Loaded("lyricsStudy.js") && h.Loaded("lyricsColor.js") && h.Loaded("audioVisualizer.js"));
            e.Uninstall(All);
            Check("all removed: the original interface, byte for byte", Hash(Path.Combine(h.SpotifyApps, "xpui.spa")) == hash);
            Check("and no Spicetify", !Directory.Exists(h.SpicetifyDir) && !Directory.Exists(h.ConfigDir));
        });
        Console.WriteLine($"\n{passed} passed, {failed} failed.");
        return failed == 0 ? 0 : 1;
    }

    private static string Hash(string file)
    {
        using (var sha = System.Security.Cryptography.SHA256.Create())
        using (var stream = File.OpenRead(file)) return BitConverter.ToString(sha.ComputeHash(stream));
    }

    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "real") return RealSpicetify();
        if (args.Length == 2) { part = int.Parse(args[0]); parts = int.Parse(args[1]); }
        Scenario("a new computer: install, then uninstall everything", (h, e) =>
        {
            var status = e.GetStatus();
            Check("status sees Spotify and nothing installed", status.Kind == SpotifyKind.Site && status.LoggedIn && status.Installed.Count == 0 && !status.AutoRepair && status.SpotifyVersion == "1.3.14.3042", status.SpotifyVersion);
            e.Install(All, true);
            Check("the three are in Spotify", Catalog.All.All(x => h.Loaded(x.File)));
            Check("Spicetify was installed and is marked as ours", File.Exists(Path.Combine(h.SpicetifyDir, "spicetify.exe")) && File.Exists(Path.Combine(h.ConfigDir, "spotify-lyrics-installed-spicetify")));
            Check("Spicetify is in the PATH, which keeps its %VARIABLES%", h.UserPath == @"%USERPROFILE%\bin;C:\Other;" + h.SpicetifyDir, h.UserPath);
            Check("the app is in its folder and in the list of apps", File.Exists(h.InstalledExe) && h.InAppsList);
            Check("the scheduled task exists", RepairTask.Exists(h.TaskName));
            Check("Start menu: the app, and the entry the Lyrics Color panel names", h.StartEntries.SequenceEqual(new[] { "Spotify Lyrics Extensions.lnk", "Uninstall Lyrics Color.lnk" }), string.Join(", ", h.StartEntries));
            Check("nothing is left in the temporary folder", !Directory.EnumerateFileSystemEntries(h.Temp).Any());
            status = e.GetStatus();
            Check("status sees it all", status.Installed.Count == 3 && status.AutoRepair && !status.Lost);

            e.Uninstall(All);
            Check("Spotify has its original files", h.Original);
            Check("Spicetify is gone, from the PATH too", !Directory.Exists(h.SpicetifyDir) && !Directory.Exists(h.ConfigDir) && h.UserPath == @"%USERPROFILE%\bin;C:\Other", h.UserPath);
            Check("the app, its entries and the task are gone", !Directory.Exists(h.InstallDir) && !h.InAppsList && h.StartEntries.Length == 0 && !RepairTask.Exists(h.TaskName));
        });

        Scenario("Spicetify was there before, with something else in use", (h, e) =>
        {
            h.AddOwnSpicetify();
            e.GetStatus();
            Directory.CreateDirectory(Path.Combine(h.ConfigDir, "Extensions"));
            File.WriteAllText(Path.Combine(h.ConfigDir, "Extensions", "mine.js"), "");
            h.SetConfig("extensions", "mine.js");
            e.Install(new[] { "lyricsStudy" }, false);
            Check("installed beside the other extension", h.Loaded("lyricsStudy.js") && h.Loaded("mine.js") && !h.Loaded("lyricsColor.js"));
            Check("no task when it is not wanted, no entry for Lyrics Color", !RepairTask.Exists(h.TaskName) && h.StartEntries.Length == 1);
            e.Uninstall(All);
            Check("only ours is gone; Spicetify and the other extension stay", !h.Loaded("lyricsStudy.js") && h.Loaded("mine.js") && Directory.Exists(h.SpicetifyDir) && !h.InAppsList);
        });

        Scenario("remove one, add it again, remove one by one", (h, e) =>
        {
            e.Install(All, true);
            h.ClearCalls(); h.Running = false; h.Events = "";
            e.Uninstall(new[] { "lyricsColor" });
            Check("the other two stay, with the app and the task", !h.Loaded("lyricsColor.js") && h.Loaded("lyricsStudy.js") && h.Loaded("audioVisualizer.js") && h.InAppsList && RepairTask.Exists(h.TaskName));
            Check("a closed Spotify stays closed", h.Events == "", h.Events);
            Check("its Start menu entry is gone", h.StartEntries.SequenceEqual(new[] { "Spotify Lyrics Extensions.lnk" }));
            e.Install(new[] { "lyricsColor" }, true);
            Check("installed again; the others are still there", Catalog.All.All(x => h.Loaded(x.File)));
            Check("enabled only once", Regex.Matches(File.ReadAllText(h.Config), "lyricsColor").Count == 1);
            e.Install(All, true);
            Check("installing over an install works", Catalog.All.All(x => h.Loaded(x.File)) && Regex.Matches(File.ReadAllText(h.Config), "lyricsStudy").Count == 1);
            e.Uninstall(new[] { "lyricsColor" });
            e.Uninstall(new[] { "lyricsStudy" });
            e.Uninstall(new[] { "audioVisualizer" });
            Check("the last one takes everything with it", h.Original && !h.InAppsList && !Directory.Exists(h.SpicetifyDir));
        });

        Scenario("repair", (h, e) =>
        {
            e.Install(All, true);
            h.ClearCalls(); h.Running = false; h.Events = "";
            var log = Path.Combine(h.ConfigDir, "spotify-lyrics-repair.log");
            Check("nothing happened: does nothing", e.Repair(false).Ok && h.Calls == "", h.Calls);
            e.Repair(false);
            Check("and says so in the log only once", File.ReadAllLines(log).Length == 1);
            h.UpdateSpotify();
            Check("status sees that Spotify lost them", e.GetStatus().Lost);
            var result = e.Repair(false);
            Check("after an update: backup apply, Spotify stays closed", result.Acted && result.Ok && h.Calls == "backup apply --no-restart\n" && h.Events == "" && h.Loaded("lyricsColor.js"), h.Calls);
            h.ClearCalls(); h.Reinstall(); h.Running = true;
            result = e.Repair(false);
            Check("after a reinstall: apply; an open Spotify is closed first and comes back minimized", result.Ok && h.Calls == "apply --no-restart\n" && h.Events == "close minimized ", h.Calls + h.Events);
            h.ClearCalls(); File.Delete(Path.Combine(h.SpotifyApps, "xpui", "extensions", "lyricsStudy.js"));
            Check("a missing file: the task leaves it, \"Repair now\" fixes it", !e.Repair(false).Acted && e.Repair(true).Ok && h.Loaded("lyricsStudy.js"));
            h.UpdateSpotify(); Environment.SetEnvironmentVariable("FAKE_FAIL", "silent");
            result = e.Repair(false);
            var status = e.GetStatus();
            Check("Spicetify says yes but does nothing: reported as failed", !result.Ok && result.Message.Contains("extensions missing") && status.LastCheck != null && !status.LastCheckOk);
            e.SetAutoRepair(false);
            Check("the automatic repair turns off", !e.GetStatus().AutoRepair);
            e.SetAutoRepair(true);
            Check("and on", e.GetStatus().AutoRepair);
        });

        Scenario("Spotify is open", (h, e) =>
        {
            h.Running = true;
            e.Install(All, true);
            Check("install: closed first, and the person opens it", h.Events == "close " && !h.Running, h.Events);
            Check("Spicetify never restarts Spotify itself", h.Calls.Split('\n').Where(c => c.Length > 0 && !c.StartsWith("config")).All(c => c.Contains("--no-restart")), h.Calls);
            h.UpdateSpotify(); h.Running = true; h.Events = ""; Environment.SetEnvironmentVariable("FAKE_FAIL", "apply");
            Check("the repair at logon brings it back, also when it fails", !e.Repair(false).Ok && h.Events == "close minimized ", h.Events);
            Environment.SetEnvironmentVariable("FAKE_FAIL", null);
            h.Running = true; h.Events = "";
            Check("the repair in the window does not open it", e.Repair(true).Ok && h.Events == "close ", h.Events);
            h.Running = true;
            h.Stuck = true; h.ClearCalls();
            Check("it does not close: says so, and does not patch", Fails(() => e.Install(All, true)) == Problem.SpotifyOpen && !h.Calls.Contains("apply"), h.Calls);
            h.Stuck = false; h.Running = true; h.Events = "";
            e.Uninstall(new[] { "lyricsColor" });
            Check("remove one: closed", h.Events == "close ", h.Events);
            h.Running = true; h.Events = "";
            e.Uninstall(All);
            Check("uninstall everything: closed", h.Events == "close " && h.Original, h.Events);

            // The real closing, on processes with a name of their own.
            var name = "slxspot" + Guid.NewGuid().ToString("N").Substring(0, 6);
            var exe = Path.Combine(h.Temp, name + ".exe");
            File.Copy(TestHost.Fake, exe);
            for (var i = 0; i < 3; i++) Process.Start(new ProcessStartInfo(exe, "sleep") { UseShellExecute = false, CreateNoWindow = true });
            var real = new Host { SpotifyProcess = name };
            Check("closing waits until every process is gone", real.SpotifyRunning && real.CloseSpotify() && Process.GetProcessesByName(name).Length == 0);
        });

        Scenario("taking over an install made by the scripts", (h, e) =>
        {
            e.Install(All, true);
            // Back to how the scripts leave a computer.
            Directory.Delete(h.InstallDir, true);
            Registry.CurrentUser.DeleteSubKeyTree(h.UninstallKey);
            File.Delete(Path.Combine(h.StartMenu, "Spotify Lyrics Extensions.lnk"));
            var scripts = new[] { "spotify-lyrics-uninstall.ps1", "spotify-lyrics-repair.ps1", "spotify-lyrics-uninstall-all.cmd", "lyrics-color-uninstall.cmd", "lyrics-study-uninstall.cmd", "audio-visualizer-uninstall.cmd" };
            foreach (var file in scripts) File.WriteAllText(Path.Combine(h.ConfigDir, file), "");
            foreach (var name in new[] { "Lyrics Color", "Lyrics Study", "Audio Visualizer", "all Spotify lyrics extensions" }) File.WriteAllText(Path.Combine(h.StartMenu, $"Uninstall {name}.lnk"), "");
            Check("status sees the extensions", e.GetStatus().Installed.Count == 3);
            e.SetAutoRepair(true);
            Check("the scripts and their entries are replaced by the app", scripts.All(f => !File.Exists(Path.Combine(h.ConfigDir, f))) && h.StartEntries.Length == 2 && h.InAppsList, string.Join(", ", h.StartEntries));
            e.Uninstall(All);
            Check("and all of it can be removed", h.Original && h.StartEntries.Length == 0);
        });

        Scenario("problems", (h, e) =>
        {
            h.Elevated = true;
            Check("as administrator: refuses", Fails(() => e.Install(All, true)) == Problem.Elevated && Fails(() => e.Uninstall(All)) == Problem.Elevated && Fails(() => e.Repair(true)) == Problem.Elevated);
            h.Elevated = false;
            var raw = h.RawBase; h.RawBase += "-missing";
            Check("no download: stops, and nothing was changed", Fails(() => e.Install(All, true)) == Problem.Download && !h.InAppsList && !Directory.Exists(h.SpicetifyDir));
            h.RawBase = raw; h.MakeRelease(false);
            Check("Spicetify with the wrong SHA-256 is not installed", Fails(() => e.Install(All, true)) == Problem.SpicetifyInstall && !Directory.Exists(h.SpicetifyDir) && !h.UserPath.Contains("spicetify"));
            h.MakeRelease(true); Environment.SetEnvironmentVariable("FAKE_FAIL", "apply");
            Check("Spicetify fails: reported, and the app is there to uninstall", Fails(() => e.Install(All, true)) == Problem.Patch && h.InAppsList);
            Environment.SetEnvironmentVariable("FAKE_FAIL", "silent");
            Check("Spicetify only pretends: reported", Fails(() => e.Install(All, true)) == Problem.Patch);
            Environment.SetEnvironmentVariable("FAKE_FAIL", null);
            e.Install(All, true);
            Check("then it works", Catalog.All.All(x => h.Loaded(x.File)));
            Environment.SetEnvironmentVariable("FAKE_FAIL", "restore");
            Check("original files not restored: Spicetify, which has them, is kept", Fails(() => e.Uninstall(All)) == Problem.Restore && Directory.Exists(h.SpicetifyDir) && File.Exists(Path.Combine(h.ConfigDir, "Backup", "xpui.spa")) && h.InAppsList);
            Environment.SetEnvironmentVariable("FAKE_FAIL", null);
            e.Uninstall(All);
            Check("and trying again finishes it", h.Original && !Directory.Exists(h.SpicetifyDir) && !h.InAppsList);
            File.Delete(Path.Combine(h.SpotifyDir, "prefs"));
            Check("Spotify never opened", Fails(() => e.Install(All, true)) == Problem.NotLoggedIn);
            File.Delete(h.SpotifyExe);
            Check("no Spotify", Fails(() => e.Install(All, true)) == Problem.NoSpotify);
        });

        Scenario("the app uninstalls itself while it runs", (h, e) =>
        {
            e.Install(All, true);
            // The fake .exe, running from the app's folder, plays the open window.
            h.SelfPath = h.InstalledExe;
            using (var running = Process.Start(new ProcessStartInfo(h.InstalledExe, "sleep") { UseShellExecute = false, CreateNoWindow = true }))
            {
                Thread.Sleep(500);
                e.Uninstall(All);
                Check("its folder is gone", !Directory.Exists(h.InstallDir));
                e.Install(new[] { "lyricsColor" }, false);
                Check("the same window can install again", File.Exists(h.InstalledExe) && h.Loaded("lyricsColor.js"));
                running.Kill(); running.WaitForExit();
            }
            Engine.CleanTemp(h.Temp);
            Check("the moved copy is cleaned later", Directory.GetFiles(h.Temp).Length == 0);
        });

        Scenario("Spicetify removed by hand", (h, e) =>
        {
            e.Install(All, true);
            Directory.Delete(h.SpicetifyDir, true);
            Check("status does not fail", e.GetStatus().Installed.Count == 0);
            e.Uninstall(All);
            Check("the app still removes itself", !h.InAppsList && !Directory.Exists(h.InstallDir) && h.StartEntries.Length == 0 && !RepairTask.Exists(h.TaskName));
        });

        Scenario("Microsoft Store version", (h, e) =>
        {
            h.UseStore();
            e.Install(All, true);
            Check("shortcut on the desktop and in the Start menu, no task", File.Exists(Path.Combine(h.Desktop, "Spotify (Spicetify).lnk")) && h.StartEntries.Contains("Spotify (Spicetify).lnk") && !RepairTask.Exists(h.TaskName));
            Check("status sees the Store version", e.GetStatus().Kind == SpotifyKind.Store && e.GetStatus().Installed.Count == 3);
            e.Uninstall(All);
            Check("both shortcuts removed", Directory.GetFiles(h.Desktop).Length == 0 && h.StartEntries.Length == 0);
        });

        Scenario("from the Microsoft Store version to the spotify.com one", (h, e) =>
        {
            h.UseStore();
            e.Install(new[] { "lyricsColor", "lyricsStudy" }, false);
            // The real Spicetify writes these paths by itself.
            File.WriteAllText(h.Config, File.ReadAllText(h.Config).Replace("[Setting]\n", "[Setting]\nspotify_path = C:\\x\\SpotifyAB.SpotifyMusic_x\nprefs_path = C:\\x\\SpotifyAB.SpotifyMusic_x\\prefs\n").Replace("[Setting]\r\n", "[Setting]\r\nspotify_path = C:\\x\\SpotifyAB.SpotifyMusic_x\r\nprefs_path = C:\\x\\SpotifyAB.SpotifyMusic_x\\prefs\r\n"));
            var copy = Path.Combine(h.ConfigDir, "AppX"); Directory.CreateDirectory(copy);
            Directory.Delete(h.SpotifyDir, true);
            h.Running = true; h.Events = "";

            h.Signed = false;
            Check("a setup that Spotify did not sign never runs", Fails(e.SwitchToSite) == Problem.SpotifyDownload && h.Events == "" && h.Store != null, h.Events);
            h.Signed = true; var setups = h.SpotifySetups; h.SpotifySetups += "-missing";
            Check("no download: Spotify is not even closed", Fails(e.SwitchToSite) == Problem.SpotifyDownload && h.Running && h.Store != null);
            h.SpotifySetups = setups; h.StoreStays = true;
            Check("the Store version cannot be removed: nothing else is done", Fails(e.SwitchToSite) == Problem.StoreStays && !h.Events.Contains("setup") && h.Store != null, h.Events);
            h.StoreStays = false; h.SetupWorks = false;
            Check("the installer fails: tried again, then says so", Fails(e.SwitchToSite) == Problem.SpotifySetup && h.Events.EndsWith("remove-store setup setup setup setup "), h.Events);
            h.UseStore(); Directory.Delete(h.SpotifyDir, true);
            h.SetupWorks = true; h.StoreLingers = 1; h.Running = true; h.Events = "";
            e.SwitchToSite();
            Check("closed, old one removed, new one installed at the second try", h.Events == "close remove-store setup setup ", h.Events);
            Check("the Store shortcuts and Spicetify's copy are gone", !File.Exists(Path.Combine(h.Desktop, "Spotify (Spicetify).lnk")) && !h.StartEntries.Contains("Spotify (Spicetify).lnk") && !Directory.Exists(copy));
            Check("nothing is left in the temporary folder", !Directory.EnumerateFileSystemEntries(h.Temp).Any());
            var status = e.GetStatus();
            Check("Spotify still has to be opened once", status.Kind == SpotifyKind.Site && !status.LoggedIn && Fails(() => e.Install(All, true)) == Problem.NotLoggedIn && Fails(() => e.Repair(true)) == Problem.NotLoggedIn && !e.Repair(false).Acted);
            h.OpenSpotifyOnce(); h.ClearCalls();
            e.Install(status.Installed, true);
            Check("Spicetify is told where the new one is", h.Calls.Contains("config spotify_path " + h.SpotifyDir + " prefs_path " + Path.Combine(h.SpotifyDir, "prefs")), h.Calls);
            Check("the same extensions, with the repair task", h.Loaded("lyricsColor.js") && h.Loaded("lyricsStudy.js") && !h.Loaded("audioVisualizer.js") && RepairTask.Exists(h.TaskName));
            e.Uninstall(All);
            Check("and it all can be removed", h.Original && !h.InAppsList);
            Check("without the Store version there is nothing to switch", Fails(e.SwitchToSite) == Problem.NoSpotify);
        });

        Console.WriteLine("--- texts");
        Check("no text is empty", Strings.All.Values.All(t => t.Length > 0));
        Check("every step and problem has a text", Enum.GetNames(typeof(Step)).All(s => Strings.All.ContainsKey("Step." + s)) && Enum.GetNames(typeof(Problem)).All(p => Strings.All.ContainsKey("Problem." + p)));

        Console.WriteLine($"\n{passed} passed, {failed} failed.");
        return failed == 0 ? 0 : 1;
    }
}
