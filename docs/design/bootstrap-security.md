# Bootstrap security fixes

MasterPortal keeps Bootstrap 3.4.1 for compatibility with Power Pages templates, themes and customer scripts. The npm package supplies the CSS, JavaScript and Glyphicons fonts. Debian backported security fixes to Bootstrap 3 in its [twitter-bootstrap3](https://sources.debian.org/src/twitter-bootstrap3/3.4.1+dfsg-6/debian/patches/) source package, version `3.4.1+dfsg-6`. The build applies those patches to npm's JavaScript, so the portal keeps the same public paths and JavaScript API.

## What the patches change

| Patch | Component | Behavior to verify |
| --- | --- | --- |
| [0003-CVE-2024-6485.patch](../../Build/bootstrap-patches/0003-CVE-2024-6485.patch) ([advisory](https://security-tracker.debian.org/tracker/CVE-2024-6485)) | Buttons | A loading label from `data-loading-text` displays as text. Debian also escapes the saved reset value, so a button that originally contained an icon can display its markup after reset. |
| [CVE-2025-1647.patch](../../Build/bootstrap-patches/CVE-2025-1647.patch) ([advisory](https://security-tracker.debian.org/tracker/CVE-2025-1647)) | Tooltips and popovers | The sanitizer uses `DOMParser` and validates the fallback document implementation. If neither works, it raises an error instead of returning unfiltered HTML. |

[0002-CVE-2024-6484.patch](../../Build/bootstrap-patches/0002-CVE-2024-6484.patch) cancels carousel control clicks when the target is not a carousel. The [CVE Program rescinded CVE-2024-6484](https://www.cve.org/CVERecord?id=CVE-2024-6484). The patch is kept out of an abundance of caution.

## Build process

1. [ClientBundles.targets](../../Build/ClientBundles.targets), imported by MasterPortal.csproj, runs `RestoreNpmPackages` before `BuildBootstrapJavaScript`. The first target runs `npm ci` with install scripts disabled. A clean npm restore removes the previous patched file along with the rest of `node_modules`.
2. The second target runs [Build/build-bootstrap.mjs](../../Build/build-bootstrap.mjs) when the output is missing or older than the script, a patch, [package.json](../../package.json) or [package-lock.json](../../package-lock.json).
3. The script applies the three files in [Build/bootstrap-patches](../../Build/bootstrap-patches) to `node_modules/bootstrap/dist/js/bootstrap.js`. The patches are unmodified copies of Debian's. They name Bootstrap's separate source files, which the combined file contains unchanged. If a patch is missing, or the lines around a change don't match, the build stops.
4. Terser minifies the result into `node_modules/.patched/bootstrap.min.js`, keeping the copyright banner. Like Bootstrap's own build, it compresses the code as well as shortening names.
5. The project links that file as `js/bootstrap.min.js`. `CopyLinkedContentFiles` copies it into the local project before the build. Publishing uses the same link.

## Reviewing Dependabot alerts

Dependabot can still flag `bootstrap@3.4.1` because it appears in the npm lockfile. For each advisory, check which asset it affects and confirm the deployed file contains the fix. These two fixes cover the project's linked JavaScript. Review any additional copies loaded by site templates or custom bundles separately.

To verify a local build, run the following from the repository root in a Visual Studio developer shell. The two hashes should match. Check the published site's `js/bootstrap.min.js` against the same hash before recording the patches and verification results on an alert.

```powershell
MSBuild.exe Samples/MasterPortal/MasterPortal.csproj /t:Rebuild /p:Configuration=Release
Get-FileHash node_modules/.patched/bootstrap.min.js, Samples/MasterPortal/js/bootstrap.min.js
```

## Updating Bootstrap

1. Check the [Debian security tracker](https://security-tracker.debian.org/tracker/source-package/twitter-bootstrap3). The patches don't update automatically.
2. Download the new revision's `.debian.tar.xz` from the [Debian archive](https://deb.debian.org/debian/pool/main/t/twitter-bootstrap3/), check it against the SHA-256 in the matching `.dsc` file, and copy the JavaScript patches from `debian/patches` to `Build/bootstrap-patches` unmodified. List new patches in `Build/build-bootstrap.mjs`, in the order of Debian's `series` file.
3. If the Bootstrap version changes, update the npm dependency and regenerate the lockfile with `npm install`.
4. Update the Debian version in this guide and in `THIRD-PARTY-NOTICES.md`.
