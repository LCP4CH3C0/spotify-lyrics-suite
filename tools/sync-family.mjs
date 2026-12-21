// Copies the shared files of the family from one repository to the others.
//
//   node tools/sync-family.mjs <from> <to> [<to>...]      copy, then write new fingerprints
//   node tools/sync-family.mjs --check <repo> [<repo>...]  only say whether they are equal
//
// Each argument is the folder of a clone: spotify-lyrics-color, spotify-lyrics-study,
// spotify-lyrics-audiovisualizer or spotify-lyrics-suite. Make a change to a shared file
// in one of them, then copy it to the others with this.
//
// The installer and uninstaller start with a "product" block (between
// "# --- product ---" and "# --- end of product ---") that names the repository and the
// extensions it installs by default. That block is the only part that differs, and it
// is kept as each repository has it. A repository that does not have a shared file yet
// must get one first that holds at least its product block.
//
// The list of shared files and the fingerprint check are in tests/shared-scripts.test.mjs.

import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';

const BLOCK = /# --- product ---\n[\s\S]*?# --- end of product ---\n/;
const args = process.argv.slice(2);
const check = args[0] === '--check';
const folders = (check ? args.slice(1) : args).map((folder) => resolve(folder));
if (folders.length < 2) {
  console.log('Usage: node tools/sync-family.mjs <from> <to> [<to>...]   or   --check <repo> <repo> [...]');
  process.exit(2);
}

const read = (file) => readFileSync(file, 'utf8').replace(/\r\n/g, '\n');
const listFile = join(folders[0], 'tests', 'shared-scripts.test.mjs');
const shared = /export const SHARED = (\[[^\]]*\])/.exec(read(listFile));
if (!shared) throw new Error(`No SHARED list in ${listFile}`);
const files = JSON.parse(shared[1].replace(/'/g, '"'));
const withoutBlock = (text) => text.replace(BLOCK, '# --- product ---\n# --- end of product ---\n');

let differences = 0;
const [source, ...targets] = folders;
for (const target of targets) {
  for (const file of files) {
    const from = read(join(source, file));
    const path = join(target, file);
    const old = existsSync(path) ? read(path) : null;
    let next = from;
    if (BLOCK.test(from)) {
      const block = old && BLOCK.exec(old);
      if (!block) throw new Error(`${path} has no product block: write one first.`);
      next = from.replace(BLOCK, block[0]);
    }
    if (old !== null && withoutBlock(old) === withoutBlock(next)) continue;
    differences += 1;
    if (check) {
      console.log(`DIFFERENT  ${file} in ${target}`);
    } else {
      mkdirSync(dirname(path), { recursive: true });
      writeFileSync(path, next);
      console.log(`copied     ${file} -> ${target}`);
    }
  }
}
if (check) {
  console.log(differences ? `${differences} shared files differ.` : 'The shared files are equal.');
  process.exit(differences ? 1 : 0);
}
for (const folder of folders) {
  execFileSync(process.execPath, ['tests/shared-scripts.test.mjs', '--write'], { cwd: folder, stdio: 'inherit' });
}
console.log(differences ? `${differences} files copied.` : 'Nothing to copy: the shared files were already equal.');
