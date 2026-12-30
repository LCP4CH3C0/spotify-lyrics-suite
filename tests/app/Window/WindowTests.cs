// Opens the app's real window on the made-up computer of TestHost.cs, clicks through it
// and saves a picture of each page.
//
//   dotnet run --project tests/app/Window -- pictures-folder
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SpotifyLyrics;

internal static class WindowTests
{
    private static int failed, picture;
    private static string folder;
    private static MainWindow window;

    [STAThread]
    private static int Main(string[] args)
    {
        folder = args[0];
        Directory.CreateDirectory(folder);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (s, e) =>
        {
            try { await Run(); }
            catch (Exception error) { failed++; Console.WriteLine("FAIL  " + error); }
            app.Shutdown();
        };
        app.Run();
        Console.WriteLine(failed == 0 ? "All window checks passed." : failed + " failed.");
        return failed == 0 ? 0 : 1;
    }

    private static async Task Run()
    {
        var host = new TestHost();
        try
        {
            await Open(host, null);
            Check("new computer: a choice, no uninstall", Visible("InstallArea") && !Visible("UninstallAll"));
            Save("choose");
            Click("InstallButton");
            await Until(() => Text("MessageTitle") != "");
            Save("working");
            await Until(() => Visible("YesButton"));
            Check("install ends well", Text("MessageTitle") == Strings.Get("DoneInstall"));
            Save("installed");
            Click("YesButton");
            await Until(() => Visible("HomePage"));
            Check("only the recommended ones were ticked", host.Loaded("lyricsStudy.js") && host.Loaded("lyricsColor.js") && !host.Loaded("audioVisualizer.js"));
            Check("then the installed page", Visible("UninstallAll") && Visible("UpdateButton") && !Visible("LostBox") && Switch.IsChecked == true);
            Save("home");

            Switch.IsChecked = false; Switch.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Check("the page stays while the switch works", Visible("HomePage") && !Visible("MessagePage"));
            await Until(() => !RepairTask.Exists(host.TaskName) && Find("HomePage").IsHitTestVisible);
            Check("the switch turns the task off", Switch.IsChecked == false);
            Switch.IsChecked = true; Switch.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            await Until(() => RepairTask.Exists(host.TaskName) && Find("HomePage").IsHitTestVisible);
            Check("and on", Switch.IsChecked == true);
            await Task.Delay(500);

            var height = window.ActualHeight;
            Click("UninstallAll");
            await Task.Delay(200);
            Check("a question does not shrink the window", Visible("NoButton") && window.ActualHeight == height);
            Click("NoButton");
            Check("cancel goes straight back, without loading", Visible("HomePage") && Visible("UninstallAll") && !Visible("MessagePage"));
            await Task.Delay(200);
            Check("and the window has the same size", window.ActualHeight == height);

            window.Close();
            host.UpdateSpotify();
            host.Running = true;
            await Open(host, null);
            Check("after a Spotify update: the notice", Visible("LostBox"));
            Save("lost");
            Click("LostRepair");
            Check("Spotify is open: asks before closing it", Visible("NoButton") && Text("MessageTitle") == Strings.Get("RestartTitle") && host.Running);
            Save("restart");
            Click("YesButton");
            await Until(() => !Visible("MessageButtons"));
            await Until(() => Visible("YesButton"));
            Check("repaired", Text("MessageTitle") == Strings.Get("DoneRepair") && host.Loaded("lyricsColor.js"));
            Click("YesButton");
            await Until(() => Visible("HomePage"));

            Environment.SetEnvironmentVariable("FAKE_FAIL", "apply");
            host.Running = false;
            Click("UpdateButton");
            await Until(() => Visible("YesButton"));
            Click("DetailsButton");
            Check("a failure explains itself, with details", Text("MessageText") == Strings.Get("Problem.Patch") && ((TextBox)Find("DetailsText")).Text.Contains("fake failure"));
            await Task.Delay(200);
            Save("failed");
            Environment.SetEnvironmentVariable("FAKE_FAIL", null);
            window.Close();

            // What the "Uninstall Lyrics Color" entry of the Start menu opens.
            await Open(host, "lyricsColor");
            Check("--remove asks first", Visible("NoButton") && Text("MessageTitle") == Strings.Get("ConfirmOneTitle", "Lyrics Color") && host.Loaded("lyricsColor.js"));
            Save("remove-one");
            Click("YesButton");
            await Until(() => Visible("YesButton") && !Visible("NoButton"));
            Click("YesButton");
            await Until(() => Visible("HomePage"));
            Check("only that one is gone", !host.Loaded("lyricsColor.js") && host.Loaded("lyricsStudy.js"));
            Save("home-two");
            window.Close();

            // What Settings > Apps > Uninstall opens.
            await Open(host, "all");
            Save("uninstall");
            Click("NoButton");
            await Until(() => Visible("HomePage"));
            Check("cancel changes nothing", host.InAppsList && host.Loaded("lyricsStudy.js"));
            Click("UninstallAll");
            Click("YesButton");
            await Until(() => Visible("YesButton") && !Visible("NoButton"));
            Check("everything is gone", Text("MessageTitle") == Strings.Get("DoneRemoveAll") && host.Original && !host.InAppsList);
            Save("uninstalled");
            window.Close();

            // The Microsoft Store version: cancel, keep it, or switch.
            host.UseStore();
            await Open(host, null);
            Click("InstallButton");
            Check("the Store version: offers the other one", Visible("NoButton") && Visible("OtherButton") && Text("MessageTitle") == Strings.Get("StoreTitle"));
            await Task.Delay(100);
            Save("store");
            Click("NoButton");
            Check("cancel goes back", Visible("InstallArea"));
            Click("InstallButton");
            Click("OtherButton");
            await Until(() => Visible("YesButton") && Text("MessageTitle") == Strings.Get("DoneInstall"));
            Check("keep: installed on the Store version", host.Store != null && Text("MessageText").Contains("shortcut"));
            Click("YesButton");
            await Until(() => Visible("HomePage"));
            Check("and it can still switch later", Visible("SwitchButton") && !Visible("RepairRow"));
            Save("store-home");
            Click("SwitchButton");
            Check("no Keep button there", Visible("NoButton") && !Visible("OtherButton"));
            Directory.Delete(host.SpotifyDir, true); // where the fake had worked
            Click("YesButton");
            await Until(() => Text("MessageTitle") == Strings.Get("SwitchedTitle") && Visible("YesButton"));
            Check("switched: asks to open Spotify and log in", host.Store == null && !Visible("NoButton") && !Text("SpotifyText").Contains("Store"));
            Save("switched");
            Click("YesButton");
            await Task.Delay(1500);
            Check("Continue too early: still asks", Text("MessageTitle") == Strings.Get("SwitchedTitle") && Visible("YesButton"));
            host.OpenSpotifyOnce();
            Click("YesButton");
            await Until(() => Text("MessageTitle") == Strings.Get("DoneInstall") && Visible("YesButton"));
            Check("then the same extensions are installed", host.Loaded("lyricsStudy.js") && host.Loaded("lyricsColor.js"));
            window.Close();

            host.Elevated = true;
            await Open(host, null);
            Check("as administrator: says how to open it", Text("MessageText") == Strings.Get("Problem.Elevated"));
            window.Close();
        }
        finally { host.CleanUp(); }
    }

    private static async Task Open(TestHost host, string ask)
    {
        window = new MainWindow(host, ask) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -3000, Top = 0, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        await Until(() => Visible("HomePage") || Visible("YesButton"));
        if (ask != null) await Until(() => Visible("NoButton"));
    }

    private static CheckBox Switch => (CheckBox)Find("AutoRepair");
    private static FrameworkElement Find(string name) => (FrameworkElement)window.FindName(name);
    private static bool Visible(string name) => Find(name).IsVisible;
    private static string Text(string name) => ((TextBlock)Find(name)).Text;
    private static void Click(string name) => Find(name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static async Task Until(Func<bool> ready)
    {
        for (var i = 0; i < 300; i++) { await Task.Delay(50); if (ready()) return; }
        throw new TimeoutException("The window did not get there. It shows: " + Text("MessageTitle") + " / " + Text("MessageText") + "\n" + ((TextBox)Find("DetailsText")).Text);
    }

    private static void Check(string name, bool ok)
    {
        if (!ok) failed++;
        Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name);
    }

    private static void Save(string name)
    {
        window.UpdateLayout();
        var content = (FrameworkElement)window.Content;
        var width = content.ActualWidth + content.Margin.Left + content.Margin.Right;
        var height = content.ActualHeight + content.Margin.Top + content.Margin.Bottom;
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(window.Background, null, new Rect(0, 0, width, height));
            drawing.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, width, height) }, null, new Rect(0, 0, width, height));
        }
        var bitmap = new RenderTargetBitmap((int)(width * 1.5), (int)(height * 1.5), 144, 144, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (var file = File.Create(Path.Combine(folder, $"{++picture:00}-{name}.png"))) encoder.Save(file);
    }
}
