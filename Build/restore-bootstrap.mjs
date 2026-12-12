import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdir, readFile, writeFile } from 'node:fs/promises';

const { bootstrapJavaScript: debian, dependencies } = JSON.parse(await readFile('package.json', 'utf8'));
if (!debian.source.startsWith('Debian libjs-bootstrap ' + dependencies.bootstrap + '+')) {
  throw new Error('Review the Debian JavaScript version when upgrading Bootstrap CSS and fonts.');
}

async function download(url) {
  const response = await fetch(url, { signal: AbortSignal.timeout(30000) });
  if (!response.ok) throw new Error(url + ' returned HTTP ' + response.status);
  return Buffer.from(await response.arrayBuffer());
}

const archive = await download(debian.url).catch(error => {
  console.warn(error.message + '. Trying Debian Snapshot.');
  return download(debian.fallback);
});
if (createHash('sha256').update(archive).digest('hex') !== debian.sha256) {
  throw new Error('SHA-256 mismatch for ' + debian.source);
}

// Read the .deb and its nested data archive without installing the package.
const data = execFileSync('tar', ['-xOf', '-', 'data.tar.xz'], { input: archive });
const bundle = execFileSync('tar', ['-xOf', '-', './usr/share/javascript/bootstrap/js/bootstrap.min.js'], { input: data });
await mkdir('node_modules/.debian', { recursive: true });
await writeFile('node_modules/.debian/bootstrap.min.js', bundle);
