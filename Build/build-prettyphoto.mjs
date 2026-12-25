// Builds jquery.prettyPhoto.min.js and prettyPhoto.css in node_modules/.built/ from Build/prettyphoto/, which holds
// copies from prettyPhoto 3.1.6, https://github.com/scaron/prettyphoto (commit 4cc502e). Only the script is modified:
// - A gallery link in the URL hash is matched as text, so it can't change the selector and click other elements.
// - getParam escapes every special character in the parameter name.
// To see every change from the author's files: git diff 9478990 -- Build/prettyphoto
// MasterPortal.csproj links the images and README there directly, with README served as license.txt.
// The author publishes no minified files, and the npm package named prettyphoto isn't the author's.
// MSBuild runs this from Build/ClientBundles.targets.

import { mkdir, readFile, writeFile } from 'node:fs/promises';
import CleanCSS from 'clean-css';
import { minify } from 'terser';

const script = await readFile('Build/prettyphoto/jquery.prettyPhoto.js', 'utf8');
const styles = await readFile('Build/prettyphoto/prettyPhoto.css', 'utf8');

// Keep the header, which names the author and version.
const { code } = await minify(script, { format: { comments: /Class: prettyPhoto/ } });

const css = new CleanCSS().minify(styles);
if (css.errors.length) throw new Error(css.errors.join('\n'));

await mkdir('node_modules/.built', { recursive: true });
await writeFile('node_modules/.built/jquery.prettyPhoto.min.js', code);
await writeFile('node_modules/.built/prettyPhoto.css', css.styles);
console.log('Built prettyPhoto');
