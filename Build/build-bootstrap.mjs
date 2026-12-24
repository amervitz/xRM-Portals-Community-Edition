// Builds node_modules/.patched/bootstrap.min.js from npm's Bootstrap 3 and the security patches in
// Build/bootstrap-patches/, which are unmodified copies from Debian's twitter-bootstrap3 source package.
// MSBuild runs this from Build/ClientBundles.targets. See docs/design/bootstrap-security.md.

import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { applyPatch, parsePatch } from 'diff';
import { minify } from 'terser';

// Listed by name, in Debian's order, so a missing patch stops the build.
const patches = [
  '0002-CVE-2024-6484.patch',
  '0003-CVE-2024-6485.patch',
  'CVE-2025-1647.patch',
];

// The patches change Bootstrap's separate source files. dist/js/bootstrap.js contains those files unchanged, so each
// change is found there by its surrounding lines.
let source = await readFile('node_modules/bootstrap/dist/js/bootstrap.js', 'utf8');

for (const name of patches) {
  const files = parsePatch(await readFile('Build/bootstrap-patches/' + name, 'utf8'));
  if (files.length !== 1 || !files[0].hunks.length) throw new Error(name + ' should change exactly one file.');

  // Every surrounding line must match. applyPatch returns false when one doesn't.
  const patched = applyPatch(source, files[0], { fuzzFactor: 0 });
  if (patched === false) throw new Error(name + ' does not apply to the installed Bootstrap version.');

  source = patched;
}

// Like Bootstrap's own build, this compresses the code as well as shortening names. It keeps the copyright banner.
const { code } = await minify({ 'bootstrap.js': source });

await mkdir('node_modules/.patched', { recursive: true });
await writeFile('node_modules/.patched/bootstrap.min.js', code);
console.log('Built Bootstrap with ' + patches.length + ' security patches');
