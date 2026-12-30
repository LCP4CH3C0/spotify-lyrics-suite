using System.Collections.Generic;

namespace SpotifyLyrics
{
    /// <summary>The texts of the window.</summary>
    public static class Strings
    {
        public static string Get(string key) => All[key];
        public static string Get(string key, params object[] values) => string.Format(Get(key), values);

        public static readonly Dictionary<string, string> All = new Dictionary<string, string>
        {
            ["Subtitle"] = "Learn languages with the lyrics on Spotify",
            ["Loading"] = "Looking at your Spotify...",
            ["Spotify"] = "Spotify {0}",
            ["SpotifyStore"] = "Spotify {0} (Microsoft Store)",

            ["lyricsColor"] = "Your own colors for the lyrics screen.",
            ["lyricsStudy"] = "For learning a language: translation under each line and of the word under the mouse. The lyrics on screen are sent to Google Translate.",
            ["audioVisualizer"] = "Columns that move with the song.",

            ["ChooseTitle"] = "Choose what to install",
            ["InstalledTitle"] = "Extensions",
            ["Installed"] = "Installed",
            ["Recommended"] = "Recommended",
            ["Optional"] = "Optional",
            ["Install"] = "Install",
            ["Remove"] = "Remove",
            ["InstallOne"] = "Install {0}",
            ["RemoveOne"] = "Remove {0}",
            ["Update"] = "Get the latest version",
            ["InstallNote"] = "If Spotify is open, it closes during the install. If you do not have Spicetify, the free program that makes extensions possible, it is installed too.",

            ["RepairTitle"] = "When Spotify updates",
            ["AutoRepair"] = "Put the extensions back automatically",
            ["AutoRepairNote"] = "Each Spotify update removes them. This checks when you log in to Windows and puts them back.",
            ["LastOk"] = "Last record: {0}, all fine",
            ["LastBad"] = "Last record: {0}, it did not work",
            ["RepairNow"] = "Repair now",
            ["StoreNote"] = "With the Microsoft Store version, open Spotify through the \"Spotify (Spicetify)\" shortcut. If an update removes the extensions, use \"Get the latest version\" above.",
            ["StoreTitle"] = "Your Spotify is from the Microsoft Store",
            ["StoreText"] = "Extensions work better with the version from spotify.com: you keep using the normal icon, and they come back by themselves after Spotify updates.\n\nSwitching removes the Microsoft Store version and installs the other one, from Spotify itself. You log in again and download your offline songs again. Your playlists and likes stay in your account. If Spotify is open, it closes.",
            ["StoreKeepText"] = "If you keep yours, open Spotify through the \"Spotify (Spicetify)\" shortcut. The normal icon opens it without the extensions.",
            ["StoreKeep"] = "Keep mine",
            ["StoreSwitch"] = "Switch (recommended)",
            ["StoreSwitchLong"] = "Switch to the spotify.com version",
            ["SwitchedTitle"] = "One more step",
            ["SwitchedText"] = "The new Spotify is installed. Open it from the Start menu and log in. Then come back here and click Continue to add the extensions.",
            ["Continue"] = "Continue",
            ["Lost"] = "Spotify was updated and lost the extensions.",

            ["UninstallAll"] = "Uninstall everything",
            ["ProjectPage"] = "Open source  ·  Project page",
            ["NotSpotify"] = "An independent project, not made by Spotify.",
            ["Cancel"] = "Cancel",
            ["OK"] = "OK",
            ["Close"] = "Close",
            ["RestartTitle"] = "Spotify is open",
            ["RestartText"] = "It has to close for this, and the music stops. Open it again when this is done.",
            ["RestartYes"] = "Close Spotify and continue",
            ["ConfirmOneTitle"] = "Remove {0}?",
            ["ConfirmOneText"] = "The other extensions stay. If Spotify is open, it closes.",
            ["ConfirmAllTitle"] = "Uninstall everything?",
            ["ConfirmAllText"] = "This removes the extensions, the automatic repair and this app. Spicetify goes too if it came with the extensions and nothing else uses it. If Spotify is open, it closes. Your Spotify account, playlists and downloads are not touched.",

            ["Step.Checking"] = "Checking Spotify...",
            ["Step.Downloading"] = "Downloading the extensions...",
            ["Step.InstallingSpicetify"] = "Installing Spicetify...",
            ["Step.Preparing"] = "Preparing...",
            ["Step.ClosingSpotify"] = "Closing Spotify...",
            ["Step.Patching"] = "Adding the extensions to Spotify...",
            ["Step.Removing"] = "Removing...",
            ["Step.Restoring"] = "Putting back Spotify's original files...",
            ["Step.Repairing"] = "Repairing...",
            ["Step.DownloadingSpotify"] = "Downloading Spotify from spotify.com...",
            ["Step.InstallingSpotify"] = "Installing Spotify...",
            ["Step.RemovingStore"] = "Removing the Microsoft Store version...",
            ["Wait"] = "This can take a minute.",
            ["Details"] = "Details",

            ["DoneInstall"] = "All set",
            ["DoneInstallText"] = "Now open Spotify and the lyrics of a song. In the bottom bar:",
            ["DoneInstallStore"] = "From now on, open Spotify through the \"Spotify (Spicetify)\" shortcut.",
            ["Hint.lyricsColor"] = "Lyrics Color: click the droplet icon to choose the colors",
            ["Hint.lyricsStudy"] = "Lyrics Study: click the icon with two letters to choose your language",
            ["Hint.audioVisualizer"] = "Audio Visualizer: click the icon with three bars to show the columns",
            ["OpenSpotify"] = "You can open Spotify now.",
            ["DoneRemove"] = "{0} removed",
            ["DoneRemoveAll"] = "Everything was removed",
            ["DoneRemoveAllText"] = "You can close this window. To install again some day, download the app from the project page.",
            ["DoneRepair"] = "The extensions are back",
            ["DoneRepairNothing"] = "Nothing to repair",
            ["DoneRepairNothingText"] = "The extensions are in Spotify, as they should be.",

            ["Failed"] = "It did not work",
            ["Problem.Elevated"] = "This app is running as administrator, and Spicetify does not work that way. Close it and open it with a normal double-click.",
            ["Problem.NoSpotify"] = "Spotify was not found. Install it from spotify.com/download, log in once, and open this app again.",
            ["Problem.NotLoggedIn"] = "Open Spotify and log in. Then come back here and click Continue.",
            ["Problem.Download"] = "The extensions could not be downloaded. Check your internet connection and try again. Nothing was changed.",
            ["Problem.SpicetifyInstall"] = "Spicetify could not be installed. Check your internet connection and try again.",
            ["Problem.Patch"] = "Spicetify could not change Spotify. This can happen right after a big Spotify update, before Spicetify supports it. If it goes on, reinstall Spotify from spotify.com/download (your login is kept) and try again.",
            ["Problem.Restore"] = "Spotify's original files could not be put back, so Spicetify was not removed. Close Spotify completely and try again. If Spotify does not open, reinstall it from spotify.com/download (your login is kept).",
            ["Problem.SpotifyOpen"] = "Spotify could not be closed. Close it yourself (also in the icons next to the clock) and try again.",
            ["Problem.Busy"] = "Another repair or install is running. Wait a moment and try again.",
            ["Problem.NothingInstalled"] = "None of the extensions is installed.",
            ["Problem.SpotifyDownload"] = "Spotify could not be downloaded from spotify.com. Check your internet connection and try again. Your Spotify was not changed.",
            ["Problem.SpotifySetup"] = "The Microsoft Store version was removed, but the new one could not be installed. Install Spotify from spotify.com/download, log in, and open this app again. Your account and playlists are safe.",
            ["Problem.StoreStays"] = "The Microsoft Store version could not be removed, so your Spotify was not changed. Uninstall it in Windows Settings > Apps, install Spotify from spotify.com/download, log in, and open this app again.",
            ["Problem.Other"] = "Something unexpected happened. The details below help to report it.",
        };
    }
}
