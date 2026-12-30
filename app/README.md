# The Windows app

How to build and test it is in the [main README](../README.md#for-contributors). What it changes on the computer is in [SECURITY.md](../SECURITY.md#what-the-app-changes).

## Lessons from real use

- **Never let Spicetify restart Spotify.** It starts the new Spotify while the old one is still closing, and Spotify answers "The Spotify application is not responding". The app closes Spotify, waits until every process is gone, and runs Spicetify with `--no-restart` (`Engine.WithSpotifyClosed`). The repair at logon needs it most, because Spotify may be starting at the same time.
- **Do not open Spotify for the person.** It may ask for a login, and an app that opens it looks responsible for that. The window says to open it. Only the repair at logon brings back a Spotify that it closed, because nobody was watching.
- **Being logged out does not matter to the install.** Spicetify only needs Spotify to have been opened once (its `prefs` file). `tests/app -- real` runs on a logged-out copy.
- **The Microsoft Store version is the first button on Spotify's download page**, so many people have it, and its normal icon can never open Spotify with extensions: Windows protects its folder, and Spicetify starts a changed copy with `--app-directory`. The app offers to switch (`Engine.SwitchToSite`): the installer is downloaded and checked first, then the old one is removed, then the new one installed. The other order is safer but impossible: Spotify's installer ends with code 29, "A Windows Store install of Spotify is already on the system". A simulation did not know that; the first real try did. Its reasons are in the file given with `/log-file`.
- **The window never shrinks.** Going from a tall page to a short one and back made it blink, black where it grew. It keeps its height, Cancel goes straight back without loading again, and the background of the window handle has the color of the page.
- **Windows remembers the icon of an .exe by its path.** After changing `app.ico`, File Explorer may go on showing the old one for the same path. Check the .exe itself before looking for a bug.
- **Ask before closing Spotify.** Music may be playing. Every button that closes it asks first when it is open.
- **Say what to do, not what a button looks like.** "Lyrics Color: the droplet" meant nothing to a person who had just installed it. "Click the droplet icon to choose the colors" does.
