using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;

namespace SpotifyLyrics
{
    /// <summary>
    /// Every place on the computer the engine reads or changes. The tests build one that
    /// points at a temporary folder, so they never touch the real Spotify.
    /// </summary>
    public class Host
    {
        public string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        public string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        public string StartMenu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        public string Desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        public string Temp = Path.GetTempPath();
        public string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SpotifyLyricsExtensions";
        public string EnvironmentKey = "Environment";
        public string TaskName = "Spotify lyrics extensions - repair after Spotify update";
        public string SpotifyProcess = "Spotify";
        public string WorkMutex = @"Local\SpotifyLyricsExtensions.Work";
        public string RawBase = "https://raw.githubusercontent.com";
        public string SpicetifyRelease = "https://api.github.com/repos/spicetify/cli/releases/latest";

        /// <summary>Where Spotify keeps its own installers; winget uses the same ones.</summary>
        public string SpotifySetups = "https://download.scdn.co";

        public int SetupRetryDelay = 5000;

        /// <summary>Added to every spicetify command. Only the tests use it.</summary>
        public string[] SpicetifyFlags = new string[0];

        /// <summary>The .exe that is running. It changes when the app moves itself away to be removed.</summary>
        public string SelfPath = Process.GetCurrentProcess().MainModule.FileName;

        public string InstallDir => Path.Combine(Local, "Programs", "Spotify Lyrics Extensions");
        public string InstalledExe => Path.Combine(InstallDir, "SpotifyLyricsExtensions.exe");
        public string SpotifyDir => Path.Combine(Roaming, "Spotify");
        public string SpotifyExe => Path.Combine(SpotifyDir, "Spotify.exe");
        public string SpotifyApps => Path.Combine(SpotifyDir, "Apps");
        public string SpicetifyDir => Path.Combine(Local, "spicetify");

        public virtual bool IsElevated
        {
            get
            {
                using (var identity = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        /// <summary>Folder of the Microsoft Store version of Spotify, or null.</summary>
        public virtual string FindStoreSpotify()
        {
            const string packages = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
            using (var key = Registry.CurrentUser.OpenSubKey(packages))
            {
                if (key == null) return null;
                foreach (var name in key.GetSubKeyNames().Where(n => n.StartsWith("SpotifyAB.SpotifyMusic_", StringComparison.OrdinalIgnoreCase)))
                    using (var package = key.OpenSubKey(name))
                    {
                        var folder = package?.GetValue("PackageRootFolder") as string;
                        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder)) return folder;
                    }
            }
            return null;
        }

        /// <summary>Is this file signed by Spotify, and unchanged since?</summary>
        public virtual bool IsFromSpotify(string file) => Signature.IsValid(file, "Spotify AB");

        /// <summary>Installs the spotify.com version for this user, without opening it. Returns the exit code.</summary>
        public virtual int RunSpotifySetup(string file) => RunHidden(file, "/silent /skip-app-launch", 10);

        /// <summary>Removes the Microsoft Store version of this user. Only PowerShell has a command for it.</summary>
        public virtual void RemoveStoreSpotify() => RunHidden(
            Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -Command \"Get-AppxPackage -Name SpotifyAB.SpotifyMusic | Remove-AppxPackage\"", 5);

        private static int RunHidden(string file, string arguments, int minutes)
        {
            using (var process = Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() }))
            {
                if (!process.WaitForExit(minutes * 60 * 1000)) throw new TimeoutException(Path.GetFileName(file) + " did not finish.");
                return process.ExitCode;
            }
        }

        public virtual string FindOnPath(string file)
        {
            var folders = (Environment.GetEnvironmentVariable("PATH") ?? "") + ";" + ReadUserPath(out _);
            foreach (var folder in folders.Split(';'))
            {
                try
                {
                    var path = Path.Combine(Environment.ExpandEnvironmentVariables(folder.Trim().Trim('"')), file);
                    if (Path.IsPathRooted(path) && File.Exists(path)) return path;
                }
                catch (ArgumentException) { } // a broken entry in PATH
            }
            return null;
        }

        /// <summary>Spotify's processes of this user; another user of the computer may have their own.</summary>
        private Process[] SpotifyProcesses()
        {
            int session;
            using (var self = Process.GetCurrentProcess()) session = self.SessionId;
            return Process.GetProcessesByName(SpotifyProcess).Where(p => p.SessionId == session).ToArray();
        }

        public virtual bool SpotifyRunning
        {
            get
            {
                var all = SpotifyProcesses();
                foreach (var process in all) process.Dispose();
                return all.Length > 0;
            }
        }

        /// <summary>Closes Spotify and waits until all of its processes are gone. False when one stays.</summary>
        public virtual bool CloseSpotify()
        {
            for (var i = 0; i < 40; i++)
            {
                var all = SpotifyProcesses();
                if (all.Length == 0)
                {
                    Thread.Sleep(1000); // Windows still releases its files and its single-instance lock
                    if (!SpotifyRunning) return true;
                    continue;
                }
                foreach (var process in all)
                {
                    try { process.Kill(); } catch (Exception) { } // already closing
                    process.Dispose();
                }
                Thread.Sleep(250);
            }
            return false;
        }

        public virtual void StartSpotify()
        {
            using (Process.Start(new ProcessStartInfo(SpotifyExe, "--minimized") { UseShellExecute = true, WorkingDirectory = SpotifyDir })) { }
        }

        // PATH is read and written without expanding %VARIABLES%, and keeps its registry
        // type. Environment.SetEnvironmentVariable would write the expanded text back.
        public string ReadUserPath(out RegistryValueKind kind)
        {
            kind = RegistryValueKind.ExpandString;
            using (var key = Registry.CurrentUser.OpenSubKey(EnvironmentKey))
            {
                if (key?.GetValue("Path", null, RegistryValueOptions.DoNotExpandEnvironmentNames) is string value)
                {
                    kind = key.GetValueKind("Path");
                    return value;
                }
            }
            return "";
        }

        public void AddToUserPath(string folder)
        {
            var path = ReadUserPath(out var kind);
            if (path.Split(';').Any(p => SameFolder(p, folder))) return;
            WriteUserPath(path.Length == 0 ? folder : path.TrimEnd(';') + ";" + folder, kind);
        }

        public bool RemoveFromUserPath(string folder)
        {
            var path = ReadUserPath(out var kind);
            var parts = path.Split(';');
            if (!parts.Any(p => SameFolder(p, folder))) return false;
            WriteUserPath(string.Join(";", parts.Where(p => !SameFolder(p, folder))), kind);
            return true;
        }

        private static bool SameFolder(string a, string b) =>
            string.Equals(Environment.ExpandEnvironmentVariables(a).Trim().TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        private void WriteUserPath(string value, RegistryValueKind kind)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(EnvironmentKey)) key.SetValue("Path", value, kind);
            // Tell open programs (Explorer) that the variables changed.
            SendMessageTimeout(new IntPtr(0xffff), 0x001A, IntPtr.Zero, "Environment", 0x0002, 2000, out _);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);
    }
}
