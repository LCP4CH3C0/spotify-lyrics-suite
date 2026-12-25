# Spotify lyrics extensions

Three small open-source extensions for the lyrics screen of the Spotify desktop app, installed together with one installer. Each one also has its own repository and can be installed alone.

[Leia em português](#em-português)

| Extension | What it does | Status |
|---|---|---|
| [Lyrics Color](https://github.com/LCP4CH3C0/spotify-lyrics-color) | Your own colors for the lyrics screen, instead of the color Spotify takes from the album cover | Released |
| [Lyrics Study](https://github.com/LCP4CH3C0/spotify-lyrics-study) | A translation under each lyrics line, the translation of the word under the pointer, and a click on a word to jump to it. For learning a language with music | Beta |
| [Audio Visualizer](https://github.com/LCP4CH3C0/spotify-lyrics-audiovisualizer) | Columns that move with the song, in the colors of the lyrics | Beta |

All three are [Spicetify](https://spicetify.app) extensions. They live side by side: none of them changes what another one does.

## Install on Windows

1. Install Spotify from [spotify.com/download](https://www.spotify.com/download) (recommended) or from the [Microsoft Store](https://apps.microsoft.com/detail/9ncbcszsjrsb). Open it and log in at least once.
2. [Download `install-spotify-lyrics-suite.cmd`](https://github.com/LCP4CH3C0/spotify-lyrics-suite/releases/latest/download/install-spotify-lyrics-suite.cmd). If the browser asks, choose to keep the file.
3. Unblock it: right-click the file > **Properties** > tick **Unblock** at the bottom of the General tab > **OK**.
4. Double-click `install-spotify-lyrics-suite.cmd`.

Spotify restarts with three new buttons in the bottom bar: a droplet (Lyrics Color), two letters (Lyrics Study) and three bars (Audio Visualizer).

**Why step 3?** Windows marks every file downloaded from the internet and does not run a marked script; with Smart App Control on, a double-click only says the file was blocked. "Unblock" removes the mark from this one file and changes nothing else. The file is about ten lines long, so you can read it in Notepad first: it fetches the rest of the installer from this repository.

**One command**, instead of steps 2 to 4, in a normal PowerShell window (not "Run as administrator"):

```powershell
iwr -useb https://raw.githubusercontent.com/LCP4CH3C0/spotify-lyrics-suite/main/scripts/install.ps1 | iex
```

**Only some of them:** set `SPOTIFY_LYRICS_EXTENSIONS` first, for example `$env:SPOTIFY_LYRICS_EXTENSIONS = 'lyricsColor,lyricsStudy'`, then run the command above. The names are `lyricsColor`, `lyricsStudy` and `audioVisualizer`. Or install from the repository of the one you want.

## What the installer does

The same installer ships in all four repositories; only the extensions it installs by default differ. It:

1. installs Spicetify if you do not have it (the official installer, without the optional Marketplace);
2. downloads each extension from its own repository and enables it;
3. patches Spotify, which restarts once;
4. on the spotify.com version, registers one scheduled task, "Spotify lyrics extensions - repair after Spotify update", which puts the extensions back after a Spotify update, at the next logon, and logs whether they are back in `spotify-lyrics-repair.log`, next to the Spicetify config;
5. on the Microsoft Store version, creates the shortcut "Spotify (Spicetify)": open Spotify through it.

It never asks for administrator rights. [SECURITY.md](SECURITY.md) lists every file and setting it changes, and what each extension sends over the network.

## Uninstall

Each extension has its own entry in the Start menu: **"Uninstall Lyrics Color"**, **"Uninstall Lyrics Study"**, **"Uninstall Audio Visualizer"**. Removing one leaves the others working. With the last one, the repair task goes too, and so does Spicetify if this installer was the one that installed it (unless a theme or another extension still uses it).

To remove all three at once, choose **"Uninstall all Spotify lyrics extensions"** in the Start menu. On macOS and Linux, run `spotify-lyrics-uninstall-all.sh` from the Spicetify config folder.

## macOS and Linux

`bash scripts/install.sh` from a clone of this repository, without `sudo`. Like Lyrics Color, this path passes simulated tests but has not been checked on a real Mac or Linux machine.

## For contributors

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

## Em português

Três extensões de código aberto para a tela de letras do Spotify no computador, instaladas juntas por um único instalador:

- **[Lyrics Color](https://github.com/LCP4CH3C0/spotify-lyrics-color):** você escolhe as cores da tela de letras, no lugar da cor que o Spotify tira da capa do álbum.
- **[Lyrics Study](https://github.com/LCP4CH3C0/spotify-lyrics-study) (beta):** a tradução embaixo de cada linha da letra, a tradução da palavra sob o mouse e um clique na palavra para pular até ela. Para estudar um idioma com música.
- **[Audio Visualizer](https://github.com/LCP4CH3C0/spotify-lyrics-audiovisualizer) (beta):** colunas que se mexem com a música, nas cores da letra.

**Instalar no Windows:** instale o Spotify e entre na conta uma vez. Baixe o [`install-spotify-lyrics-suite.cmd`](https://github.com/LCP4CH3C0/spotify-lyrics-suite/releases/latest/download/install-spotify-lyrics-suite.cmd), clique com o botão direito > **Propriedades** > marque **Desbloquear** > **OK**, e dê dois cliques nele. O Spotify reinicia com três botões novos na barra de baixo.

**Desinstalar:** cada extensão tem sua entrada no menu Iniciar ("Uninstall Lyrics Color", "Uninstall Lyrics Study", "Uninstall Audio Visualizer"). Tirar uma não mexe nas outras. Para tirar todas de uma vez, use "Uninstall all Spotify lyrics extensions".

O instalador nunca pede permissão de administrador. Depois de uma atualização do Spotify, uma tarefa agendada põe as extensões de volta no próximo login. O [SECURITY.md](SECURITY.md) lista tudo o que ele muda.
