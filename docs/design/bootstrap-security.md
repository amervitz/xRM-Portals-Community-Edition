# Bootstrap security fixes

MasterPortal keeps Bootstrap 3.4.1 for compatibility with Power Pages templates, themes and customer scripts. The npm package supplies the CSS and Glyphicons fonts. For `js/bootstrap.min.js`, the portal uses the JavaScript from [Debian's libjs-bootstrap](https://packages.debian.org/trixie/libjs-bootstrap) version `3.4.1+dfsg-6`. Debian backported the fixes to Bootstrap 3, so the portal can keep the same public paths and JavaScript API without applying patches. The build minifies Debian's `bootstrap.js` itself, because Debian's `bootstrap.min.js` drops the copyright banner. Both files contain the same code.

## What the Debian build changes

| Advisory | Component | Behavior to verify |
| --- | --- | --- |
| [CVE-2024-6485](https://security-tracker.debian.org/tracker/CVE-2024-6485) | Buttons | A loading label from `data-loading-text` displays as text. Debian also escapes the saved reset value, so a button that originally contained an icon can display its markup after reset. |
| [CVE-2025-1647](https://security-tracker.debian.org/tracker/CVE-2025-1647) | Tooltips and popovers | The sanitizer uses `DOMParser` and validates the fallback document implementation. If neither works, it raises an error instead of returning unfiltered HTML. |

Debian also cancels carousel control clicks when the target is not a carousel. The [CVE Program rescinded CVE-2024-6484](https://www.cve.org/CVERecord?id=CVE-2024-6484). Keep the carousel regression check because the behavior still differs from upstream.

## How the file reaches the portal

1. [ClientBundles.targets](../../Build/ClientBundles.targets), imported by MasterPortal.csproj, runs `RestoreNpmPackages` before `RestoreBootstrapJavaScript`. The first target runs `npm ci` with install scripts disabled. A clean npm restore removes the previous Debian file along with the rest of `node_modules`.
2. The second target runs `npm run restore-bootstrap` when the output is missing or older than [package.json](../../package.json), [package-lock.json](../../package-lock.json) or [Build/restore-bootstrap.mjs](../../Build/restore-bootstrap.mjs). The script checks that the Debian package's upstream version matches the npm pin.
3. The script downloads the `.deb` from the Debian mirror and tries Debian Snapshot if the download fails. It checks the archive against `bootstrapJavaScript.sha256` in `package.json`. A checksum mismatch stops the build. The npm lockfile covers only the npm package. When `BOOTSTRAP_DEB_CACHE` names a folder, the script keeps the verified package there and reuses it while its checksum matches. GitHub Actions caches that folder by checksum, so each Debian revision downloads once.
4. Windows `tar.exe` reads `data.tar.xz` from the archive and extracts `./usr/share/javascript/bootstrap/js/bootstrap.js`. Terser minifies it into `node_modules/.debian/bootstrap.min.js`, keeping the copyright banner. Like Bootstrap's own build, it compresses the code as well as shortening names. On systems where `tar.exe --version` omits `liblzma`, including the Windows Server 2022 Actions runner, the script first decompresses the XZ archive with `%ProgramFiles%\7-Zip\7z.exe`. The build never installs the Debian package.
5. The project links that file as `js/bootstrap.min.js`. `CopyLinkedContentFiles` copies it into the local project before the build. Publishing uses the same link.

## Reviewing Dependabot alerts

Dependabot can still flag `bootstrap@3.4.1` because it appears in the npm lockfile. For each advisory, check which asset it affects and confirm the deployed file contains the fix. These two fixes cover the project's linked JavaScript. Review any additional copies loaded by site templates or custom bundles separately.

To verify a local build, run the following from the repository root in a Visual Studio developer shell. The two hashes should match. Check the published site's `js/bootstrap.min.js` against the same hash before recording the Debian revision and verification results on an alert.

```powershell
MSBuild.exe Samples/MasterPortal/MasterPortal.csproj /t:Rebuild /p:Configuration=Release
Get-FileHash node_modules/.debian/bootstrap.min.js, Samples/MasterPortal/js/bootstrap.min.js
```

## Updating Bootstrap

1. Check the [Debian security tracker](https://security-tracker.debian.org/tracker/source-package/twitter-bootstrap3) and the Bootstrap version Power Pages serves. The Debian revision is pinned and does not advance automatically.
2. Update the source, mirror URL, [Snapshot](https://snapshot.debian.org/package/twitter-bootstrap3/) fallback and [published SHA-256](https://packages.debian.org/trixie/all/libjs-bootstrap/download) together in `package.json`. If the upstream version changes, update the npm dependency and regenerate the lockfile with `npm install`.
