# PulseEye Release Signing

> English version. Русская версия: [CODE_SIGNING.md](CODE_SIGNING.md)

## What can be done for free and legally

1. **SignPath Foundation** — free Authenticode signing of open-source software through SignPath Foundation keys. Requirements: a public open-source repository with a suitable license, a clear security policy, verified contributors, and owner MFA. You need to register yourself at https://signpath.org/ , submit the project for review, and install the GitHub App. The certificate will be issued in the name of SignPath Foundation, not PulseEye. This is the best free path for the portable EXE/ZIP and the installer.
2. **Microsoft Store / MSIX** — Microsoft signs packages that have passed Store certification. A Microsoft developer account is required (individual registration may be free only under the program's terms; check the current terms). There is no automatic conversion of an existing EXE to MSIX without testing; a separate packaging scenario and Store compliance are required.
3. **Non-commercial/educational programs** — some CAs offer grants/discounts, but this is not guaranteed. Check with the specific certificate authority.
4. **Self-signed** — free, but does NOT eliminate warnings for other users: their Windows does not trust your certificate, and SmartScreen does not trust the reputation. Suitable only for tests within your own organization; do not ask users to install a random root certificate.

## What is ready in the repository

- The build is versioned from `PulseEye.csproj`.
- The portable archive and installer are built by the `scripts/package-release.ps1` script.
- `dist/SHA256SUMS.txt` allows downloads to be verified before a signature is available.
- A role separation scheme is prepared for CI: the build gets a read-only token, publishing is a separate job with minimal permissions. The signing workflow draft is in [docs/workflows/signpath-draft.yml](docs/workflows/signpath-draft.yml) (outside `.github/workflows`, so it is not triggered) and describes the order: sign the EXE before packaging, the installer before calculating `SHA256SUMS.txt`. Until the SignPath project is approved, the certificate is not connected in the workflow because it is issued only by SignPath after review.

## What only the account owner can do

1. Register with SignPath Foundation and apply for the PulseEye project, specifying the public repository and license.
2. Enable the GitHub App after approval; enable MFA on the GitHub account and for maintainers.
3. After receiving the SignPath parameters, add to GitHub Actions a step that signs the artifacts (the app and installer EXE) through their GitHub Action pinned to a commit SHA; there are no secrets on disk right now.
4. Verify `signtool verify /pa /all PulseEye.exe` and `PulseEye-Setup-<version>.exe`, then publish the signed files.

Without these external steps, any claim that "the file is signed by a trusted publisher" would be false. Inserting a fake signature or a self-signed certificate into a release is prohibited.
