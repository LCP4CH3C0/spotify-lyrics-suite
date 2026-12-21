// Live test of the three extensions together, inside the real Spotify (Windows).
// Started by run-live.ps1, which opens Spotify with the DevTools port first.
//
// Each extension keeps its live checks in its own repository, as a "section" file. This
// runs the three in one Spotify session, which also shows that they do not get in each
// other's way. It looks for the clones next to this one; another folder can be given
// per extension:
//   SPOTIFY_LYRICS_COLOR_CLONE, SPOTIFY_LYRICS_STUDY_CLONE, SPOTIFY_LYRICS_VISUALIZER_CLONE

import { existsSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { runLive } from './harness.mjs';

const projects = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
const sections = [
  { variable: 'SPOTIFY_LYRICS_COLOR_CLONE', clone: 'spotify-lyrics-color', file: 'lyrics-color.section.mjs' },
  { variable: 'SPOTIFY_LYRICS_STUDY_CLONE', clone: 'spotify-lyrics-study', file: 'lyrics-study.section.mjs' },
  { variable: 'SPOTIFY_LYRICS_VISUALIZER_CLONE', clone: 'spotify-lyrics-audiovisualizer', file: 'audio-visualizer.section.mjs' },
];

const loaded = [];
for (const { variable, clone, file } of sections) {
  const path = join(process.env[variable] || join(projects, clone), 'tests', 'live', file);
  if (!existsSync(path)) {
    console.log(`Not found: ${path}. Clone ${clone} next to this repository, or set ${variable}.`);
    process.exit(1);
  }
  loaded.push((await import(pathToFileURL(path).href)).default);
}
await runLive(loaded);
