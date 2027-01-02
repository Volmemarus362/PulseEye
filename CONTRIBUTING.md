# Contributing to PulseEye

Thanks for your interest in PulseEye! Bug reports, translations, documentation fixes and code contributions are welcome.

## Before you start

- For a bug, open an issue with the bug report form and fill in the version, Windows version, CPU/GPU/driver and diagnostics as completely as you can.
- For a new feature, open a feature request or start a thread in [Discussions](https://github.com/Volmemarus362/PulseEye/discussions) before writing code, so the design can be agreed first.
- Report security problems privately — see [SECURITY.md](SECURITY.md). Public issues must not contain vulnerability details.
- By participating in the project you agree to follow the [Code of Conduct](CODE_OF_CONDUCT.md).

## Requirements

- Windows 10/11 x64
- [.NET SDK 10 LTS](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Inno Setup 6](https://jrsoftware.org/isinfo.php) — only for building the installer

## Build and test

```powershell
dotnet restore .\PulseEye.csproj --runtime win-x64
dotnet build .\PulseEye.csproj -c Release -r win-x64 --no-restore
dotnet run --project .\tests\UpdaterTests\UpdaterTests.csproj -c Release -- --offline
dotnet run --project .\tests\FeatureTests\FeatureTests.csproj -c Release
```

- The test projects are small console runners, not `dotnet test` projects: they print `PASS`/`FAIL` lines and exit with a non-zero code on failure.
- `UpdaterTests --offline` needs no network access and checks the update parser, version handling and installer command line.
- `FeatureTests` cover themes, localization, HID, sessions, profiles, web panel, security checks and more. They expect normal Windows access to temporary files and `HKCU`; run them outside restricted sandboxes.
- Some checks that need administrator rights (for example a real elevated helper or fan control) are not run by the suite; verify them manually when your change touches that area.

Packaging (installer + portable ZIP + checksums):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\package-release.ps1
```

Local archives are rebuilt with different timestamps on every run, so their SHA-256 differs from the published files. Maintainers take manifest hashes only from the published release's `SHA256SUMS.txt`.

## Project layout

- `PulseEye.csproj`, `App.xaml*`, `MainWindow*`, `WidgetView*` — the WPF application shell and widget.
- `ControlCenterWindow.cs` — the unified Control Center (overview, charts, processes, sessions, fans, HID, web/profiles, quick/full settings).
- `Services/` — sensors, helper IPC, fans, HID batteries, session analysis, updates, settings storage, security helpers (`TrustedPath`, `PipePeer`).
- `Themes/`, `Controls/` — theme rendering and reusable controls.
- `Themes/TaskbarStripView.cs`, `Services/HelperProtocol.cs`, `Services/Fans/FanProtocol.cs` — the taskbar mini-strip and helper pipes.
- `Localization.cs` — all interface strings for 10 languages.
- `tests/FeatureTests/`, `tests/UpdaterTests/` — test runners.
- `installer/`, `scripts/`, `winget/`, `scoop/` — packaging and distribution manifests.
- `docs/` — signing/distribution notes and the release notes template.

## Coding guidelines

- Match the existing style (nullable reference types, file-scoped namespaces, `T.Check` in tests, `LocText` for user-facing messages).
- Every user-visible string goes through `Localization.cs`. Add the key for **all 10 languages** (ru, en, zh, es, pt, de, fr, ja, ko, tr) with identical `{0}`-style placeholders. `LocalizationCoverage` in FeatureTests fails when a translation is missing or placeholders differ. Do not put Russian literals in `.cs`/`.xaml` user-visible paths; tests handle the exceptions.
- Do not add NuGet dependencies without discussing it first. `THIRD-PARTY-NOTICES.md` must stay accurate, and bundled binaries in `Resources/` keep their license files.
- Keep the security invariants described in [SECURITY.md](SECURITY.md): named-pipe ACLs (no Network logon, explicit user SID), helper trust checks for `PulseEye.exe`, `PresentMon.exe`, `PawnIO_setup.exe` and NVML, session auth on fan pipes, SHA-256 verification of updates. Do not weaken them.
- Keep the diff focused: no unrelated reformatting, no generated folders (`publish/`, `dist/`, `bin/`, `obj/`, `.uitest/`).
- README.md, README.en.md and README.zh.md must stay in sync when features, requirements or setup steps change.

## Commit messages

Use short imperative summaries, optionally with a scope:

```text
Fix: keep settings when the profile is unreadable
Docs: add issue templates and contributing guide
CI: pin actions and run the vulnerability check strictly
```

Explain the "why" in the body when it is not obvious. One logical change per commit is preferred.

## Pull requests

- One topic per PR; link the related issue.
- Fill in the PR template and describe how the change was tested, including hardware and Windows version for sensor, fan or HID changes.
- CI must be green. A PR that changes `release.yml` must keep the version check and test steps intact.
- Do not bump the version, rewrite tags, or edit a published release/release notes in a regular PR. Releases are prepared by the maintainer: the version must match between `PulseEye.csproj`, `installer/PulseEye.iss`, `tests/UpdaterTests/Program.cs`, `winget/`, `scoop/pulseeye.json` and the first line of `RELEASE_NOTES.md`.
- New releases get a short English `Summary (EN)` block at the top of `RELEASE_NOTES.md` (after the Russian heading), and release notes must not refer to the old name `SysPulse`.

## Releases (maintainers)

1. Bump the version everywhere it is pinned (command above) and add a `CHANGELOG.md` section.
2. Update READMEs if user-facing behavior changed; rewrite `RELEASE_NOTES.md` so its first line contains the new version.
3. Run the build, both test runners and `scripts/package-release.ps1` locally (the optional workflow draft in `docs/` shows where signing belongs once SignPath access is approved — see [CODE_SIGNING.md](CODE_SIGNING.md)).
4. Push the annotated tag `v<version>`. `.github/workflows/release.yml` re-runs the tests, packages the installer and portable ZIP, creates `SHA256SUMS.txt` and publishes the GitHub release.
5. Update `winget/` and `scoop/` hashes from the published release's `SHA256SUMS.txt` and submit them to the package repositories (see [docs/SIGNING_AND_DISTRIBUTION.md](docs/SIGNING_AND_DISTRIBUTION.md)).
