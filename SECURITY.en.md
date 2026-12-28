# PulseEye Security

> English version. Русская версия: [SECURITY.md](SECURITY.md)

## Supported versions

Security fixes are released for the latest published version. Currently this is the 4.0.x line.

## How to report a vulnerability

Use a private report: tab **Security → Advisories → Report a vulnerability**. Do not publish a working exploit or personal data in a regular Issue before the fix.

In the report it is useful to include the version, reproduction steps, expected and actual behavior. Attach the settings file only if it contains no personal data and no web panel PIN (`WebPanelToken`).

## Security model

- PulseEye is a local Windows application. Network features: checking for and downloading updates from GitHub on button press, optional ICMP ping, and an optional web panel. Ping and the web panel are disabled by default.
- The web panel only displays data and accepts no control commands. By default it listens on `127.0.0.1`. With local network access, every request requires a PIN, and after 10 failed attempts the address is blocked for 5 minutes. The connection is not encrypted, and the PIN is stored in `settings.json` in plain text. The QR-code link and the PIN form pass it only on the first login: browser pages (`/`, `/index.html`, `/obs`) receive an HttpOnly `pe_token` cookie (`SameSite=Strict`, `Max-Age=86400`) and a redirect to the URL without the `token` parameter, so the PIN does not stay in the address bar, history, or proxy logs. API and scripts can still pass `?token=PIN` or the `X-PulseEye-Token` header. Do not forward the port to the internet.
- The update is downloaded over HTTPS only from GitHub and verified against `SHA256SUMS.txt` from the same release. This protects against file corruption but not against tampering with the release itself.
- The main part runs without elevation. The helper is needed to read some sensors and FPS and is launched via UAC or, if you enabled it yourself, via a Task Scheduler task. Both the task and the UAC launch are available only to a copy in `Program Files` / `Program Files (x86)` or `ProgramData`, which regular programs cannot write to (the path, the folder, and all nested `.exe`, `.dll`, `.json`, `.config` files are checked). A copy in a user directory or the portable archive works without elevation: CPU and motherboard sensors, FPS, fan control, and power limit are unavailable in it, and when you try to launch it, a message appears suggesting that you install PulseEye in `Program Files` for all users. Moving the folder to `Program Files` manually does not help: the old access rights are preserved and the check fails — a fresh installation is required.
- The helper is launched by the same `PulseEye.exe` with the `--helper` argument; no separate service is installed.
- PresentMon and the PawnIO installer are supplied as separate signed third-party files. Before running `PawnIO_setup.exe`, the helper verifies its SHA-256 (pinned in `PawnIoTrust`) and its Authenticode signature against the pinned signer certificate thumbprint, and that the file itself cannot be modified outside the protected installation. The PawnIO driver is installed only with explicit consent: installation is off by default, it can be enabled with the "Install the PawnIO driver for CPU and motherboard temperatures" checkbox in the helper settings plus a confirmation, and only then does the helper receive the `--install-pawnio` argument (when the driver is missing). Their origin is given in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). The elevated helper launches `PresentMon.exe` and `PawnIO_setup.exe` only from the protected installation, where a regular user cannot modify their files.
- Helper telemetry goes over a one-way local channel; network access is forbidden. The client verifies that the server is the same `PulseEye.exe` (the full path matches) and, in a normal launch, also that the process is elevated. Together with the readings, the client receives a random session secret. Fan and power limit commands are accepted over two separate channels only from a `PulseEye.exe` process from the same file (your SID or the interactive session user is checked) and only with this secret; without it, the command is rejected. The secret is valid for the duration of one helper run.
- The fan mode is applied by button press, and also automatically if you enabled launch at startup or a game profile. Control returns to the firmware on exit, loss of connection to the helper, an error, and overheating.
- Metric history is stored in memory. The last 20 session reports are saved locally automatically; export to CSV, Markdown, and JSON is performed only by button press.

## What you should understand

- The build is not yet signed with an Authenticode certificate. Windows may warn when launching a downloaded file. Archive integrity is verified against the published SHA-256 sum.
- Protection against file modification on disk is provided by access rights, the `TrustedPath` check when launching the elevated helper, and code signing. If an attacker can write files to the installation folder and that folder passed the check as protected (for example, the permissions were configured incorrectly), they can replace the executable; do not place PulseEye in a shared writable folder.
- Launching the helper without a UAC prompt is more convenient but weaker than the normal launch: a program already running under your account can start the same task and try to influence it through user environment variables. If this matters to you, keep the regular launch with confirmation.
- Open source is not a DRM mechanism. It can be studied, rebuilt, and modified; that is not a vulnerability.
- The bundled components require current Windows and .NET security updates.
- Fan control changes physical fan speeds. Use it deliberately; if noise, overheating, or instability occurs, immediately press "Return to Auto".

## Dependencies

When building, check for vulnerable packages with the command:

```powershell
dotnet list PulseEye.csproj package --vulnerable --include-transitive
```
