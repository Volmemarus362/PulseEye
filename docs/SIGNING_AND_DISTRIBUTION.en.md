# Code Signing, winget, and Scoop

> English version. Русская версия: [SIGNING_AND_DISTRIBUTION.md](SIGNING_AND_DISTRIBUTION.md)

This document describes how to publish a signed PulseEye release and publish it to package managers. All external steps (registration with SignPath, PRs to `microsoft/winget-pkgs` and `ScoopInstaller/Extras`) are performed by the account owner: the manifests prepared in the repository are not sent anywhere by themselves.

**Status as of version 4.0.5.** The release is published; the `winget/` and `scoop/pulseeye.json` manifests are verified against the `SHA256SUMS.txt` from the published release (installer `d8347424…01f8e`, zip `4460dce4…06946`), but have not yet been sent to the external repositories. Code signing is not configured: the owner connects it after SignPath approval. Do not use hashes from the local `dist/` folder — a local rebuild changes the checksums.

## 1. Free code signing (SignPath Foundation)

PulseEye is distributed under MIT, so the project can obtain a free Authenticode signature through [SignPath Foundation](https://signpath.org/). The certificate is issued in the name of SignPath Foundation, not PulseEye; SmartScreen reputation builds up over time. An overview of options and limitations is in [CODE_SIGNING.md](../CODE_SIGNING.md).

### What the owner does

1. Registers at https://signpath.org/, applies for the PulseEye project: public repository, MIT license, `SECURITY.md` policy, build in GitHub Actions. Enables MFA on the account and for maintainers.
2. Installs the SignPath GitHub App for the repository and obtains the project parameters from SignPath: `organization_id`, `project_slug`, `signing_policy_slug`, `artifact_configuration_slug` for the EXE and for the installer.
3. Sets up in the GitHub settings (`Settings → Secrets and variables → Actions`):
   - secret `SIGNPATH_API_TOKEN` (obtained in SignPath at signing time, not committed);
   - variables `SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG`, `SIGNPATH_SIGNING_POLICY_SLUG`, `SIGNPATH_EXE_CONFIGURATION_SLUG`, `SIGNPATH_INSTALLER_CONFIGURATION_SLUG`.
4. Following the SignPath instructions, pins their GitHub Action to a commit SHA (not a floating tag) and moves the draft into the working workflow.
5. Before building the release, verifies the signature: `signtool verify /pa /all PulseEye.exe` and `signtool verify /pa /all PulseEye-Setup-<version>.exe`; the file properties show a "Digital signature" by SignPath Foundation.

### What is already prepared in the repository

- [docs/workflows/signpath-draft.yml](workflows/signpath-draft.yml) — workflow draft. It lies **outside** `.github/workflows`, so GitHub does not trigger it. This is a skeleton with `TODO` and placeholders `<PIN_SHA>` / `<PIN_SIGNPATH_ACTION_SHA>`: before moving it into `.github/workflows`, they must be replaced with the actual action commits from the SignPath documentation, and the inputs must be checked against the current version of `signpath/github-action-submit-signing-request`.
- The signing order is fixed in the draft: publish the unsigned `PulseEye.exe` → sign → build the zip and installer from the signed exe → sign the installer → **only after signing** calculate `SHA256SUMS.txt` and publish. Signing changes the file contents, so hashes calculated earlier do not fit the release.
- The current `scripts/package-release.ps1` does publish, zip, installer, and `SHA256SUMS.txt` in one pass. For the working SignPath workflow it must be split into steps: publish → sign `publish\PulseEye.exe` → pack the zip from publish → build the installer → sign `dist\PulseEye-Setup-<version>.exe` → calculate `dist\SHA256SUMS.txt`. The workflow draft shows the required job sequence.
- Update `winget/` and `scoop/pulseeye.json` only against the checksums of the **published signed** release (see section 4).

## 2. winget

The manifests are in `winget/` (version 4.0.5):

- `Volmemarus362.PulseEye.yaml` — version;
- `Volmemarus362.PulseEye.installer.yaml` — type `inno`, `Scope: user`, `UpgradeBehavior: install`, `ProductCode`, installer URL, and its SHA-256;
- `Volmemarus362.PulseEye.locale.en-US.yaml` and `...locale.ru-RU.yaml` — descriptions.

Manifest check: `winget validate .\winget\` (succeeded for 4.0.5), and the script from section 4.

### How to update after a new release

1. After the `vX.Y.Z` release is successfully published, download `SHA256SUMS.txt` from its assets.
2. In `winget/` update: `PackageVersion` in all four files; `InstallerUrl` to `.../releases/download/vX.Y.Z/PulseEye-Setup-X.Y.Z.exe`; `InstallerSha256` — the installer hash from the downloaded `SHA256SUMS.txt`; `AppsAndFeaturesEntries.DisplayName`; and, if needed, the description in the locale files.
3. Check: `winget validate .\winget\` and `scripts/check-distribution-manifests.ps1 -SumsPath <downloaded SHA256SUMS.txt>`.
4. Submit a PR to [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs): fork, branch, the directory `manifests/v/Volmemarus362/PulseEye/<version>/` with four files, commit, and PR (or `wingetcreate submit` if available; `wingetcreate` is not installed on the release machine). **A PR to an external repository is submitted only with the account owner's approval.**

## 3. Scoop

`scoop/pulseeye.json` for version 4.0.5 points to the release zip asset, stores the `hash` from the published `SHA256SUMS.txt`, `extract_dir: PulseEye-<version>-win-x64`, and the `PulseEye.exe` shortcut. `checkver: github` and `autoupdate` are already configured: on a new release, the version comes from GitHub, the url from the template `v$version/PulseEye-$version-win-x64.zip`, and the hash from `$baseurl/SHA256SUMS.txt`.

Publication options (chosen by the owner): an own bucket (create a bucket repository and put the manifest in `bucket/pulseeye.json`) or a PR to [ScoopInstaller/Extras](https://github.com/ScoopInstaller/Extras) following their criteria. Scoop is not installed on the release machine, so locally only the field check with the script from section 4 is performed; `scoop install pulseeye` can be checked after the bucket/PR is published.

## 4. Verifying manifests against the published release

```powershell
# 1) download the sums from the published release (not from dist\)
Invoke-WebRequest https://github.com/Volmemarus362/PulseEye/releases/download/v4.0.5/SHA256SUMS.txt -OutFile .\sums.txt
# 2) verify winget and Scoop against the version from PulseEye.csproj and these sums
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\check-distribution-manifests.ps1 -SumsPath .\sums.txt
```

The expected result is `TOTAL: all checks passed` and exit code `0`. The script checks `PackageIdentifier`, version, URL, and installer SHA-256 in the four winget manifests, and in Scoop — version, URL, hash, `extract_dir`, and `checkver`.

## 5. English summary in the release notes

`.github/workflows/release.yml` takes the release text from `RELEASE_NOTES.md` and requires the first line to contain the version. The template for future releases is [docs/RELEASE_NOTES_TEMPLATE.md](RELEASE_NOTES_TEMPLATE.md): Russian heading and introduction, then a short `## Summary (EN)` block, then the remaining sections.

Already published releases are not rewritten retroactively; `RELEASE_NOTES.md` for version 4.0.5 remains as is. The previous product name is not mentioned in new texts.
