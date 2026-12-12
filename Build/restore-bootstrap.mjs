import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdir, mkdtemp, readFile, rename, rm, writeFile } from 'node:fs/promises';
import { join } from 'node:path';

const { bootstrapJavaScript: debian, dependencies } = JSON.parse(await readFile('package.json', 'utf8'));

// Keep Debian's JavaScript on the same Bootstrap version as npm's CSS and fonts.
if (!debian.source.startsWith('Debian libjs-bootstrap ' + dependencies.bootstrap + '+')) {
  throw new Error('Review the Debian JavaScript version when upgrading Bootstrap CSS and fonts.');
}

async function download(url) {
  console.log('Downloading ' + debian.source + ' from ' + new URL(url).hostname);

  const response = await fetch(url, { signal: AbortSignal.timeout(30000) });
  if (!response.ok) throw new Error(url + ' returned HTTP ' + response.status);

  return Buffer.from(await response.arrayBuffer());
}

// The mirror may retire older revisions. Snapshot keeps a copy of the same package.
const archive = await download(debian.url).catch(error => {
  console.warn(error.message + '. Trying Debian Snapshot.');
  return download(debian.fallback);
});

// Verify the entire .deb from either source before opening it.
if (createHash('sha256').update(archive).digest('hex') !== debian.sha256) {
  throw new Error('SHA-256 mismatch for ' + debian.source);
}

const output = 'node_modules/.debian';
await mkdir(output, { recursive: true });

const work = await mkdtemp(join(output, 'restore-'));

try {
  await writeFile(join(work, 'bootstrap.deb'), archive);
  const options = { cwd: work, timeout: 30000, stdio: ['ignore', 'inherit', 'inherit'] };

  // Open the outer .deb package. The inner data.tar.xz stays compressed.
  console.log('Verified SHA-256. Extracting data.tar.xz from bootstrap.deb');
  execFileSync('tar.exe', ['-xf', 'bootstrap.deb', 'data.tar.xz'], options);

  // Windows Server 2022 runners ship tar without liblzma, so reading XZ can hang.
  // On those systems, use 7-Zip to decompress data.tar.xz into data.tar first.
  let data = 'data.tar.xz';
  const tarVersion = execFileSync('tar.exe', ['--version'], { encoding: 'utf8', timeout: 5000 });

  if (!tarVersion.includes('liblzma')) {
    console.log('Using 7-Zip for XZ decompression because tar lacks liblzma');

    const sevenZip = join(process.env.ProgramFiles, '7-Zip', '7z.exe');
    execFileSync(sevenZip, ['e', '-y', '-bso0', data], options);
    data = 'data.tar';
  }

  // With liblzma, tar decompresses data.tar.xz as it extracts the JavaScript.
  // After the 7-Zip step, the same command reads the uncompressed data.tar.
  console.log('Extracting bootstrap.min.js from ' + data);
  const member = './usr/share/javascript/bootstrap/js/bootstrap.min.js';
  execFileSync('tar.exe', ['-xf', data, member], options);

  // Replace the file MSBuild uses only after extraction succeeds.
  await rename(join(work, member), join(output, 'bootstrap.min.js'));
  console.log('Restored ' + debian.source);
} finally {
  await rm(work, { recursive: true, force: true });
}
