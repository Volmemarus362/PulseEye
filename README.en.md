# PulseEye

> ⚠️ **[Important: risks, limitations and code signing](RISKS.en.md)** — read it before installing. This is an enthusiast project: sensor and driver readings may be wrong, and fan control changes real cooling.

[Русский](README.md) · [English](README.en.md) · [简体中文](README.zh.md)

**A system monitor, a game overlay without DLL injection, a Web SensorPanel and a control center for Windows.** A beautiful desktop widget, a taskbar mini-strip or a phone screen via QR code: NVIDIA + AMD + Intel GPUs, CPU, RAM, drives, network/ping, PresentMon 2.x (FPS, 1%/0.1% lows, frame time, GPU/CPU bottleneck), automatic stutter analysis, A/B session comparison, wireless HID battery levels (Attack Shark X11/X6 via 2.4 GHz dongle HID reports, Logitech, Razer, SteelSeries, Corsair, DualSense, Xbox, Bluetooth), visual fan curves, GPU Power Limit and automatic per-game profiles. Runs locally; no ads, no telemetry.

> **Anti-cheat note:** PulseEye does not inject DLLs into games. FPS and frame time come from Windows ETW events through Intel PresentMon 2.x, and sensors are read through the signed PawnIO driver instead of WinRing0. This reduces conflict risks but does not guarantee compatibility: every anti-cheat decides for itself which drivers it blocks. PawnIO 2.2.0 is bundled; if your system already has an older version, PulseEye does not update it — update it manually.

![PulseEye — horizontal Horizon view with HID mouse battery](docs/screenshots/widget-horizon.png)

For the history of changes and details of each version see [CHANGELOG.en.md](CHANGELOG.en.md); release notes for the current release are in [RELEASE_NOTES.md](RELEASE_NOTES.md).

## Features

- **16 metrics:** GPU load and temperature, GPU Hot Spot, video memory, GPU power, CPU load, CPU temperature, per-core load, RAM, memory speed, active-game FPS, SSD temperature and activity, motherboard temperature, network throughput, ping and packet loss. Enable what you need and hide the rest; order is grouped by hardware automatically, and the arrows sort metrics inside a group.
- **Vertical cards and a horizontal analog panel.** Each format has its own designs: Graphite, Obsidian, Neon, Paper, Midnight and Ember for the vertical view; Horizon, Obsidian, Ember, Graphite, Neon and Midnight for the horizontal one.
- **True responsive layout.** The widget reflows to the actual window size: columns, gauges and the core grid fill the available space instead of leaving a shrunken snapshot in the middle of emptiness. Drag any side, corner or the gripper in the bottom-right corner.
- **Compact strip.** FPS, CPU and GPU load and temperature, HID battery and the clock stay visible as the window narrows; when space runs out, extra HID devices, icons and labels are collapsed first, never the core metrics. Width is 400–660 DIP with the battery indicator (down to 320 without HID), height is 40–60 DIP. The battery button toggles the HID battery indicator. A missing temperature sensor shows a dash instead of "0°".
- **Windows taskbar mini-strip.** Four styles: Aurora (gradient), Classic (icons and numbers), Mono (monochrome) and Curves (CPU and GPU mini-charts). CPU, GPU, Memory, Network, Ping and FPS indicators are toggled individually. The strip respects the centred Windows 11 button group and reduces its height when space is tight instead of covering app buttons. Settings: "Control Center → Web / Profiles → Taskbar, network and launch without UAC".
- **Hide-tab** 40×26 DIP collapses the widget completely. It can be dragged along the top edge of any connected monitor.
- **Always on top and click-through.** Play with the widget visible and not stealing the mouse. Press `Ctrl+Alt+L` to leave click-through.
- **Background opacity, refresh rate 250 ms / 500 ms / 1 s / 2 s, scale 60–200%**, drive selection and one of 10 interface languages.
- **Settings apply immediately and are saved.** Reliable autostart at Windows sign-in and desktop-shortcut creation from settings or the tray menu.
- **"Potato mode":** a widget-header button and a Quick Settings toggle. Keeps only FPS and CPU/GPU load and temperature and stops heavy polling of RAM, drives, network and processes. Turning it off restores the previous set of metrics.
- **Game sessions, FPS and Stutter Autopsy.** PresentMon 2.x via ETW provides FPS, 1% / 0.1% lows, frame time and GPU Busy with a live "CPU-bound or GPU-bound" verdict. Only games are recorded in Sessions: utilities, browsers and launchers create no entries. After each game PulseEye breaks down stutter causes (VRAM shortage, throttling, background processes such as Chrome/Defender), compares two sessions "before" and "after" and exports reports to Markdown or JSON. The last 20 reports are stored locally. Any unwanted game or program can be excluded from tracking on the Sessions tab.
- **Wireless peripheral batteries without G HUB / Synapse / iCUE:** **Logitech HID++ 2.0** (Unifying, Logi Bolt, Lightspeed), **Razer** (30+ models), **SteelSeries**, **Corsair**, **Sony DualSense / DualShock 4**, **Xbox (XInput)**, Bluetooth and **Attack Shark X11/X6** (2.4 GHz dongle `1D57:FA60` and wired mode `1D57:FA55`). PulseEye does not change device settings.
- **Fans, Power Limit and per-game profiles.** The NVIDIA fan curve is edited with the mouse, the temperature source is selectable (`GPU`, `Hotspot`, `CPU`, `Max(CPU, GPU)`), modes are Auto, Quiet, Game, Max and Manual %; on overheating, an NVML error or program exit, control returns to the firmware. GPU power limit switches in one click (65% / 80% / 100% / 110%). Changing them requires administrator rights, so the helper executes the commands. USB controllers supported by LibreHardwareMonitor (for example NZXT Grid and Kraken) are shown through the helper; Corsair controllers are not supported. Per-game profiles can collapse the widget, enable click-through, change the fan mode and NVIDIA power limit, pick a Windows power plan and restore the previous values after exit.
- **Web SensorPanel via QR code and transparent OBS Browser Source (off by default):** a local HTTP + WebSocket server for an old phone, tablet, an in-case mini display, OBS (`/obs`), scripts (`/api/snapshot`) and live data (`/ws`). Initially reachable only on this computer: `127.0.0.1:9845`. Wi-Fi/LAN access is enabled separately and requires a PIN: it is already in the QR code or can be entered on the page. After the first login the browser receives the HttpOnly `pe_token` cookie and is redirected to a URL without the PIN, so the PIN is no longer kept in the address bar; scripts may pass `?token=PIN` or the `X-PulseEye-Token` header. The connection is not encrypted — enable LAN access only on trusted networks.
- **Notifications** warn about low device battery, GPU/CPU/SSD overheating and a GPU fan stopping under load; optionally with sound. Everything is configured in "Control Center → Web / Profiles".
- **10 interface languages:** Русский, English, 简体中文, Español, Português, Deutsch, Français, 日本語, 한국어, Türkçe — switched instantly in Settings and in the Control Center header.
- **Helper launch without UAC (optional):** a Windows Task Scheduler task enabled in "Control Center → Web / Profiles". It is available only when PulseEye is installed for all users, i.e. in `Program Files` — the installer offers that option. It is deliberately unavailable for per-user installs and portable copies: a file in a user-writable folder could be replaced and then launched with elevated rights.

> Fan control changes real RPM. Do not disable the automatic fail-safe, and do not run MSI Afterburner/FanControl with manual control over the same fan at the same time.

## PulseEye Control Center

Open the Control Center from Settings, the tray menu, or by launching `PulseEye.exe` again. The top navigation uses one dark style; every page works locally.

- **System overview.** GPU load and temperature, VRAM, power, core clock, fan RPM and PWM, driver, throttling signs and slowdown/shutdown thresholds. **NVML reconnects automatically:** after a driver reinstall without a reboot, PulseEye notices the missing device, releases the old NVML session and retries initialisation with pauses of 1→2→4→8→16→30 seconds. On success the metrics and GPU name come back on their own; no manual restart needed.
- **Charts and history.** Up to 720 minutes of history in RAM (30 by default; changeable in Quick Settings), a window from 1 minute to 2 hours, series selection (CPU, GPU, RAM, FPS and more) and raw CSV export. History is not written to disk and is cleared on exit.
- **Top processes.** Up to 20 processes (configurable), sorted by CPU, memory or GPU load; the list updates in real time. PulseEye only reads process metrics and never terminates them.
- **Game sessions.** Automatic game detection by the active FPS application: duration, average and minimum FPS, 1% low, worst frame, peak GPU temperature, throttling events and stutter analysis. Reports can be exported to Markdown or JSON; the last 20 reports are stored locally in `session-reports.json`.
- **Fans.** The page shows available coolers, PWM range, current RPM and driver policy, the curve and modes. **Modes and the curve apply to NVIDIA card fans via NVML. Board, CPU and controller fans can only be changed if LibreHardwareMonitor found controls for them; PulseEye does not touch them until you press "Apply".** Fan control changes real RPM — do not disable the automatic fail-safe.
- **HID batteries.** Charge level, device type and state (on battery, charging, full) for supported mice, keyboards, headsets and gamepads; the background HID page does not block the device.
- **Web / Profiles.** Web panel, PIN, port, LAN access, QR code, game profiles, notifications, taskbar mini-strip and launching the helper without UAC.
- **Quick and full settings.** Metric order and visibility, language, format and design, themes, scale, opacity, hotkeys, tray, refresh rate and notification thresholds.

> CPU, motherboard and SSD temperatures, GPU Hot Spot and FPS require the running sensor helper (UAC). Without it the overview shows "n/a" or "helper needed", while everything else keeps working.

## Screenshots

All data in the screenshots is demo data: the hardware, drives, processes, peripherals and game sessions are fictional and are not captured from the user's PC.

![PulseEye Control Center — overview](docs/screenshots/overview.png)

![Game sessions — stutter analysis and A/B comparison](docs/screenshots/sessions.png)

![PulseEye Control Center — switching tabs](docs/screenshots/control-center-tabs.gif)

![Live PulseEye widget](docs/screenshots/widget-live.gif)

Screenshots show the Russian interface; PulseEye has 10 UI languages.

| Charts and history | Fans |
|---|---|
| ![Charts](docs/screenshots/charts.png) | ![Fans](docs/screenshots/fans.png) |

| HID batteries | Quick settings |
|---|---|
| ![Batteries](docs/screenshots/batteries.png) | ![Quick settings](docs/screenshots/quick-settings.png) |

| Processes | Web / profiles |
|---|---|
| ![Processes](docs/screenshots/processes.png) | ![Web / profiles](docs/screenshots/web-profiles.png) |

Compact strip with the clock: wide 660×60 and the minimum 400×40 (down to 320×40 without the battery indicator) — the brand name is hidden first, while metrics and time remain:

![Compact strip 660×60](docs/screenshots/compact-wide.png)
![Compact strip 400×40](docs/screenshots/compact-narrow.png)

| Horizontal Horizon | Vertical Graphite |
|---|---|
| ![Horizon](docs/screenshots/widget-horizontal.png) | ![Graphite](docs/screenshots/widget-vertical.png) |

| Compact strip | Settings |
|---|---|
| ![Compact strip](docs/screenshots/widget-compact.png) | ![Settings](docs/screenshots/settings.png) |

## Download and run

The recommended way is the installer:

1. Download `PulseEye-Setup-<version>.exe` from the repository **Releases** page (see the [latest release](https://github.com/Volmemarus362/PulseEye/releases/latest)).
2. Verify the SHA-256 of the file against `SHA256SUMS.txt` from the same release. The file has two lines: the installer and the portable archive.
3. Run the installer and choose who the program is for. "Just me" installs to `%LOCALAPPDATA%\Programs\PulseEye` without administrator rights. "All users" installs to `Program Files` with a UAC prompt; only this option supports launching the helper without a UAC prompt. Desktop shortcut and autostart are optional.
4. Uninstall via "Settings → Apps" or the "Uninstall PulseEye" shortcut in the Start menu. User settings in `%APPDATA%\PulseEye` are not deleted on uninstall.

Portable option: download `PulseEye-<version>-win-x64.zip`, verify its hash and extract the **whole folder** (for example to `C:\Apps\PulseEye`). No installation is needed: it is a self-contained build for 64-bit Windows 10/11 with .NET and the required components inside. For a manual update, close the program and replace the files: settings and session reports live separately in `%APPDATA%\PulseEye`.

```powershell
# Example for version 4.0.6 — substitute the version you downloaded
Get-FileHash .\PulseEye-Setup-4.0.6.exe -Algorithm SHA256
Get-FileHash .\PulseEye-4.0.6-win-x64.zip -Algorithm SHA256
```

**Code signing:** PulseEye uses the SignPath Foundation for code signing its releases — free Authenticode signing for open-source projects. Once the project is approved, released `PulseEye.exe` and the installer are signed through SignPath; builds 4.0.6 and earlier were released unsigned. See [CODE_SIGNING.en.md](CODE_SIGNING.en.md).

### First launch and the Windows warning

Builds 4.0.6 and earlier are **not code-signed**, so Windows SmartScreen may warn once about launching the downloaded EXE. That warning is about the missing digital signature, not a malware detection.

- Make sure you downloaded the file from the official Releases section and that its SHA-256 matches `SHA256SUMS.txt`.
- The installer is distributed without a paid digital signature, so SmartScreen may show an "Unknown publisher" warning. For the portable archive you can remove the internet mark before extracting: **Properties of the archive → Unblock → OK**, or `Unblock-File .\PulseEye-<version>-win-x64.zip`.
- If the warning already appeared on launch: **More info → Run anyway** (or accept the launch in the "Windows Security" window). After the first approved launch PulseEye removes the internet mark from its own EXE/DLL files, so the warning does not appear for them again.

The only way to fully remove the first warning for new users is code signing (Authenticode) and reputation with Microsoft; see [SECURITY.en.md](SECURITY.en.md) and [CODE_SIGNING.en.md](CODE_SIGNING.en.md).

### Sensor helper

CPU load, per-core graphs, RAM, drive information, SSD activity and NVIDIA metrics including power draw work without administrator rights. CPU, motherboard and drive temperatures, GPU Hot Spot, FPS and full AMD/Intel metrics require the helper.

In an all-users install (in `Program Files`), when PulseEye starts with sensors that need the helper enabled, Windows shows UAC — press **Yes**. The helper is launched as the same `PulseEye.exe --helper`, without installing a service. Sensors are accessed through the official PawnIO driver. If it is missing, you can install it from the helper settings: tick "Install the PawnIO driver for CPU and motherboard temperatures" and confirm the question — only after explicit consent and the UAC confirmation does the helper run the bundled official installer `Resources\PawnIO_setup.exe` (the installer's SHA-256 and signature are checked before launch). Installation is disabled by default. Uninstall the driver via "Installed apps" in Windows. FPS is measured by the official PresentMon via ETW. The helper can be stopped or started manually in settings. If UAC is declined, cards show "helper needed" and the other metrics keep working. In a "Just me" install and in the portable build the elevated helper does not run: metrics that need it stay unavailable with a hint to install the program for all users into `Program Files`.

## Metrics

| Metric | What it shows | Source |
|---|---|---|
| GPU load | Graphics processor load | NVIDIA NVML; AMD/Intel — Windows counters or LibreHardwareMonitor + helper |
| GPU temperature | Graphics card die temperature | NVIDIA NVML; AMD/Intel — LibreHardwareMonitor + helper |
| GPU Hot Spot | Hottest point on the die | LibreHardwareMonitor + helper |
| VRAM | Used / total video memory | NVIDIA NVML; AMD/Intel — Windows counters or LibreHardwareMonitor + helper |
| GPU power | Graphics card power draw, W | NVIDIA NVML; AMD/Intel — LibreHardwareMonitor + helper |
| CPU load | Total load + graph | Windows counters |
| CPU temperature | Package temperature; fallback is the maximum across cores | LibreHardwareMonitor + helper |
| Per-core load | Mini-charts of threads | Windows counters |
| RAM | Used / total, fill bar | Windows API |
| Memory speed | Frequency, module count, capacity, channels | WMI |
| FPS in game | Frames per second of the active application, its name and icon | PresentMon + helper |
| SSD temperature | Temperature of the selected drive | LibreHardwareMonitor + helper |
| SSD load | Activity of the selected physical drive, % | Windows counters |
| Motherboard temperature | SuperIO sensor | LibreHardwareMonitor + helper |
| Network | Receive and send rate, Mbit/s | Network adapter counters |
| Ping | Latency, jitter and packet loss | ICMP, off by default |

If a sensor is unavailable, the widget shows "—", "no sensor" or "helper needed". NVIDIA requires an installed driver. AMD and Intel expose name, load and VRAM without the helper; temperature, Hot Spot, power, fan RPM and clocks appear with the helper. Fan control and Power Limit work on NVIDIA only.

## Controls

| Action | How |
|---|---|
| Move the widget | Drag an empty area |
| Resize | Drag any edge, corner or the gripper in the bottom-right corner |
| Scale everything | Settings slider or `Ctrl + mouse wheel` over the widget |
| Collapse to the compact strip | Chevron button in the header, or the Settings/tray item |
| Hide completely | Square button in the header; bring it back by clicking the tab or the tray item |
| Click-through | `Ctrl+Alt+L`; press again or use the tray menu to restore normal mode |
| Collapse / expand the compact strip | `Ctrl+Alt+H` or the chevron button in the header |
| Settings | `Ctrl+Alt+S`, launching the EXE again, or the tray menu |
| Control Center: overview, charts, processes, reports | Tray menu → "Control Center…"; reopen from Settings |
| Tray menu | Right-click the PulseEye tray icon or the widget |

Actions apply instantly and are saved. Switching the format centres the widget on the current monitor. Hotkeys are changed in "Control Center → Quick".

## Settings and data storage

Settings file: `%APPDATA%\PulseEye\settings.json` (atomic write). If that folder is unavailable, `%LOCALAPPDATA%\PulseEye\settings.json` or `data\settings.json` next to the program is used. If the file could not be read at startup, autosaving is blocked until restart, and the Control Center shows a warning with the path to a `settings.json.bad-<date-time>` backup and a "Save over (with backup)" button. Settings are read at application start and applied immediately when changed in the UI; if you edit the file manually while PulseEye is running, the changes take effect only after a restart (and the next save from the UI may overwrite the manual edit, so edit the file with the app closed).

Saved: window position and size, format, design per format, compact strip sizes, metric order and visibility, selected drives, language, opacity, refresh rate, always-on-top, click-through, tab visibility and coordinates, autostart, clock display, global hotkeys, tray icon mode, history length, top-process rows, fan mode and thresholds, web panel and PIN, game profiles, notification thresholds, fan curve, ping, taskbar mini-strip settings and the list of games excluded from tracking. Settings from previous versions load automatically; missing fields get safe defaults. Game-session reports live in `session-reports.json` in the same data folder.

- **Autostart:** primarily a `PulseEye` value in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` with the `--autostart` argument; if policy blocks the registry write, a shortcut in the Startup folder is created. The result is verified and shown in Settings; diagnostics go to `%LOCALAPPDATA%\PulseEye\autostart.log`.
- **Desktop shortcut:** the "Create desktop shortcut" button at the bottom of the behaviour section in Settings, or the tray menu item. Creates `PulseEye.lnk` with the app icon. Settings are not changed. See [PRIVACY.en.md](PRIVACY.en.md) for details.

## Build from source

Requirements: Windows 10/11 x64 and [.NET SDK 9](https://dotnet.microsoft.com/download/dotnet/9.0).

```powershell
git clone https://github.com/Volmemarus362/PulseEye.git PulseEye
cd PulseEye
dotnet build .\PulseEye.csproj -c Release
dotnet run --project .\PulseEye.csproj -c Release
```

Tests are console runners (not `dotnet test`); details and requirements are in [CONTRIBUTING.md](CONTRIBUTING.md):

```powershell
dotnet run --project .\tests\UpdaterTests\UpdaterTests.csproj -c Release -- --offline
dotnet run --project .\tests\FeatureTests\FeatureTests.csproj -c Release
```

Building a release also requires [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`ISCC.exe`). The installer, portable archive and checksums are produced by the script:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\package-release.ps1
```

It publishes a `win-x64` self-contained build to `publish/`, creates the portable archive `PulseEye-<version>-win-x64.zip` and the installer `PulseEye-Setup-<version>.exe` in `dist/` and writes `dist/SHA256SUMS.txt`. The folders `publish/`, `dist/`, `bin/`, `obj/` and `.uitest/` are excluded from Git.

Third-party components: .NET, [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), [PresentMon](https://github.com/GameTechDev/PresentMon), [PawnIO](https://github.com/namazso/PawnIO). The complete license list is in [THIRD-PARTY-NOTICES.en.md](THIRD-PARTY-NOTICES.en.md); PresentMon and PawnIO texts ship in the `Resources` folder.

## Documentation

- [CHANGELOG.en.md](CHANGELOG.en.md) — version history.
- [RELEASE_NOTES.md](RELEASE_NOTES.md) — text for the current GitHub Release.
- [docs/RELEASE_NOTES_TEMPLATE.md](docs/RELEASE_NOTES_TEMPLATE.md) — release notes template with an English summary.
- [scripts/check-distribution-manifests.ps1](scripts/check-distribution-manifests.ps1) — checks the `winget` and `Scoop` manifests against the published `SHA256SUMS.txt`.
- [CONTRIBUTING.md](CONTRIBUTING.md) — build, tests, code style and PR rules.
- [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) — code of conduct.
- [SECURITY.en.md](SECURITY.en.md) — security model and vulnerability reporting.
- [PRIVACY.en.md](PRIVACY.en.md) — what the program reads and stores locally.
- [RISKS.en.md](RISKS.en.md) — risks and limitations.
- [THIRD-PARTY-NOTICES.en.md](THIRD-PARTY-NOTICES.en.md) — third-party components and licenses.
- [CODE_SIGNING.en.md](CODE_SIGNING.en.md) and [docs/SIGNING_AND_DISTRIBUTION.en.md](docs/SIGNING_AND_DISTRIBUTION.en.md) — code signing, `winget` and `Scoop`.
- [docs/audits/2026-12-28-audit.md](docs/audits/2026-12-28-audit.md) — independent audit and fix status.

The Russian originals of these documents sit next to the English files (for example [CHANGELOG.md](CHANGELOG.md)).

## Contributors

- [Volmemarus362](https://github.com/Volmemarus362) — author and maintainer.
- [Vorand3Dart](https://github.com/Vorand3Dart) — the 3.0.0 update.

## License

This project is distributed under the **MIT** license — see [LICENSE](LICENSE).
