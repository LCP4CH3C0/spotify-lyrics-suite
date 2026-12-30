using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using Microsoft.Win32;
using SpotifyLyrics;

/// <summary>The made-up computer of the tests: a temporary folder and names of its own.</summary>
internal sealed class TestHost : Host
{
    public readonly string Root;
    public bool Elevated, Running, Stuck = false;
    public string Events = "";
    public string Store = null;
    public readonly string RegistryRoot;
    public static readonly string Fake = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "spicetify.exe");

    public TestHost()
    {
        // Names of its own, so that several test runs can go on at the same time.
        var id = Guid.NewGuid().ToString("N").Substring(0, 8);
        Root = Path.Combine(Path.GetTempPath(), "slx-test-" + id);
        RegistryRoot = @"Software\SpotifyLyricsExtensionsTest-" + id;
        WorkMutex = @"Local\SpotifyLyricsExtensionsTest-" + id;
        string Folder(params string[] parts) { var p = Path.Combine(new[] { Root }.Concat(parts).ToArray()); Directory.CreateDirectory(p); return p; }
        Roaming = Folder("Roaming"); Local = Folder("Local"); StartMenu = Folder("Start"); Desktop = Folder("Desktop"); Temp = Folder("Temp");
        UninstallKey = RegistryRoot + @"\Uninstall"; EnvironmentKey = RegistryRoot + @"\Environment";
        TaskName = "Spotify lyrics extensions - TEST " + id;
        SelfPath = Path.Combine(Folder("Downloads"), "SpotifyLyricsExtensions.exe");
        File.Copy(Fake, SelfPath);
        RawBase = "file:///" + Path.Combine(Root, "raw").Replace('\\', '/');
        foreach (var e in Catalog.All) File.WriteAllText(Path.Combine(Folder("raw", e.Repo.Replace('/', '\\'), "main", "extension"), e.File), "// " + e.Id);
        Folder("Roaming", "Spotify", "Apps");
        File.Copy(Fake, SpotifyExe);
        File.WriteAllText(Path.Combine(SpotifyDir, "prefs"), "");
        File.WriteAllText(Path.Combine(SpotifyApps, "xpui.spa"), "original");
        Registry.CurrentUser.DeleteSubKeyTree(RegistryRoot, false);
        using (var key = Registry.CurrentUser.CreateSubKey(EnvironmentKey)) key.SetValue("Path", @"%USERPROFILE%\bin;C:\Other", RegistryValueKind.ExpandString);
        Environment.SetEnvironmentVariable("FAKE_ROOT", Root);
        Environment.SetEnvironmentVariable("FAKE_FAIL", null);
        MakeRelease(true);
    }

    public void MakeRelease(bool goodHash)
    {
        var zip = Path.Combine(Root, "spicetify.zip");
        File.Delete(zip);
        using (var stream = File.Create(zip))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
        using (var entry = archive.CreateEntry("spicetify.exe").Open())
        {
            var bytes = File.ReadAllBytes(Fake);
            entry.Write(bytes, 0, bytes.Length);
        }
        string hash;
        using (var sha = SHA256.Create()) hash = goodHash ? string.Concat(sha.ComputeHash(File.ReadAllBytes(zip)).Select(b => b.ToString("x2"))) : new string('0', 64);
        var assets = string.Join(",", new[] { "x64", "arm64", "x32" }.Select(a => $"{{\"name\":\"spicetify-2.0.0-windows-{a}.zip\",\"digest\":\"sha256:{hash}\",\"browser_download_url\":\"file:///{zip.Replace('\\', '/')}\"}}"));
        var json = Path.Combine(Root, "release.json");
        File.WriteAllText(json, $"{{\"tag_name\":\"v2.0.0\",\"assets\":[{assets}]}}");
        SpicetifyRelease = "file:///" + json.Replace('\\', '/');
    }

    /// <summary>A Spicetify that was on the computer before the app.</summary>
    public void AddOwnSpicetify()
    {
        Directory.CreateDirectory(SpicetifyDir);
        File.Copy(Fake, Path.Combine(SpicetifyDir, "spicetify.exe"));
    }

    public override bool IsElevated => Elevated;
    public override bool SpotifyRunning => Running;
    public override bool CloseSpotify() { if (Stuck) return false; Events += "close "; Running = false; return true; }
    public override void StartSpotify() { Events += "minimized "; Running = true; }
    public override string FindStoreSpotify() => Store;
    public bool Signed = true, SetupWorks = true, StoreStays = false;
    public override bool IsFromSpotify(string file) => Signed && File.ReadAllText(file) == "setup";
    public override int RunSpotifySetup(string file)
    {
        Events += "setup ";
        if (Store != null || StoreLingers-- > 0) return 29; // as the real one: it refuses while the Store version is there
        if (!SetupWorks) return 1;
        Directory.CreateDirectory(SpotifyApps);
        File.Copy(Fake, SpotifyExe, true);
        File.WriteAllText(Path.Combine(SpotifyApps, "xpui.spa"), "original");
        return 0;
    }
    public int StoreLingers = 0;
    public override void RemoveStoreSpotify()
    {
        Events += "remove-store ";
        if (StoreStays) return;
        Directory.Delete(Store, true); Directory.Delete(Path.Combine(Local, "Packages"), true);
        Store = null;
    }

    /// <summary>The Microsoft Store version of Spotify instead of the one from spotify.com.</summary>
    public void UseStore()
    {
        SetupRetryDelay = 10;
        if (Directory.Exists(SpotifyDir)) Directory.Delete(SpotifyDir, true);
        Store = Path.Combine(Root, "StorePackage");
        Directory.CreateDirectory(Store);
        File.Copy(Fake, Path.Combine(Store, "Spotify.exe"));
        var settings = Path.Combine(Local, "Packages", "SpotifyAB.SpotifyMusic_x", "LocalState", "Spotify");
        Directory.CreateDirectory(settings); File.WriteAllText(Path.Combine(settings, "prefs"), "");
        Directory.CreateDirectory(SpotifyApps); File.WriteAllText(Path.Combine(SpotifyApps, "xpui.spa"), "original"); // where the fake works
        SpotifySetups = "file:///" + Path.Combine(Root, "setups").Replace('\\', '/');
        Directory.CreateDirectory(Path.Combine(Root, "setups"));
        foreach (var name in new[] { "SpotifyFullSetupX64.exe", "SpotifyFullSetupARM64.exe", "SpotifySetup.exe" }) File.WriteAllText(Path.Combine(Root, "setups", name), "setup");
    }

    /// <summary>What Spotify leaves the first time it is opened.</summary>
    public void OpenSpotifyOnce() => File.WriteAllText(Path.Combine(SpotifyDir, "prefs"), "");
    public override string FindOnPath(string file) => null;

    public string ConfigDir => Path.Combine(Roaming, "spicetify");
    public string Config => Path.Combine(ConfigDir, "config-xpui.ini");
    public string Calls { get { var f = Path.Combine(Root, "calls.txt"); return File.Exists(f) ? File.ReadAllText(f) : ""; } }
    public void ClearCalls() => File.Delete(Path.Combine(Root, "calls.txt"));
    /// <summary>Spotify loads it. The real Spicetify leaves the file of a removed extension there, but out of index.html.</summary>
    public bool Loaded(string file) => !File.Exists(Path.Combine(SpotifyApps, "xpui.spa")) && File.Exists(Path.Combine(SpotifyApps, "xpui", "extensions", file))
        && File.ReadAllText(Path.Combine(SpotifyApps, "xpui", "index.html")).Contains("extensions/" + file);
    public bool Original => File.Exists(Path.Combine(SpotifyApps, "xpui.spa")) && !Directory.Exists(Path.Combine(SpotifyApps, "xpui"));
    public void SetConfig(string name, string value) => File.WriteAllLines(Config, File.ReadAllLines(Config).Select(l => l.StartsWith(name + " ") ? name + " = " + value : l).ToArray());
    public string UserPath => ReadUserPath(out _);
    public bool InAppsList { get { using (var key = Registry.CurrentUser.OpenSubKey(UninstallKey)) return key != null; } }
    public string[] StartEntries => Directory.GetFiles(StartMenu).Select(Path.GetFileName).OrderBy(n => n).ToArray();
    /// <summary>What Spotify's update does: new version, original files back.</summary>
    public void UpdateSpotify() { Reinstall(); SetConfig("version", "1.3.13.1000.gold"); }
    public void Reinstall() => File.WriteAllText(Path.Combine(SpotifyApps, "xpui.spa"), "original");

    public void CleanUp()
    {
        RepairTask.Remove(TaskName);
        Registry.CurrentUser.DeleteSubKeyTree(RegistryRoot, false);
        try { Directory.Delete(Root, true); } catch (Exception) { }
    }
}
