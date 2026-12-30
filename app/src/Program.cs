using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;

namespace SpotifyLyrics
{
    /// <summary>
    /// SpotifyLyricsExtensions.exe                    opens the window
    ///   --repair                                     what the scheduled task runs; no window
    ///   --uninstall                                  opens the window asking to uninstall everything
    ///   --remove lyricsColor                         opens the window asking to remove that one
    ///   --install lyricsColor,lyricsStudy --quiet    no window; the exit code is 0 when it worked
    ///   --uninstall --quiet, --remove id --quiet     same
    ///   --no-auto-repair                             with --install: do not create the scheduled task
    ///   --log file                                   with --quiet or --repair: write the details there
    /// </summary>
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            string Value(string name) { var i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            var host = new Host();

            if (args.Contains("--repair") || args.Contains("--quiet")) return Quiet(host, args, Value);

            // One window: opening the app again brings the first one to the front.
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\SpotifyLyricsExtensions.Show", out var first))
            {
                if (!first) { show.Set(); return 0; }
                try { Engine.CleanTemp(host.Temp); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
                var window = new MainWindow(host, args.Contains("--uninstall") ? "all" : Value("--remove"));
                var wait = ThreadPool.RegisterWaitForSingleObject(show, (state, timedOut) => window.Dispatcher.BeginInvoke(new Action(window.BringToFront)), null, -1, false);
                var app = new Application();
                app.Run(window);
                wait.Unregister(null);
                return 0;
            }
        }

        private static int Quiet(Host host, string[] args, Func<string, string> value)
        {
            var log = new StringBuilder();
            var engine = new Engine(host);
            engine.Log += line => { lock (log) log.AppendLine(line); };
            var code = 0;
            try
            {
                List<string> Ids(string text) => text.Split(',').Select(id => (Catalog.Find(id.Trim()) ?? throw new ArgumentException("Unknown extension: " + id)).Id).ToList();
                if (args.Contains("--repair")) code = engine.Repair(false).Ok ? 0 : 1;
                else if (args.Contains("--install")) engine.Install(Ids(value("--install") ?? ""), !args.Contains("--no-auto-repair"));
                else if (args.Contains("--uninstall")) engine.Uninstall(Catalog.All.Select(e => e.Id).ToList());
                else if (args.Contains("--remove")) engine.Uninstall(Ids(value("--remove") ?? ""));
                else throw new ArgumentException("Nothing to do.");
            }
            catch (Exception e)
            {
                log.AppendLine(e is EngineException known ? $"FAILED ({known.Problem}): {e.Message}" : "FAILED: " + e);
                code = 1;
            }
            if (value("--log") is string file) File.WriteAllText(file, log.ToString());
            return code;
        }
    }
}
