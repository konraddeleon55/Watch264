# Watch264 Release & WinGet Publishing Guide

This directory contains the WinGet manifest generator (`generate-manifests.ps1`) and generated manifests for **`DarnokTechnologies.Watch264`**.

---

## 1. Cut a GitHub Release

The `.github/workflows/release.yml` workflow runs automatically when you push a semantic version tag (`v<major>.<minor>.<patch>`):

```powershell
git tag v1.0.0
git push origin v1.0.0
```

You can also trigger it manually from **Actions → Release → Run workflow** by entering the version without the `v` prefix (e.g., `1.0.0`).

Each release run:
1. Runs the full `Watch264.Tests` suite in `Release` configuration.
2. Builds the self-contained WiX v5 installer (`Watch264-<version>-x64.msi`).
3. Packages a portable archive (`Watch264-<version>-win-x64-portable.zip`) and `SHA256SUMS.txt`.
4. Publishes all three assets to GitHub Releases.
5. Generates matching WinGet manifests and uploads them as the **`winget-manifests-v<version>`** workflow artifact.

---

## 2. First-Time Submission to `microsoft/winget-pkgs`

> **Important:** WiX assigns a new `ProductCode` GUID (and MSI `InstallerSha256`) on every build. Always submit the manifests generated from the **exact `.msi` uploaded to GitHub Releases**, not from a separate local build.

1. Download and extract the **`winget-manifests-v<version>`** artifact from the GitHub Actions Release workflow run (or run `.\packaging\winget\generate-manifests.ps1` locally against the exact `.msi` downloaded from GitHub Releases).
2. Validate the extracted manifest folder locally on Windows:
   ```powershell
   winget validate --manifest .\d\DarnokTechnologies\Watch264\<version>
   ```
3. Fork [`microsoft/winget-pkgs`](https://github.com/microsoft/winget-pkgs), copy `manifests/d/DarnokTechnologies/Watch264/<version>/` into your fork under `manifests/d/DarnokTechnologies/Watch264/<version>/`, and open a Pull Request.
   - Alternatively, once the GitHub Release is published, you can use `wingetcreate submit https://github.com/konraddeleon55/Watch264/releases/download/v<version>/Watch264-<version>-x64.msi` and compare/merge any metadata fields with the generated `.locale.en-US.yaml`.

---

## 3. Enable Automatic WinGet Updates for Future Releases

Once `DarnokTechnologies.Watch264` is accepted into `microsoft/winget-pkgs`, future releases can automatically open a WinGet update PR via `vedantmgoyal9/winget-releaser`:

1. Create a GitHub Personal Access Token (classic `public_repo` scope, or a fine-grained token with access to your `winget-pkgs` fork and `microsoft/winget-pkgs` PRs) and save it in **Settings → Secrets and variables → Actions → Secrets** as `WINGET_TOKEN`.
2. In **Settings → Secrets and variables → Actions → Variables**, add:
   - `ENABLE_WINGET_PUBLISH` = `true`

With those configured, every non-prerelease tag push (or manual dispatch with `publish_winget` checked) will publish the GitHub Release first and then automatically submit the updated WinGet manifest PR.
