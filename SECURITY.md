# Security and transparency

This repository holds no extension code of its own: it installs the three extensions from their repositories. What runs on your computer is:

| File | What it is |
|---|---|
| `SpotifyLyricsExtensions.exe` | The Windows app, built from `app/`. Does what the scripts below do, without PowerShell. Not signed yet |
| `install-spotify-lyrics-suite.cmd` | About ten lines. Runs `scripts/install.ps1` from the folder it is in or, alone, from this repository on `raw.githubusercontent.com` |
| `scripts/install.ps1`, `scripts/install.sh` | The installer, the same file as in [Lyrics Color](https://github.com/LCP4CH3C0/spotify-lyrics-color) except for the product block at the top |
| `scripts/uninstall.ps1`, `scripts/uninstall.sh` | The uninstaller, same |
| `scripts/repair.ps1` | Run at logon by the scheduled task, Windows with the spotify.com version only |

## What the installer changes

The full list, step by step, is in the [SECURITY.md of Lyrics Color](https://github.com/LCP4CH3C0/spotify-lyrics-color/blob/main/SECURITY.md#what-the-installer-does): the same installer, with three extensions instead of one. In short:

- the three extension files in the Spicetify `Extensions` folder, downloaded from their repositories on `raw.githubusercontent.com`, and their names in `config-xpui.ini`;
- Spotify's interface files, patched by Spicetify, with a backup;
- next to the Spicetify config: one copy of the uninstaller (`spotify-lyrics-uninstall.ps1` or `.sh`), one small uninstall script per extension (`lyrics-color-uninstall.cmd`, `lyrics-study-uninstall.cmd`, `audio-visualizer-uninstall.cmd`, or `.sh`), one that removes them all (`spotify-lyrics-uninstall-all.cmd` or `.sh`), and a one-line marker when the installer was the one that installed Spicetify;
- Windows: one "Uninstall <name>" entry per extension in the Start menu, and "Uninstall all Spotify lyrics extensions";
- Windows, spotify.com version: one scheduled task, "Spotify lyrics extensions - repair after Spotify update", running `spotify-lyrics-repair.ps1` at logon, as you, without administrator rights;
- Windows, Microsoft Store version: the shortcut "Spotify (Spicetify)" on the desktop and in the Start menu.

The scripts never ask for administrator rights, never use `sudo`, and do not touch the registry, startup programs or system settings.

## What the app changes

The same extension files, Spicetify config, Spotify files, scheduled task and Microsoft Store shortcut as above. Instead of the uninstall scripts and their Start menu entries, which it removes when it finds them:

- a copy of itself in `%LOCALAPPDATA%\Programs\Spotify Lyrics Extensions`. The scheduled task runs it with `--repair`, at logon, as you;
- the Start menu entry "Spotify Lyrics Extensions" and, with Lyrics Color, "Uninstall Lyrics Color", which opens the app;
- its entry in Settings > Apps: the registry key `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\SpotifyLyricsExtensions`;
- when Spicetify is missing, Spicetify from its official GitHub release, checked against the SHA-256 GitHub publishes for it, and its folder in your PATH.

Only when you have the Microsoft Store version of Spotify and choose **Switch**: it downloads Spotify's own installer from `download.scdn.co`, checks that Spotify AB signed it, removes the Microsoft Store one (`Remove-AppxPackage`), and installs the new one for your user. You have to log in again and download offline songs again. Uninstalling the app does not bring the Microsoft Store version back.

Apart from that, it connects only to GitHub, to download the extensions and Spicetify, and only when you install or update. It never asks for administrator rights. "Uninstall everything" removes all of the above. A program cannot delete itself while it runs, so when you uninstall from the app, its file is moved to your temporary folder as `spotify-lyrics-removed-*.exe`, where you or Windows can delete it.

## What each extension sends over the network

| Extension | Network |
|---|---|
| Lyrics Color | Nothing. It makes no network request. |
| Lyrics Study | While it is on: the lyrics lines on screen and each word you rest the pointer on go to Google Translate, through an unofficial endpoint that needs no key (`translate.googleapis.com/translate_a/single?client=gtx`). No account data, track identifiers or listening history. While "Click a word to jump to it" is on, it also asks Spotify itself for the analysis of the track that is playing. [Details](https://github.com/LCP4CH3C0/spotify-lyrics-study/blob/main/docs/LYRICS-STUDY.md#it-uses-the-network) |
| Audio Visualizer | Once per track, it asks Spotify itself, through Spicetify, for the analysis of the track that is playing. Nothing else. [Details](https://github.com/LCP4CH3C0/spotify-lyrics-audiovisualizer/blob/main/docs/AUDIO-VISUALIZER.md#what-it-reads-sends-and-stores) |

If you do not want anything sent to Google, leave Lyrics Study out (`SPOTIFY_LYRICS_EXTENSIONS = 'lyricsColor,audioVisualizer'`) or turn it off in its panel.

## Reporting a problem

Open an issue in the repository of the extension concerned. If it is something that should not be public yet, say so in the issue without the details and a private channel will be arranged.
