// Minifies scripts that npm doesn't have, from copies of their authors' source, to node_modules/.built/.
// The build stops if a copy doesn't match its Git ID, which is the same in the author's repository. To see a file's ID,
// run git hash-object <file>. A script's patch, if it has one, holds the portal's own changes and is applied after that
// check. With patchApplied, the stored copy already has the changes, so that code scanning sees them, and the check
// undoes them first. Each license.txt goes at the top of its minified file.
// MSBuild runs this from Build/ClientBundles.targets.

import { createHash } from 'node:crypto';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { applyPatch, parsePatch, reversePatch } from 'diff';
import { minify } from 'terser';

const scripts = [
  // https://github.com/BorisMoore/jquery-tmpl/blob/66bb852217c49ae8c9a8f2522150354ae80463de/jquery.tmpl.js
  // license.txt is the notice from the portal's earlier copy.
  {
    folder: 'jquery-tmpl',
    source: 'jquery.tmpl.js',
    gitId: '1c5b2d62f68837f2f93806c3f952f7e4f4bc682b',
    output: 'jquery.tmpl.min.js',
  },
  // https://github.com/markbates/jquery-bootstrap-pagination/blob/7531fd8528ee145e3fdd6fdc6ee4b4b94c29ac64/vendor/assets/javascripts/jquery-bootstrap-pagination.js
  {
    folder: 'bootstrap-pagination',
    source: 'jquery-bootstrap-pagination.js',
    gitId: '034a90b0bb66e748f9f5a1b36733d55597a883a7',
    patch: 'portal.patch',
    output: 'jquery.bootstrap-pagination.js',
  },
  // https://github.com/googlearchive/code-prettify/blob/453bd5f51e61245339b738b1bbdd42d7848722ba/src/prettify.js
  // license.txt is the notice from the top of the script.
  {
    folder: 'code-prettify',
    source: 'prettify.js',
    gitId: '7080ec7b94b383984e82bfc893d66e09013dd94c',
    patch: 'portal.patch',
    patchApplied: true,
    output: 'prettify.js',
  },
  // https://github.com/codrops/Elastislide/blob/1607a41ce300440f28323967c7e0e60fe3acfcf1/js/jquery.elastislide.js
  // MasterPortal.csproj links the stylesheet and images directly. They come from the same commit.
  {
    folder: 'elastislide',
    source: 'jquery.elastislide.js',
    gitId: 'de8eb073460b846530e906d2ba86764fba00ce42',
    patch: 'portal.patch',
    patchApplied: true,
    output: 'jquery.elastislide.js',
  },
];

await mkdir('node_modules/.built', { recursive: true });

for (const { folder, source, gitId, patch, patchApplied, output } of scripts) {
  const path = 'Build/' + folder + '/' + source;
  const stored = await readFile(path);
  const changes = patch && parsePatch(await readFile('Build/' + folder + '/' + patch, 'utf8'))[0];

  // Every line around a change must match. applyPatch returns false when one doesn't.
  const apply = (text, change) => {
    const result = applyPatch(text, change, { fuzzFactor: 0 });
    if (result === false) throw new Error('Build/' + folder + '/' + patch + " doesn't match " + source + '.');
    return result;
  };

  // The author's file.
  const script = patchApplied ? Buffer.from(apply(stored.toString('utf8'), reversePatch(changes))) : stored;

  // Git's ID for a file is the SHA-1 of this header and the file's bytes.
  const id = createHash('sha1').update('blob ' + script.length + '\0').update(script).digest('hex');
  if (id !== gitId) throw new Error(path + " doesn't match the author's file. Expected Git ID " + gitId + ', found ' + id + '.');

  const code = patch ? apply(script.toString('utf8'), changes) : script.toString('utf8');

  const license = (await readFile('Build/' + folder + '/license.txt', 'utf8')).trim();

  const result = await minify(code, { format: { comments: false, preamble: '/*!\n' + license + '\n*/' } });
  await writeFile('node_modules/.built/' + output, result.code);
  console.log('Built ' + output);
}
