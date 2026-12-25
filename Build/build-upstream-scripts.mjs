// Minifies scripts that npm doesn't have, from unmodified copies of their authors' source, to node_modules/.built/.
// The build stops if a copy doesn't match its Git ID, which is the same in the author's repository. To see a file's ID,
// run git hash-object <file>. Each license.txt goes at the top of its minified file.
// MSBuild runs this from Build/ClientBundles.targets.

import { createHash } from 'node:crypto';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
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
];

await mkdir('node_modules/.built', { recursive: true });

for (const { folder, source, gitId, output } of scripts) {
  const path = 'Build/' + folder + '/' + source;
  const script = await readFile(path);

  // Git's ID for a file is the SHA-1 of this header and the file's bytes.
  const id = createHash('sha1').update('blob ' + script.length + '\0').update(script).digest('hex');
  if (id !== gitId) throw new Error(path + " doesn't match the author's file. Expected Git ID " + gitId + ', found ' + id + '.');

  const license = (await readFile('Build/' + folder + '/license.txt', 'utf8')).trim();

  const { code } = await minify(script.toString('utf8'), { format: { comments: false, preamble: '/*!\n' + license + '\n*/' } });
  await writeFile('node_modules/.built/' + output, code);
  console.log('Built ' + output);
}
