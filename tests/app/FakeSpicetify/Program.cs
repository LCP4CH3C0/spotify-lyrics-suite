// A stand-in for spicetify.exe with the behavior the app depends on. FAKE_ROOT is the
// temporary "computer"; FAKE_FAIL names a command that must fail; "silent" makes "apply"
// end without an error and without patching. Every call is written to calls.txt.
using System;
using System.IO;
using System.Linq;
using System.Threading;

internal static class Program
{
    private static string root, config, apps, backup;

    private static int Main(string[] args)
    {
        if (args.FirstOrDefault() == "sleep") { Thread.Sleep(60000); return 0; }
        root = Environment.GetEnvironmentVariable("FAKE_ROOT");
        config = Path.Combine(root, "Roaming", "spicetify", "config-xpui.ini");
        apps = Path.Combine(root, "Roaming", "Spotify", "Apps");
        backup = Path.Combine(root, "Roaming", "spicetify", "Backup");
        if (!File.Exists(config))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(config));
            File.WriteAllText(config, "[Setting]\ncurrent_theme = \n\n[AdditionalOptions]\nextensions = \ncustom_apps = \n\n[Backup]\nversion = \n");
        }
        if (args[0] == "-c") { Console.WriteLine(config); return 0; }
        File.AppendAllText(Path.Combine(root, "calls.txt"), string.Join(" ", args) + "\n");
        var fail = Environment.GetEnvironmentVariable("FAKE_FAIL") ?? "";
        if (args[0] == "config")
        {
            if (args[1] != "extensions") { for (var i = 1; i + 1 < args.Length; i += 2) if (!args[i].StartsWith("-")) Write(args[i], args[i + 1]); return 0; }
            var list = Read("extensions").Split('|').Where(v => v.Length > 0).ToList();
            if (args[2].EndsWith("-")) list.Remove(args[2].TrimEnd('-')); else list.Add(args[2]);
            Write("extensions", string.Join("|", list));
            return 0;
        }
        foreach (var command in args.Where(a => !a.StartsWith("-")))
        {
            Console.WriteLine("\x1B[32m" + command + "\x1B[0m");
            if (fail == command) { Console.Error.WriteLine("fake failure in " + command); return 1; }
            var spa = Path.Combine(apps, "xpui.spa");
            var folder = Path.Combine(apps, "xpui");
            if (command == "backup")
            {
                if (!File.Exists(spa)) { Console.WriteLine("already patched"); return 1; }
                Directory.CreateDirectory(backup);
                File.Copy(spa, Path.Combine(backup, "xpui.spa"), true);
                Write("version", "1.3.14.3042.gfake");
            }
            else if (command == "apply" && fail != "silent")
            {
                File.Delete(spa);
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                Directory.CreateDirectory(Path.Combine(folder, "extensions"));
                var enabled = Read("extensions").Split('|').Where(v => v.Length > 0).ToArray();
                foreach (var file in enabled) File.Copy(Path.Combine(root, "Roaming", "spicetify", "Extensions", file), Path.Combine(folder, "extensions", file));
                File.WriteAllText(Path.Combine(folder, "index.html"), string.Join("\n", enabled.Select(f => $"<script src='extensions/{f}'>")));
            }
            else if (command == "restore")
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                File.Copy(Path.Combine(backup, "xpui.spa"), spa, true);
            }
        }
        return 0;
    }

    private static string Read(string name) =>
        File.ReadAllLines(config).First(l => l.StartsWith(name + " ")).Split(new[] { '=' }, 2)[1].Trim();

    private static void Write(string name, string value) =>
        File.WriteAllLines(config, File.ReadAllLines(config).Select(l => l.StartsWith(name + " ") ? name + " = " + value : l).ToArray());
}
