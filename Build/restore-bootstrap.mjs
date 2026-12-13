import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdir, mkdtemp, readFile, rename, rm, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import { minify } from 'terser';

const { bootstrapJavaScript: debian, dependencies } = JSON.parse(await readFile('package.json', 'utf8'));

// Keep Debian's JavaScript on the same Bootstrap version as npm's CSS and fonts.
if (!debian.source.startsWith('Debian libjs-bootstrap ' + dependencies.bootstrap + '+')) {
  throw new Error('Review the Debian JavaScript version when upgrading Bootstrap CSS and fonts.');
}

function verified(archive) {
  return createHash('sha256').update(archive).digest('hex') === debian.sha256;
}

async function download(url) {
  console.log('Downloading ' + debian.source + ' from ' + new URL(url).hostname);

  const response = await fetch(url, { signal: AbortSignal.timeout(30000) });
  if (!response.ok) throw new Error(url + ' returned HTTP ' + response.status);

  return Buffer.from(await response.arrayBuffer());
}

// BOOTSTRAP_DEB_CACHE can name a folder that keeps the verified package between builds, as CI does.
const cacheFolder = process.env.BOOTSTRAP_DEB_CACHE;
const cachePath = cacheFolder ? join(cacheFolder, debian.sha256 + '.deb') : null;

async function readCache() {
  if (!cachePath) return null;

  const archive = await readFile(cachePath).catch(() => null);
  if (!archive) return null;

  if (!verified(archive)) {
    console.warn('Ignoring a cached package that fails the SHA-256 check');
    return null;
  }

  console.log('Using the cached ' + debian.source);
  return archive;
}

let archive = await readCache();

if (!archive) {
  // The mirror may retire older revisions. Snapshot keeps a copy of the same package.
  archive = await download(debian.url).catch(error => {
    console.warn(error.message + '. Trying Debian Snapshot.');
    return download(debian.fallback);
  });

  // Verify the entire .deb from either source before opening or caching it.
  if (!verified(archive)) {
    throw new Error('SHA-256 mismatch for ' + debian.source);
  }

  if (cachePath) {
    await mkdir(cacheFolder, { recursive: true });
    await writeFile(cachePath, archive);
  }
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
  console.log('Extracting bootstrap.js from ' + data);
  const member = './usr/share/javascript/bootstrap/js/bootstrap.js';
  execFileSync('tar.exe', ['-xf', data, member], options);

  // Debian's bootstrap.min.js drops the copyright banner. Minifying the source keeps it. Like Bootstrap's own
  // build, this compresses the code as well as shortening names.
  const source = await readFile(join(work, member), 'utf8');
  const { code } = await minify({ 'bootstrap.js': source });
  await writeFile(join(work, 'bootstrap.min.js'), code);

  // Replace the file MSBuild uses only after minifying succeeds.
  await rename(join(work, 'bootstrap.min.js'), join(output, 'bootstrap.min.js'));
  console.log('Restored ' + debian.source);
} finally {
  await rm(work, { recursive: true, force: true });
}
