# Spotify lyrics extensions

Three small open-source extensions for the lyrics screen of the Spotify desktop app, installed together with one installer. Each one also has its own repository and can be installed alone.

| Extension | What it does | Status |
|---|---|---|
| [Lyrics Study](https://github.com/LCP4CH3C0/spotify-lyrics-study) (recommended) | A translation under each lyrics line, the translation of the word under the pointer, and a click on a word to jump to it. For learning a language with music | Released (beta) |
| [Lyrics Color](https://github.com/LCP4CH3C0/spotify-lyrics-color) (recommended) | Your own colors for the lyrics screen, instead of the color Spotify takes from the album cover | Released |
| [Audio Visualizer](https://github.com/LCP4CH3C0/spotify-lyrics-audiovisualizer) (optional) | Columns that move with the song, in the colors of the lyrics | Released (beta) |

All three are [Spicetify](https://spicetify.app) extensions. They live side by side: none of them changes what another one does.

## Install on Windows

1. Install Spotify from [spotify.com/download](https://www.spotify.com/download) (recommended) or from the [Microsoft Store](https://apps.microsoft.com/detail/9ncbcszsjrsb). Open it and log in at least once. With the Microsoft Store version, the app offers to switch to the one from spotify.com: only there does the normal Spotify icon open it with the extensions.
2. [Download `SpotifyLyricsExtensions.exe`](https://github.com/LCP4CH3C0/spotify-lyrics-suite/releases/latest/download/SpotifyLyricsExtensions.exe) and open it.
3. Choose the extensions and click **Install**.

Then open Spotify. The new buttons are in the bottom bar: a droplet (Lyrics Color), two letters (Lyrics Study) and three bars (Audio Visualizer).

The app is not signed yet, so Windows may show "Windows protected your PC". Its code is in [`app/`](app) and is built from this repository. To open it anyway, choose **More info** > **Run anyway**. If you would rather not, use one of the scripts below.

The app stays in the Start menu as **Spotify Lyrics Extensions**. Open it again to add or remove an extension, get the latest version, turn the repair after Spotify updates on or off, repair now, or uninstall everything.

### Without the app

**The script:** [download `install-spotify-lyrics-suite.cmd`](https://github.com/LCP4CH3C0/spotify-lyrics-suite/releases/latest/download/install-spotify-lyrics-suite.cmd), right-click it > **Properties** > tick **Unblock** > **OK**, and double-click it.

**One command**, in a normal PowerShell window (not "Run as administrator"):

```powershell
iwr -useb https://raw.githubusercontent.com/LCP4CH3C0/spotify-lyrics-suite/main/scripts/install.ps1 | iex
```

**Only some of them:** set `SPOTIFY_LYRICS_EXTENSIONS` first, for example `$env:SPOTIFY_LYRICS_EXTENSIONS = 'lyricsColor,lyricsStudy'`, then run the command above. The names are `lyricsColor`, `lyricsStudy` and `audioVisualizer`. Or install from the repository of the one you want.

## What the installer does

The app and the scripts do the same things. The app uses no PowerShell, except to remove the Microsoft Store version when you ask it to switch, and takes over an install made by the scripts.

The same installer script ships in all four repositories; only the extensions it installs by default differ. It:

1. installs Spicetify if you do not have it (the official installer, without the optional Marketplace);
2. downloads each extension from its own repository and enables it;
3. closes Spotify if it is open and patches it. The scripts open it again; with the app, you do;
4. on the spotify.com version, registers one scheduled task, "Spotify lyrics extensions - repair after Spotify update", which puts the extensions back after a Spotify update, at the next logon, and logs whether they are back in `spotify-lyrics-repair.log`, next to the Spicetify config;
5. on the Microsoft Store version, creates the shortcut "Spotify (Spicetify)": open Spotify through it.

It never asks for administrator rights. [SECURITY.md](SECURITY.md) lists every file and setting it changes, and what each extension sends over the network.

## Uninstall

**Installed with the app:** open **Spotify Lyrics Extensions** from the Start menu and choose **Remove** next to an extension or **Uninstall everything**. Windows **Settings** > **Apps** has it too.

**Installed with the scripts:** Each extension has its own entry in the Start menu: **"Uninstall Lyrics Color"**, **"Uninstall Lyrics Study"**, **"Uninstall Audio Visualizer"**. Removing one leaves the others working. With the last one, the repair task goes too, and so does Spicetify if this installer was the one that installed it (unless a theme or another extension still uses it).

To remove all three at once, choose **"Uninstall all Spotify lyrics extensions"** in the Start menu. On macOS and Linux, run `spotify-lyrics-uninstall-all.sh` from the Spicetify config folder.

## macOS and Linux

`bash scripts/install.sh` from a clone of this repository, without `sudo`. Like Lyrics Color, this path passes simulated tests but has not been checked on a real Mac or Linux machine.

## For contributors

The Windows app is in `app/` (C#, WPF, .NET Framework 4.8, which Windows already has). It needs the .NET SDK to build:

```bash
dotnet build app -c Release                    # app/bin/Release/SpotifyLyricsExtensions.exe
dotnet run --project tests/app                 # the engine, on a made-up computer
dotnet run --project tests/app -- real         # the real Spicetify, on a copy of your Spotify
dotnet run --project tests/app/Window -- pictures   # clicks through the window
```

The installer, uninstaller, repair script and live test harness are shared, word for word, by the four repositories. Each one starts with a short "product" block that names the extensions installed by default; that block is the only part that differs. `scripts/shared.sha256` holds their fingerprints, and CI fails when a shared file was changed in one repository alone. To change one, edit it in any clone and copy it to the others:

```bash
node tools/sync-family.mjs ../spotify-lyrics-color ../spotify-lyrics-study ../spotify-lyrics-audiovisualizer .
node tools/sync-family.mjs --check ../spotify-lyrics-color ../spotify-lyrics-study ../spotify-lyrics-audiovisualizer .
```

The first folder is the one copied from. `tests/live/live.test.mjs` drives the real Spotify with the live tests of the three extensions together; see the [testing notes of Lyrics Color](https://github.com/LCP4CH3C0/spotify-lyrics-color/blob/main/docs/TESTING.md#level-3-live-automated-tests-windows).

## Disclaimer

This project is not affiliated with or endorsed by Spotify. It relies on [Spicetify](https://github.com/spicetify/cli), which modifies the local Spotify client files. Use it at your own risk. `spicetify restore` or reinstalling Spotify brings back the original files.

## License

MIT. See [LICENSE](LICENSE).
