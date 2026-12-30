using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace SpotifyLyrics
{
    /// <summary>Runs spicetify.exe, without a window, and reads its config file.</summary>
    public sealed class Spicetify
    {
        private static readonly Regex Colors = new Regex(@"\x1B\[[0-9;?]*[A-Za-z]");
        // Frames of its text animations: "| Applying...", "Patching files [12/306] ...".
        private static readonly Regex Animation = new Regex(@"^([-\\|/] |Patching files \[)");
        private readonly Action<string> log;
        public readonly string Exe;
        public string ConfigFile { get; private set; }
        public string ConfigDir => Path.GetDirectoryName(ConfigFile);
        public string ExtensionsDir => Path.Combine(ConfigDir, "Extensions");

        private readonly string[] flags;

        private Spicetify(string exe, string[] flags, Action<string> log) { Exe = exe; this.flags = flags; this.log = log; }

        public static Spicetify Find(Host host, Action<string> log)
        {
            var exe = host.FindOnPath("spicetify.exe");
            if (exe == null)
            {
                exe = Path.Combine(host.SpicetifyDir, "spicetify.exe");
                if (!File.Exists(exe)) return null;
            }
            var found = new Spicetify(exe, host.SpicetifyFlags, log);
            // "spicetify -c" prints the path of the config file; the extensions live next to it.
            var last = found.Run(false, "-c").Output.LastOrDefault(line => line.EndsWith(".ini", StringComparison.OrdinalIgnoreCase));
            found.ConfigFile = last != null && Path.IsPathRooted(last) ? last : Path.Combine(host.Roaming, "spicetify", "config-xpui.ini");
            return found;
        }

        public sealed class Result { public int Code; public List<string> Output; }

        public Result Run(bool logIt, params string[] arguments)
        {
            arguments = arguments.Concat(flags).ToArray();
            if (logIt) log("> spicetify " + string.Join(" ", arguments));
            var output = new List<string>();
            var start = new ProcessStartInfo(Exe, string.Join(" ", arguments.Select(a => a.Contains(" ") ? "\"" + a + "\"" : a)))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetTempPath(),
            };
            using (var process = new Process { StartInfo = start })
            using (var outputEnd = new CountdownEvent(2))
            {
                DataReceivedEventHandler read = (sender, e) =>
                {
                    if (e.Data == null) { try { outputEnd.Signal(); } catch (ObjectDisposedException) { } return; }
                    var line = Colors.Replace(e.Data, "").Trim();
                    if (line.Length == 0 || Animation.IsMatch(line)) return;
                    lock (output) output.Add(line);
                    if (logIt) log("  " + line);
                };
                process.OutputDataReceived += read;
                process.ErrorDataReceived += read;
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                // On the Microsoft Store version Spicetify asks "Continue backing up anyway? [y/N]".
                try { process.StandardInput.WriteLine("y"); process.StandardInput.Close(); } catch (IOException) { }
                if (!process.WaitForExit(5 * 60 * 1000))
                {
                    try { process.Kill(); } catch (InvalidOperationException) { }
                    lock (output) output.Add("Spicetify did not finish in 5 minutes.");
                    lock (output) return new Result { Code = -1, Output = output.ToList() };
                }
                // Not WaitForExit(): when Spicetify starts Spotify, Spotify can hold the
                // output open, and that call would wait until Spotify is closed.
                outputEnd.Wait(2000);
                lock (output) return new Result { Code = process.ExitCode, Output = output.ToList() };
            }
        }

        /// <summary>A value of config-xpui.ini, or "".</summary>
        public string ReadConfig(string section, string name)
        {
            if (!File.Exists(ConfigFile)) return "";
            var current = "";
            foreach (var line in File.ReadAllLines(ConfigFile))
            {
                var text = line.Trim();
                if (text.StartsWith("[") && text.EndsWith("]")) { current = text.Substring(1, text.Length - 2); continue; }
                var equals = text.IndexOf('=');
                if (equals > 0 && current == section && text.Substring(0, equals).Trim() == name) return text.Substring(equals + 1).Trim();
            }
            return "";
        }

        public List<string> ReadList(string section, string name) =>
            ReadConfig(section, name).Split('|').Select(v => v.Trim()).Where(v => v.Length > 0).ToList();

        public List<string> EnabledExtensions() => ReadList("AdditionalOptions", "extensions");
    }

    /// <summary>
    /// Installs Spicetify from its official GitHub release, the way its own install script
    /// does, and checks the file against the SHA-256 GitHub publishes for it.
    /// </summary>
    public static class SpicetifyInstaller
    {
        public static void Install(Host host, Action<string> log)
        {
            var json = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(Web.Text(host.SpicetifyRelease));
            var version = ((string)json["tag_name"]).TrimStart('v');
            var architecture = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "arm64"
                : RuntimeInformation.OSArchitecture == Architecture.X64 ? "x64" : "x32";
            var name = $"spicetify-{version}-windows-{architecture}.zip";
            var asset = ((object[])json["assets"]).Cast<Dictionary<string, object>>().FirstOrDefault(a => (string)a["name"] == name)
                ?? throw new InvalidDataException($"{name} is not in the latest Spicetify release.");
            var digest = asset.TryGetValue("digest", out var value) ? value as string : null;
            if (digest == null || !digest.StartsWith("sha256:")) throw new InvalidDataException($"GitHub gives no SHA-256 for {name}.");

            log($"Downloading {name}");
            var zip = Path.Combine(host.Temp, "spotify-lyrics-" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                Web.Download((string)asset["browser_download_url"], zip);
                using (var sha = SHA256.Create())
                using (var file = File.OpenRead(zip))
                {
                    var actual = string.Concat(sha.ComputeHash(file).Select(b => b.ToString("x2")));
                    if (!string.Equals(actual, digest.Substring(7), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"{name} does not match the SHA-256 published by GitHub.");
                }
                log("SHA-256 checked");
                Extract(zip, host.SpicetifyDir);
            }
            finally { File.Delete(zip); }
            host.AddToUserPath(host.SpicetifyDir);
            log($"Spicetify {version} installed in {host.SpicetifyDir}");
        }

        private static void Extract(string zip, string folder)
        {
            var root = Path.GetFullPath(folder) + "\\";
            using (var stream = File.OpenRead(zip))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                foreach (var entry in archive.Entries)
                {
                    var path = Path.GetFullPath(Path.Combine(root, entry.FullName));
                    if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Unexpected path in the zip: " + entry.FullName);
                    if (entry.Name.Length == 0) { Directory.CreateDirectory(path); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (var from = entry.Open())
                    using (var to = File.Create(path)) from.CopyTo(to);
                }
        }
    }

    public static class Web
    {
        private static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var client = new WebClient { Encoding = Encoding.UTF8 };
            client.Headers[HttpRequestHeader.UserAgent] = "SpotifyLyricsExtensions"; // GitHub's API asks for one
            return client;
        }

        public static string Text(string url) { using (var client = Client()) return client.DownloadString(url); }
        public static void Download(string url, string file) { using (var client = Client()) client.DownloadFile(url, file); }
    }
}
