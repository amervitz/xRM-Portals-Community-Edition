// Minifies scripts that npm doesn't have, from unmodified copies of their authors' source, to node_modules/.built/.
// The build stops if a copy doesn't match its Git ID, which is the same in the author's repository. To see a file's ID,
// run git hash-object <file>. A script's patch, if it has one, holds the portal's own changes and is applied after that
// check. Each license.txt goes at the top of its minified file.
// MSBuild runs this from Build/ClientBundles.targets.

import { createHash } from 'node:crypto';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { applyPatch } from 'diff';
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
];

await mkdir('node_modules/.built', { recursive: true });

for (const { folder, source, gitId, patch, output } of scripts) {
  const path = 'Build/' + folder + '/' + source;
  const script = await readFile(path);

  // Git's ID for a file is the SHA-1 of this header and the file's bytes.
  const id = createHash('sha1').update('blob ' + script.length + '\0').update(script).digest('hex');
  if (id !== gitId) throw new Error(path + " doesn't match the author's file. Expected Git ID " + gitId + ', found ' + id + '.');

  let code = script.toString('utf8');

  if (patch) {
    // Every surrounding line must match. applyPatch returns false when one doesn't.
    code = applyPatch(code, await readFile('Build/' + folder + '/' + patch, 'utf8'), { fuzzFactor: 0 });
    if (code === false) throw new Error('Build/' + folder + '/' + patch + " doesn't apply to " + source + '.');
  }

  const license = (await readFile('Build/' + folder + '/license.txt', 'utf8')).trim();

  const result = await minify(code, { format: { comments: false, preamble: '/*!\n' + license + '\n*/' } });
  await writeFile('node_modules/.built/' + output, result.code);
  console.log('Built ' + output);
}
