using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using static SpotifyLyrics.Strings;

namespace SpotifyLyrics
{
    public partial class MainWindow : Window
    {
        private const string Project = "https://github.com/LCP4CH3C0/spotify-lyrics-suite";
        private readonly Host host;
        private readonly Engine engine;
        private readonly StringBuilder details = new StringBuilder();
        private readonly Dictionary<string, CheckBox> choices = new Dictionary<string, CheckBox>();
        private Status status;
        private bool working;
        private Action onYes, onNo, onOther;

        /// <param name="host">The computer.</param>
        /// <param name="ask">Start with a question: "all", the id of an extension, or null.</param>
        public MainWindow(Host host, string ask)
        {
            this.host = host;
            engine = new Engine(host);
            InitializeComponent();

            SetTexts();

            engine.Log += line => Dispatcher.BeginInvoke(new Action(() =>
            {
                details.AppendLine(line);
                if (DetailsText.IsVisible) ShowDetails();
            }));
            engine.Progress += step => Dispatcher.BeginInvoke(new Action(() => { if (working) MessageTitle.Text = Get("Step." + step); }));

            SourceInitialized += (s, e) =>
            {
                // Title bar in the color of the header (Windows 11; Windows 10 ignores it). COLORREF is 0xBBGGRR.
                int green = 0x355E1B, white = 0xFFFFFF;
                var handle = new WindowInteropHelper(this).Handle;
                DwmSetWindowAttribute(handle, 35, ref green, 4);
                DwmSetWindowAttribute(handle, 36, ref white, 4);
                // What shows for an instant when the window grows; it is black by default.
                HwndSource.FromHwnd(handle).CompositionTarget.BackgroundColor = ((SolidColorBrush)Brush("Back")).Color;
            };
            Loaded += async (s, e) => await Start(ask);
            // Closing in the middle would leave Spotify half changed.
            Closing += (s, e) => e.Cancel = working;

            YesButton.Click += (s, e) => onYes?.Invoke();
            NoButton.Click += (s, e) => onNo?.Invoke();
            OtherButton.Click += (s, e) => onOther?.Invoke();
            SwitchButton.Click += (s, e) => AskSwitch(status.Installed);
            DetailsButton.Click += (s, e) =>
            {
                DetailsText.Visibility = DetailsText.IsVisible ? Visibility.Collapsed : Visibility.Visible;
                ShowDetails();
            };
            ProjectPage.Click += (s, e) => Process.Start(new ProcessStartInfo(Project) { UseShellExecute = true });
            UninstallAll.Click += (s, e) => AskUninstallAll();
            InstallButton.Click += (s, e) =>
            {
                var ids = choices.Where(c => c.Value.IsChecked == true).Select(c => c.Key).ToList();
                if (status.Kind == SpotifyKind.Store) AskSwitch(ids, () => Install(ids, false));
                else Install(ids, AutoRepair.IsChecked == true);
            };
            UpdateButton.Click += (s, e) => Install(status.Installed, status.AutoRepair);
            RepairButton.Click += (s, e) => { if (status.Lost) AskRestart(Repair); else Repair(); };
            LostRepair.Click += (s, e) => AskRestart(Repair);
            AutoRepair.Click += (s, e) => { if (status.Installed.Count > 0) SetAutoRepair(AutoRepair.IsChecked == true); };
        }

        private void SetTexts()
        {
            Subtitle.Text = Get("Subtitle");
            LostText.Text = Get("Lost");
            LostRepair.Content = RepairButton.Content = Get("RepairNow");
            UpdateButton.Content = Get("Update");
            RepairTitle.Text = Get("RepairTitle");
            AutoRepairText.Text = Get("AutoRepair");
            InstallNote.Text = Get("InstallNote");
            InstallButton.Content = Get("Install");
            SwitchButton.Content = Get("StoreSwitchLong");
            UninstallAll.Content = Get("UninstallAll");
            ProjectPage.Content = Get("ProjectPage");
            DetailsButton.Content = Get("Details");
            AutomationProperties.SetName(AutoRepair, Get("AutoRepair"));
            NotSpotify.Text = Get("NotSpotify");
        }

        public void BringToFront()
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        private async Task Start(string ask)
        {
            if (host.IsElevated) { ShowEnd(Get("Failed"), Get("Problem.Elevated")); return; }
            await ShowHome();
            if (ask == "all") AskUninstallAll();
            else if (ask != null && status != null && status.Installed.Contains(ask)) AskRemove(Catalog.Find(ask));
        }

        // ---------------------------------------------------------------- pages

        private async Task ShowHome()
        {
            // Only the first time. Later the page on screen stays until the new one is ready.
            if (status == null) ShowMessage(Get("Loading"), "", false);
            try { status = await Task.Run(() => engine.GetStatus()); }
            catch (Exception e) { details.AppendLine(e.ToString()); ShowEnd(Get("Failed"), Get("Problem.Other")); return; }

            SpotifyText.Text = status.Kind == SpotifyKind.None ? "" : Get(status.Kind == SpotifyKind.Store ? "SpotifyStore" : "Spotify", status.SpotifyVersion);
            var any = status.Installed.Count > 0;
            // Without Spotify there is nothing to do, except to remove what was installed.
            if (!any && (status.Kind == SpotifyKind.None || !status.LoggedIn))
            {
                ShowEnd("Spotify", Get(status.Kind == SpotifyKind.None ? "Problem.NoSpotify" : "Problem.NotLoggedIn"), offerDetails: false);
                if (status.Kind != SpotifyKind.None) Buttons(Get("Continue"), async () => await ShowHome(), null, null);
                return;
            }

            Show(LostBox, status.Lost);
            Show(UpdateButton, any);
            Show(InstallArea, !any);
            Show(RepairRow, any && status.Kind == SpotifyKind.Site);
            Show(SwitchButton, any && status.Kind == SpotifyKind.Store);
            ListTitle.Text = Get(any ? "InstalledTitle" : "ChooseTitle");
            List.Children.Clear();
            choices.Clear();
            foreach (var extension in Catalog.All) List.Children.Add(any ? InstalledRow(extension) : ChoiceRow(extension));

            var store = status.Kind == SpotifyKind.Store;
            AutoRepair.IsEnabled = !store;
            AutoRepair.IsChecked = !store && (any ? status.AutoRepair : true);
            Show(AutoRepairText, !store);
            AutoRepairNote.Text = Get(store ? "StoreNote" : "AutoRepairNote");
            LastCheck.Text = status.LastCheck == null ? "" : Get(status.LastCheckOk ? "LastOk" : "LastBad", status.LastCheck.Value.ToString("g"));
            LastCheck.Foreground = Brush(status.LastCheckOk ? "Soft" : "Bad");

            BackHome();
        }

        private void BackHome()
        {
            Show(UninstallAll, status.Installed.Count > 0);
            Show(MessagePage, false);
            Show(HomePage, true);
        }

        private static StackPanel NameAndText(Extension extension, bool installed)
        {
            var name = new TextBlock { FontWeight = FontWeights.SemiBold };
            name.Inlines.Add(extension.Name);
            var panel = new StackPanel();
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(name);
            // "Recommended" stays after the install, as a tag; "Installed" is plain text next to it.
            var tag = new TextBlock { Text = Get(extension.Recommended ? "Recommended" : "Optional"), FontSize = 11.5 };
            tag.SetResourceReference(TextBlock.ForegroundProperty, extension.Recommended ? "AccentText" : "Soft");
            var tagBox = new Border { Child = tag, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(7, 0, 7, 1), Margin = new Thickness(10, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            tagBox.SetResourceReference(Border.BorderBrushProperty, extension.Recommended ? "AccentSoft" : "Line");
            if (extension.Recommended) tagBox.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            line.Children.Add(tagBox);
            if (installed)
            {
                var state = new TextBlock { Text = "✓ " + Get("Installed"), FontSize = 12, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                state.SetResourceReference(TextBlock.ForegroundProperty, "Good");
                line.Children.Add(state);
            }
            panel.Children.Add(line);
            var text = new TextBlock { Text = Get(extension.Id), Margin = new Thickness(0, 2, 0, 0) };
            text.SetResourceReference(StyleProperty, "Note");
            panel.Children.Add(text);
            return panel;
        }

        private UIElement ChoiceRow(Extension extension)
        {
            var box = new CheckBox { IsChecked = extension.Recommended, Content = NameAndText(extension, false), Margin = new Thickness(0, 0, 0, 14) };
            AutomationProperties.SetName(box, extension.Name);
            RoutedEventHandler changed = (s, e) => InstallButton.IsEnabled = choices.Values.Any(c => c.IsChecked == true);
            box.Checked += changed;
            box.Unchecked += changed;
            choices[extension.Id] = box;
            return box;
        }

        private UIElement InstalledRow(Extension extension)
        {
            var installed = status.Installed.Contains(extension.Id);
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            var button = new Button { Content = Get(installed ? "Remove" : "Install"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(16, 0, 0, 0), MinWidth = 92 };
            AutomationProperties.SetName(button, Get(installed ? "RemoveOne" : "InstallOne", extension.Name));
            button.Click += (s, e) => { if (installed) AskRemove(extension); else Install(new List<string> { extension.Id }, status.AutoRepair); };
            DockPanel.SetDock(button, Dock.Right);
            row.Children.Add(button);
            row.Children.Add(NameAndText(extension, installed));
            return row;
        }

        private void ShowMessage(string title, string text, bool busy)
        {
            // A window that shrinks and grows between two pages blinks: keep the size.
            if (HomePage.IsVisible) MinHeight = Math.Max(MinHeight, ActualHeight);
            MessageTitle.Text = title;
            MessageText.Text = text;
            Show(MessageText, text.Length > 0);
            Show(Bar, true);
            Show(DetailsButton, busy);
            Show(DetailsText, false);
            Show(MessageButtons, false);
            Show(HomePage, false);
            Show(UninstallAll, false);
            Show(MessagePage, true);
        }

        private void Ask(string title, string text, string yes, Action action)
        {
            ShowMessage(title, text, false);
            Show(Bar, false);
            Buttons(yes, action, Get("Cancel"), BackHome);
            NoButton.Focus();
        }

        private void ShowEnd(string title, string text, bool offerDetails = true, bool close = true)
        {
            ShowMessage(title, text, false);
            Show(Bar, false);
            Show(DetailsButton, offerDetails && details.Length > 0);
            if (close) Buttons(Get("Close"), Close, null, null);
            else Buttons(Get("OK"), async () => await ShowHome(), null, null);
            YesButton.Focus();
        }

        private void Buttons(string yes, Action yesAction, string no, Action noAction)
        {
            YesButton.Content = yes;
            onYes = yesAction;
            NoButton.Content = no;
            onNo = noAction;
            Show(NoButton, no != null);
            Show(OtherButton, false);
            Show(MessageButtons, true);
        }

        private void ShowDetails()
        {
            DetailsText.Text = details.ToString();
            // After the box got its size; before that there is nothing to scroll.
            Dispatcher.BeginInvoke(new Action(DetailsText.ScrollToEnd), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        // ---------------------------------------------------------------- actions

        private void Install(List<string> ids, bool autoRepair) => AskRestart(() => Work(() => engine.Install(ids, autoRepair), () =>
        {
            var text = Get("DoneInstallText") + "\n\n" + string.Join("\n", Catalog.All.Where(e => ids.Contains(e.Id)).Select(e => "•  " + Get("Hint." + e.Id)));
            if (status.Kind == SpotifyKind.Store) text += "\n\n" + Get("DoneInstallStore");
            ShowEnd(Get("DoneInstall"), text, close: false);
        }));

        /// <summary>The Microsoft Store version: offer the other one. "keep" installs on the one that is there.</summary>
        private void AskSwitch(List<string> ids, Action keep = null)
        {
            Ask(Get("StoreTitle"), Get("StoreText") + (keep == null ? "" : "\n\n" + Get("StoreKeepText")), Get(keep == null ? "StoreSwitchLong" : "StoreSwitch"),
                () => Work(engine.SwitchToSite, () => AskLogin(ids)));
            OtherButton.Content = Get("StoreKeep");
            onOther = keep;
            Show(OtherButton, keep != null);
        }

        /// <summary>After the switch: Spotify makes its settings file when it is opened, and Spicetify needs it.</summary>
        private void AskLogin(List<string> ids)
        {
            SpotifyText.Text = ""; // it still names the Store version
            ShowEnd(Get("SwitchedTitle"), Get("SwitchedText"), offerDetails: false);
            Buttons(Get("Continue"), async () =>
            {
                await ShowHome();
                if (status.Kind == SpotifyKind.Site && status.LoggedIn) Install(ids, true);
                else AskLogin(ids);
            }, null, null);
        }

        /// <summary>Music may be playing: ask before closing an open Spotify.</summary>
        private void AskRestart(Action action)
        {
            if (host.SpotifyRunning) Ask(Get("RestartTitle"), Get("RestartText"), Get("RestartYes"), action);
            else action();
        }

        private void Repair()
        {
            RepairResult result = null;
            Work(() => result = engine.Repair(true), () =>
            {
                if (!result.Ok) ShowEnd(Get("Failed"), Get("Problem.Patch"), close: false);
                else if (result.Acted) ShowEnd(Get("DoneRepair"), Get("OpenSpotify"), close: false);
                else ShowEnd(Get("DoneRepairNothing"), Get("DoneRepairNothingText"), close: false);
            });
        }

        private void SetAutoRepair(bool on) => Work(() => engine.SetAutoRepair(on), () => status.AutoRepair = on, quiet: true);

        private void AskRemove(Extension extension)
        {
            // Removing the only one left is the same as uninstalling everything.
            if (status.Installed.All(id => id == extension.Id)) { AskUninstallAll(); return; }
            Ask(Get("ConfirmOneTitle", extension.Name), Get("ConfirmOneText"), Get("Remove"), () =>
                Work(() => engine.Uninstall(new[] { extension.Id }), () => ShowEnd(Get("DoneRemove", extension.Name), Get("OpenSpotify"), close: false)));
        }

        private void AskUninstallAll() => Ask(Get("ConfirmAllTitle"), Get("ConfirmAllText"), Get("UninstallAll"), () =>
            Work(() => engine.Uninstall(Catalog.All.Select(e => e.Id).ToList()), () => ShowEnd(Get("DoneRemoveAll"), Get("DoneRemoveAllText"))));

        /// <param name="quiet">So short that the page stays, only without answering clicks.</param>
        private async void Work(Action action, Action done, bool quiet = false)
        {
            if (working) return;
            working = true;
            details.Clear();
            if (quiet) HomePage.IsHitTestVisible = UninstallAll.IsHitTestVisible = false;
            else ShowMessage(Get("Step.Checking"), Get("Wait"), true);
            Exception error = null;
            try { await Task.Run(action); }
            catch (Exception e) { error = e; }
            working = false;
            HomePage.IsHitTestVisible = UninstallAll.IsHitTestVisible = true;
            if (error == null) { done(); return; }
            details.AppendLine(error is EngineException ? error.Message : error.ToString());
            ShowEnd(Get("Failed"), Get("Problem." + (error is EngineException known ? known.Problem.ToString() : "Other")), close: false);
        }

        private static void Show(UIElement element, bool visible) => element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        private Brush Brush(string name) => (Brush)FindResource(name);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    }
}
