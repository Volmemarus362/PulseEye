> English version. Русская версия: [CHANGELOG.md](CHANGELOG.md)

# PulseEye Version History

## 4.0.8
- **.NET 10 LTS.** The project targets `net10.0-windows` with SDK 10.0.100 (`global.json`, `rollForward: latestFeature`); `System.Diagnostics.PerformanceCounter` and `System.Management` are updated to 10.0.2; CI and the release workflow use `10.0.x`; `scripts/package-release.ps1` requires SDK 10; docs are updated. The build remains self-contained. `PulseEye.csproj`, `global.json`, `.github/workflows/*`, `scripts/package-release.ps1`, `README*.md`, `PRIVACY*.md`, `THIRD-PARTY-NOTICES*.md`, `CONTRIBUTING.md`, `docs/workflows/signpath-draft.yml`.
- **Session reports (review 01, 02).** When the `.v1.bak` backup cannot be created, v1 reports still load and stay visible; the error reason is shown and saving is blocked until the backup succeeds ("Retry save"). When history is found in several folders, the source choice is asked once and remembered for the same profile and folder set (`ReportSourceChoice`); conflicting files are kept as `.conflict.bak`. `Services/SessionAnalyzer.cs`, `Services/SettingsService.cs`, `Models.cs`, `App.xaml.cs`, `ControlCenterWindow.cs`, `Localization.cs`.
- **GPU power limit (review 04).** Restoring the limit is confirmed by readback; an unconfirmed value triggers up to three retries 5 seconds apart and a forced attempt on exit, with a notification instead of a false "done". Exact restore tracks the device and the milliwatt value (`PowerOrigin`). `Services/GameProfileService.cs`, `Services/GpuFanSupervisor.cs`, `Services/MonitorService.cs`, `App.xaml.cs`, `Localization.cs`.
- **Themes, mini-strip and session comparison (review 11, 13, 16).** Missing CPU/RAM readings show a dash rather than zero. The mini-strip avoids the notification area even when taskbar button bounds are unknown (UI Automation measurement in a helper `powershell.exe`). A/B comparison adds the throttling time share and a causation note. `Themes/*`, `Controls/TaskbarStripWindow.cs`, `Services/SessionAnalyzer.cs`, `ControlCenterWindow.cs`, `Themes/Studio*.cs`, `Themes/TaskbarStripView.cs`.
- **Autostart and installer (review 21, 05).** Autostart toggles as one operation with rollback when saving the profile fails (`Services/AutoStartSwitch.cs`, `Services/AutoStartService.cs`, `App.xaml.cs`); the silent installer passes the choice to the app (`--installer-startup-on/off`) and does not override it; updates keep the installation scope (`installer/PulseEye.iss`, `Services/UpdateService.cs`, `App.xaml.cs`).
- **Widget, mini-strip and updates.** The "Disable widget" button leaves a taskbar mini-strip; syncing the mini-strip with the widget design takes the active theme's palette, background, font and finish while keeping the layout style; the "Install update" button appears again for installed copies and copies unpacked by hand. `Models.cs`, `SettingsWindow.xaml(.cs)`, `ControlCenterWindow.cs`, `Controls/TaskbarStripWindow.cs`, `Themes/*`, `Services/UpdateService.cs`, `Localization.cs`.
- **Web panel and firewall.** An "Allow in firewall" button with a UAC prompt and result messages; the rule respects the active network profile. `Services/LanFirewallService.cs`, `Services/WebPanelServer.cs`, `ControlCenterWindow.cs`, `Localization.cs`.
- **Other.** Process search covers all processes with name and PID tooltip; various Control Center and theme improvements. `ControlCenterWindow.cs`, `Themes/*`, `Localization.cs`.
- **Checks:** 1072/1072 functional tests; UpdaterTests offline (4.0.8) — 21/21; Audit — 294/294; Edge — no failures; Release build on SDK 10.0.405 (2 NU1510 warnings); CI (build, tests, packaging).

## 4.0.7
- **Ember redesign of the control center and widgets.** The control center now uses the Ember look (warm amber on graphite): a new header with live readings, side navigation, and the Overview, Charts, Processes, Sessions, Fans, Devices, Web & profiles, Quick and Settings pages. The GPU cooler is redrawn in the R1 shape (7 blades, transparent background); the Overview shows three equipment cards with sparklines and the cooler on the right. In Settings metric rows have badges and arrows, the widget position option is gone (the widget is dragged), and taskbar mini-strip settings live in the Web & profiles tab. The display format no longer changes the control-center design; the center style (6 designs) is selected in the header and in Settings. Widgets and the mini-strip support the same 6 designs in both formats. `ControlCenterWindow.cs`, `SettingsWindow.xaml`, `SettingsWindow.xaml.cs`, `Controls/EmberVisuals.cs`, `Controls/FanCurveEditor.cs`, `Themes/CenterStyle.cs`, `Themes/ThemeRegistry.cs`, `Themes/StudioCards.cs`, `Themes/StudioChrome.cs`, `Themes/StudioHorizon.cs`, `Themes/BrandMark.cs`, `Themes/HorizonTheme.cs`, `MainWindow.xaml.cs`, `Models.cs`, `App.xaml.cs`, `Localization.cs`, `README.md`, `README.en.md`, `README.zh.md`.
- **4.0.6 audit fixes (first batch).** Switches in the control center and the profile editor respond to programmatic Toggle (UI Automation) via `Checked`/`Unchecked` with an idempotent `get()` guard. `IsTrustedLibraryPath` rejects partial library names regardless of the current directory. Changing the widget scale keeps a manual compact size proportionally (with clamping) instead of resetting it. The READMEs (RU/EN/ZH) now state that settings are read at startup and that a manual `settings.json` edit while the app is running needs a restart. The local web-panel status now explicitly says "PIN not needed, this computer only", with a hint pointing to local network access (all 10 translations). `lossPct` in `/api/snapshot` is now `null` when `pingOk = false`, and the panel handles that. `ControlCenterWindow.cs`, `Controls/GameProfilesEditor.cs`, `Services/NvmlSensor.cs`, `Services/WebPanelServer.cs`, `Models.cs`, `MainWindow.xaml.cs`, `Localization.cs`, `README.md`, `README.en.md`, `README.zh.md`, tests under `tests/FeatureTests/*`.
- **4.0.7 audit fixes (code-mentor).** Switching the language rebuilds the settings window and the Control Center now opens the current window; unhandled exceptions at startup no longer leave a hidden process holding the mutex; restoring the GPU power limit on exit is awaited and no longer touches disposed profiles; HID battery updates are marshaled to the UI thread. The fan helper protocol validates the response command, a cancelled request disconnects the client, a rejected hello is not treated as connected, and the Auto/preset poll race is fixed; handshake and manual packets are no longer lost when the queue is merged, and the handshake is sent immediately. The firewall rule is checked through PowerShell and `Get-NetFirewallRule` instead of parsing localized `netsh` output; `HelperClient` restarts a hung helper; the Potato snapshot applies the GPU temperature fallback; FPS app names drop the `: pid` suffix. Packaging in Windows PowerShell 5.1 no longer fails when `tar.exe` is missing. Localizations are extended (10 languages). `App.xaml.cs`, `ControlCenterWindow.cs`, `MainWindow.xaml.cs`, `Localization.cs`, `Services/Fans/*`, `Services/FpsTracker.cs`, `Services/GpuControlModels.cs`, `Services/GpuFanSupervisor.cs`, `Services/HelperClient.cs`, `Services/LanFirewallService.cs`, `Services/MonitorService.cs`, `Services/NvmlSensor.cs`, `Services/SensorsHost.cs`, `scripts/package-release.ps1`.
- **Cleanup and build.** Old screenshots, the outdated audit report and build artifacts are removed; the local build now lands in the project root and is ignored by Git.
- **Checks:** 976/976 functional tests; UpdaterTests offline (4.0.7); Release build with no warnings or errors; Inno Setup installer; CI (build, tests, packaging).

## 4.0.6
- **UI/UX fixes from the 4.0.4 review (findings 1–14).** The Overview and Fans pages now distinguish a confirmed `0 RPM` from a missing tachometer: the large value is one line (`58% · 1740 RPM` or `58% · —`), with the explanation in the tooltip and bottom line. The fan-control risk warning is shown once, in the pinned card with the "Back to auto" button. A displayed web-panel PIN and QR code are hidden when the access state or PIN changes, and the status and `ok` flags reflect the actual state. Session comparison A → B is allowed only for two sessions of the same game, and an empty report list shows a clear message. The chart height is increased, keyboard focus between tabs is fixed, and redundant `return` statements in the comparison update are removed. Keyboard editing of the fan curve is moved into the testable `ApplyKey`. Long process names no longer break the row, the "potato" mode text depends on the actual state, all 10 localizations are updated, and the BOM is removed from `Services/MonitorService.cs`. `ControlCenterWindow.cs`, `Controls/FanCurveEditor.cs`, `Services/SessionAnalyzer.cs`, `Services/WebPanelServer.cs`, `Services/MonitorService.cs`, `Models.cs`, `Localization.cs`.
- **Documentation.** Screenshots and GIFs in `docs/screenshots` are redrawn with demo data, and the READMEs (RU/EN/ZH) note that; the previous images are removed from Git history. `README.md`, `README.en.md`, `README.zh.md`, `docs/screenshots`.
- **Checks:** 963/963 functional tests (including the new `Review405Tests` and `UiReview405Tests`); UpdaterTests offline (4.0.6); Release build and Inno Setup installer; CI on PR #13 and #14 passed.

## 4.0.5
- **Fixes from the external 4.0.4 review: fans and GPU power limit.** Potato-mode ticks pass the real NVML temperature to the fan supervisor again (A1). The first manual fan command validates temperature and NVML availability before writing and returns to Auto when refused (A2); both NVML commands check that the return-to-Auto path exists before writing (A10). Potato snapshots keep the original GPU power limit (A3). Missing fan channels are not treated as returned to Auto and are retried after reappearing and after a scan error (A8). `Services/GpuFanSupervisor.cs`, `Services/GpuControlModels.cs`, `Services/MonitorService.cs`, `Services/NvmlSensor.cs`, `Services/Fans/FanHardwareController.cs`.
- **Game profiles and recovery journal.** Manual UI changes are reported to the profile only after a successful command, and an unconfirmed GPU limit is confirmed by the next actual reading (A5). A failed journal write stops power-plan and limit changes (A6); journal cleanup and restore results are checked and logged. After an observation gap the profile restarts its entry delay (A7). `Services/GameProfileService.cs`, `Services/MonitorService.cs`, `ControlCenterWindow.cs`, `App.xaml.cs`, `Services/SettingsService.cs`.
- **Diagnostics and privacy.** The web panel PIN no longer appears in the settings fingerprint or the exit log (A4), and the bug report template asks only for sanitized log lines instead of the whole file; `PRIVACY.md` and `PRIVACY.en.md` updated. Isolated instances (`PULSEEYE_DATA_DIR`) write diagnostics to their own directory (A12).
- **Infrastructure.** Zone.Identifier is removed only from `PulseEye.exe`/`PulseEye.dll` (A9); `global.json` pins SDK 9.0.321 and CI and the release print the SDK version (A11).
- **Checks:** 888/888 functional tests; UpdaterTests offline (4.0.5); Release build and Inno Setup installer; CI on the PR passed.

## 4.0.4
- **Installer in the PulseEye style.** The Inno Setup wizard now uses the `modern dynamic` theme with PulseEye artwork (`wizard-large.png`, `wizard-small.png`). The welcome page and the install-mode dialog explain the choice: an all-users install into `Program Files` requires administrator rights, and only such an installation can run the elevated helper (CPU, motherboard and SSD temperatures, FPS, fan and GPU power-limit control); the "Just me" mode runs without elevation, where these features are unavailable. Files: `installer/PulseEye.iss`, `installer/wizard-large.png`, `installer/wizard-small.png`.
- **PawnIO driver only with explicit consent.** The silent automatic driver installation is disabled: `PawnIoInstallAllowed = false` by default. It can be enabled with the "Install the PawnIO driver for CPU and motherboard temperatures" checkbox in the helper settings plus a confirmation; only after consent and the UAC confirmation does the helper run the bundled `Resources\PawnIO_setup.exe` with the `--install-pawnio` argument, and only when the driver is missing. Before launch it verifies the SHA-256 (pinned in `Services/PawnIoTrust.cs`) and the Authenticode signature with the pinned signer certificate `CN=namazso.eu`. Changes in `Services/PawnIoTrust.cs`, `Services/HelperProtocol.cs`, `Services/HelperClient.cs`, `Services/SensorsHost.cs`, `Models.cs`, `SettingsWindow.xaml(.cs)`, `App.xaml.cs`, `Localization.cs`.
- **Exit during initialization.** `MonitorService` keeps the background start task, and `StopPolling`/`Dispose` wait for it to finish (up to 8 s), so closing the app right after launch can no longer dispose sensors in the middle of the first sample. `Services/MonitorService.cs`.
- **Web panel documentation.** `SECURITY.md`, `SECURITY.en.md` and the READMEs (RU/EN/ZH) now describe the HttpOnly `pe_token` cookie: after the first login the browser is redirected to a URL without the PIN, while `?token=` and `X-PulseEye-Token` remain for scripts and the API.
- **Checks:** 837/837 functional tests; UpdaterTests offline (4.0.4); Release build and Inno Setup installer; installer pages checked manually.

## 4.0.3
- **Settings with an unreadable profile.** If `settings.json` could not be read at startup, autosave is blocked until restart: changes do not overwrite the file either when parameters are changed or when closing and ending the Windows session. The Control Center shows a warning with the path to the `settings.json.bad-<date-time>` copy, and the file can only be replaced manually with the "Save over (with backup)" button; a backup copy of the previous file is created before overwriting. Fixes in `Services/SettingsService.cs`, `ControlCenterWindow.cs` and `App.xaml.cs`.
- **Power plan journal.** `power-plan.restore` is deleted only after the original plan is confirmed restored. If restoration fails, the journal is kept and the attempt is repeated on the next start; if the user changed the plan themselves, the journal is no longer applied. A corrupt journal file is deleted with an entry in the log. Fixes in `Services/GameProfileService.cs` (`PowerPlanJournal.RecoverAfterCrash`, `SwitchPowerPlanLocked`).
- **Protection of the elevated helper.** Launching the helper (UAC and Scheduled Task), as well as `PresentMon.exe` and `PawnIO_setup.exe`, is allowed only from a protected installation in `Program Files` / `ProgramData` with an administrative owner (the path, folder, nested `.exe/.dll/.json/.config`, NTFS permissions are checked). A copy in the user directory and the portable build work without elevation, and CPU/board sensors, FPS, cooler and GPU power limit are unavailable with a clear message. The NVML library is loaded only from `System32`/`DriverStore` (`TrustedPath.cs`, `NvmlSensor.cs`, `SensorsHost.cs`, `FpsTracker.cs`, `ScheduledTaskHelper.cs`). `SECURITY.md` updated.
- **Local helper channels.** `Authenticated Users` access removed from the DACL, the interactive user of the session added; the client verifies the server (the same `PulseEye.exe`, elevated on a normal launch), the helper verifies the client (the same executable, your SID or the interactive user); fan and power-limit commands are accepted only with the session secret. Channels respect `PULSEEYE_INSTANCE_SUFFIX` (`Services/PipePeer.cs`, `HelperClient.cs`, `SensorsHost.cs`, `FanHelperHost.cs`, `FanControlClient.cs`, `FanProtocol.cs`, `HelperProtocol.cs`).
- **Updates without a race.** Before launch, the installer is checked against SHA-256 once more with the file held open for reading (`Services/UpdateService.cs`).
- **Checks:** 823/823 functional tests; UpdaterTests offline (4.0.3); Release build and Inno Setup installer; live check of the elevated helper from `Program Files` and refusal for a copy in the user folder.

## 4.0.2
- **Settings are not reset when the Windows session ends.** On Windows shutdown or restart, the session-ending signal was also received by the background sensor helper (`PulseEye.exe --helper`), which does not read settings (`_settings` is the factory `AppSettings`). WPF called `OnSessionEnding` → `ExitApplication` → `SettingsService.Save(_settings)`, and the helper overwrote the user profile with the factory one (Graphite, mini-strip and ping off) — sometimes after the main process had already saved. Now service launches (`_settingsLoaded == false`) do not save settings and only exit; the main instance keeps saving the profile on exit as before. Profile diagnostics added in `LocalAppData\PulseEye\settings.log` and a copy of the previous file `settings.prev.json`. Reproduced and confirmed on a real Windows reboot.
- **Checks:** 776/776 functional tests; UpdaterTests offline (4.0.2); Release build and Inno Setup installer.

## 4.0.1
- **Update check works under the GitHub API rate limit.** If the Releases API returned 403/429 with an exhausted limit (60 requests per hour per IP) or another error, `UpdateService.CheckAsync` automatically reads the `releases.atom` feed — a regular GitHub web request without API limits — parses it and builds links to the installer and `SHA256SUMS.txt` on the official release page; SHA-256 verification on download is unchanged. No tokens or sign-in needed.
- **Checks:** 776/776 functional tests; UpdaterTests offline (4.0.1), 11 new Atom feed checks (new version, tag, installer and checksum links, identical tag, broken XML, foreign link, feed without a tag) and a live check of the fallback path with the API unavailable; Release build and Inno Setup installer.
## 4.0.0
- **Bug fixes for settings saving after Windows startup.** The profile is chosen by the last-save stamp `SavedAtUtc` (fallback — file modification time); the selected profile is pinned in `%APPDATA%\PulseEye`, and saves go into it. Autostart does not disappear after a reboot: the `Run` entry is deleted only on explicit disabling (included in 3.1.7).
- **Updated visuals.** Vector "Amber Pulse" emblem (blue card, white eye, amber ECG) in the header of all themes, the compact strip and the taskbar mini-strip, as well as in the exe/installer/tray/shortcuts icon; the emblem palette adapts to the theme (Obsidian, Ember, Paper and others).
- **Header and compact strip.** The caption under the name no longer overlaps the clock and HID charge line; in a narrow window it smoothly shrinks to the design name with a hotkey tooltip. The compact strip got a battery button (enables and disables HID charge display): without battery the minimum is 320 DIP, with it — 400 DIP. The strip buttons are a bit smaller, free space is distributed between metrics.
- **Taskbar mini-strip** accounts for the centered group of Windows 11 app buttons: when space is short, the height is reduced (down to 24 DIP), rather than overlapping app buttons or the tray.
- **Internal.** On first launch, data from previous versions is picked up automatically, old files remain as backup; UI texts and documentation updated.
- **Checks:** 642 passed, 0 failed (the check for deleting the old autostart entry in HKCU\Run is skipped in the development sandbox and runs on CI and for a regular user); UpdaterTests offline (4.0.0), Release build, Inno Setup installer, check on an isolated profile.
- **Not fixed:** overlap of tray tabs by the taskbar mini-strip — behavior of 3.1.6/3.1.7.
## 3.1.7
- **Autostart no longer disappears after a Windows reboot.** If the app was launched by Windows with `--autostart` or the settings file has not been created yet, autostart state is taken from the system and saved; before, the default `AutoStart=false` was taken as the user's choice and the `HKCU\...\Run` entry was deleted. Now the entry is deleted only on explicit disabling (existing `settings.json` with `AutoStart=false` and manual launch). If the settings file is corrupt or unreadable, the autostart entry is not changed.
- **Settings are saved to the profile they were loaded from.** `SettingsService.Save` first writes to the loaded profile directory (`%APPDATA%\PulseEye`, `%LOCALAPPDATA%\PulseEye` or the portable `data` next to the exe / `PULSEEYE_DATA_DIR`), and only then tries fallbacks — the installed and portable copies no longer diverge across directories when saving.
- **Checks:** 632/632 functional tests, including checks for autostart logic (`StartupAutoStart`) and loading/saving between two profiles; reproduction of autostart scenarios on an isolated profile with spoofed Run/Startup; Release build, UpdaterTests (version 3.1.7), Inno Setup installer.

## 3.1.6
- **Only games remain in game sessions.** The filter checks the executable name and path: AmneziaVPN, Argus, HWiNFO, browsers, messengers, launchers, VPN clients and system utilities no longer create entries even if launched from a folder named Games. Old "noisy" reports are hidden from the list. 28 filter checks added, including games from Steam/Games and refusal for AmneziaVPN/Argus/browsers.
- **Compact widget strip — the same look, the core does not disappear.** FPS, CPU and GPU load and temperatures, HID charge and clock remain when the window is narrowed; when space is short, additional HID devices, icons/captions and scale collapse, but not the main metrics. Minimum width of the compact strip in Studio themes is 480 DIP. An unavailable temperature sensor is shown as a dash, not "0°".
- **Clock and HID charge — in the header of both widget views.** In the expanded window, under the title there is a second line with HID charge and clock; in the compact strip clock and charge stay in place. Both elements can be disabled with checkboxes in settings; header height is accounted for when calculating the window size.
- **PID — the last column of the processes table.** Order: Process → CPU → Memory → GPU → VRAM → PID; sorting by CPU/memory/GPU is preserved.
- **Four taskbar mini-strip styles.** Aurora — glass gradient with two-line metrics; "Classic" — a colored line with separators; "Mono" — strict monochrome; "With graphs" — mini CPU and GPU charts next to the numbers.
- **Mini-strip metric selection.** Checkboxes CPU, GPU, Memory, Network, Ping, FPS — any can be disabled, even all. Default: CPU, GPU, Memory, Network and FPS. Style and set are in the "Web / Profiles" tab → "Taskbar, network and launch without UAC", applied immediately and saved to `settings.json` (`TaskbarStripStyle`, `TaskbarStripMetrics`).
- **Disabling tracking of games and apps.** On the "Sessions" tab, the "Session tracking…" button opens the list of recorded games and ignored apps. A marked game is removed from history (in memory and on disk), its active session ends, new sessions are not recorded; unchecking returns tracking. The line "Not tracked: …" is shown under the header.
- **Larger and centered logo in the expanded header** — up to 46 px at normal scale: the space was freed by the moved-out clock and charge line. The "Session tracking" dialog has a dark title bar like the rest of the interface.
- **Checks:** 627/627 functional tests, including 28 session filter checks, 12 tracking-disable checks, renders of the compact strip (12 themes × widths 480–660) for the presence of FPS, load and CPU/GPU temperatures and 240 renders of the taskbar mini-strip (4 languages × 4 styles × 5 metric sets × 3 heights) without overlaps and text overflow; Release build, UpdaterTests (version 3.1.6), local publish and live check of an isolated profile.
- **Not part of 3.1.6:** overlap of tray tabs by the taskbar mini-strip — the strip behavior itself (docking to the left of the tray) was not changed.

## 3.1.5 — release candidate (local, unpublished)
- **Fan curve changes when a mode is selected.** "Quiet" and "Game" show and apply the same curve (previously the preview and the control diverged). "Max" is a straight 100%, "Manual" is a horizontal line at the selected slider and updates as it moves. Only "Custom curve" is editable with the mouse; presets, manual mode and "Auto" show a preview and clicks on the graph do not change their points.
- **"Return to auto" resets the curve.** The button returns the firmware mode, restores the original five-point template (35/25, 50/42, 65/64, 75/84, 83/100) and saves the reset, so the previous custom curve will not resurface on the next launch or when switching to "Custom curve".
- **Curve checks:** tests added for preview/control consistency for quiet/game/manual/max/custom, linear interpolation, reset and safe fallback. Total 559/559 functional tests; all mode tooltips translated into 10 languages.


- **Compact strip keeps HID charge and all three buttons.** Emergency disabling of the battery indicator and FPS removed. When width is short, only additional temperatures to the right of the load are hidden first, then the whole group shrinks smoothly. The "Control Center", minimize/expand and hide buttons remain in their area and do not overlap.
- **Mouse charge has priority.** If several HID devices are connected, the mouse is always shown; keyboard, headphones and gamepad are added while they fit and replace each other in turn. This works both in the compact strip and in the normal window header.
- **Arrow direction is now clear.** In a normally expanded window the arrow points up — collapse into the strip; in the compact strip the arrow points down — expand back into a window. The center button and hiding into the tab are checked in expanded mode.
- **Checks:** 552/552 functional tests, UpdaterTests, rendering of 5 palettes at widths 340–660 DIP and heights 40–60 DIP, manual run of collapsing/expanding, opening the center and hiding/returning from the tab.
## 3.1.4

- **Narrow compact strip no longer overlaps the Control Center button.** If all slots do not fit even at the minimum scale, the HID charge indicator gives way first; at extreme narrowing, GPU and CPU remain. Buttons always remain in their area.

## 3.1.3

- **The widget no longer overlaps the taskbar.** After launch, dragging and resizing, the window returns to the monitor work area (without the reserved taskbar). The compact strip placed at the bottom edge automatically rises above the taskbar and does not cover pinned icons and the notification area.

## 3.1.2

- **Attack Shark X11 / X6 (2.4 GHz dongle and wired):** charge is determined from the manufacturer's standard event HID reports `03 55 40|41 <state> <percent>`. The background listener does not send commands to the device, does not interfere with the mouse and keeps the last reliable value when the mouse sleeps. The device is shown separately with a mouse icon, percentage and charging indicator.
- **Compact strip:** added a "Control Center" button (four-tile icon) right in the header — between the HID charge and the expand button. The strip still fits FPS, GPU, CPU and charge at the minimum size 340×40.
- Tests: 552 feature checks (including parsing of all Attack Shark charge states and rejection of invalid reports), UpdaterTests, visual check of the compact strip at widths 340–660 DIP.

## 3.1.1

- Fixed overlaps in the widget header when the window is narrowed and a single PulseEye brand name across all themes.
- Control Center "Aurora": extra borders and nested settings panels removed, interface language available in the header.
- The process limit up to 20 moved to the "Processes" tab; HID batteries are shown as separate devices with icons.
- Risk warnings, security policy and preparation for free code signing updated.

## 3.1.0

- **"Aurora" in Control Center:** deep dark background, turquoise and purple accents, soft metric cards and light typography.
- **Potato mode:** a compact lightweight set — only FPS, load and CPU/GPU temperature; no polling of disks, memory, network and processes. Enabled by a button in the widget header or in "Quick settings".
- **Clean game session reports:** HAPP, Razer App Engine/Synapse/Central and other service apps no longer create false game sessions; old noisy records are hidden.
- **Web panel for phone:** an inbound TCP connection rule for the PulseEye process is added to Windows Firewall (one-time UAC prompt), the address and PIN are shown in the Web section.
- **Independent metric layout:** arrows reorder cards freely; metrics can be moved one at a time.
- **Header button captions:** control of the center, compact strip, potato mode and hiding to tray is available from tooltips.

## 3.0.0

- **AMD Radeon and Intel Arc / iGPU:** metrics via LibreHardwareMonitor and the helper; without the helper — name, load and VRAM from Windows counters.
- **PresentMon 2.x:** 1% and 0.1% lows, frame time, GPU Busy, stutter analysis and comparison of two sessions.
- **Batteries** Logitech HID++, Razer, SteelSeries, Corsair, Sony, Xbox and Bluetooth.
- **NVIDIA:** fan curve editor, temperature source selection, Power Limit.
- **Web SensorPanel and OBS overlay,** game profile editor, notifications, network speed and ping, taskbar mini-strip.
- **10 interface languages.** Switching the language immediately redraws the widget, settings and all Control Center tabs.

**Security**

- Web panel, LAN access, ping, notifications and game profiles are disabled by default.
- The web panel listens on `127.0.0.1`; with network access every request requires a PIN, and after 10 wrong attempts the address is blocked for 5 minutes. Connection count and request timeout are limited.
- The Scheduled Task for launching the helper without UAC is allowed only for a copy in `Program Files`, its target is verified before launch. The installer no longer creates the task but offers installation for all users.
- Helper command channels are available only to SYSTEM, administrators and the current user; network access is prohibited.
- Updates are downloaded only from GitHub addresses and verified by SHA-256; the installer is launched without `cmd.exe`.

**Reliability**

- The update no longer re-enables autostart and the shortcut, and on failure reopens the previous version with a message.
- Unhandled errors are written to `%LOCALAPPDATA%\PulseEye\crash.log` (up to 256 KB and one previous copy).
- Widget settings temporarily changed by a game profile do not overwrite the originals. The GPU power limit is restored even when the helper has stopped or PulseEye crashed in the middle of a game.
- If the helper was force-terminated, "Auto" no longer reports success until the fan has actually returned to the firmware.
- CPU and process load is calculated by cycles, like in Task Manager: the previous method understated it several times on some computers.
- Network speed no longer counts the same traffic twice because of VPN and virtual adapters.
- All frames get into the game session report, and a hang or a short window switch does not split the game into several reports. Sessions shorter than 30 seconds are not saved.
- Wireless device charge is requested only from known wireless models; a sleeping or hung device does not delay the others.
- AMD/Intel load and VRAM are read on any Windows locale.
- The mini-strip accounts for screen scaling and taskbar auto-hide; searching for the game icon does not delay sensor updates.

## 2.4.0

- **Inno Setup EXE installer** for Windows 10/11 x64: installation into the user folder, Start menu and desktop shortcuts, optional autostart at Windows sign-in, standard uninstall. The portable ZIP is kept.
- **Update check and installation from the app:** "Quick settings" tab → "PulseEye updates". Checks the latest public GitHub release, downloads the installer with progress, mandatory SHA-256 verification via `SHA256SUMS.txt`, silent installation and app restart.
- **HID batteries with their own identity in the compact strip:** mouse, keyboard, headphones and gamepad each have their own icon, percentage and type caption. Up to three devices at once in the wide strip; in the narrow one — rotation keeping FPS/GPU/CPU readable.
- Tests and CI fixed: the update parser is covered by offline checks; the release workflow builds the installer and ZIP and attaches both files with checksums.

## 2.3.1

- **HID charge is now always in the compact strip** if the "Show HID batteries" toggle is on. Charge takes its place next to FPS, GPU and CPU, instead of appearing only after a strong window stretch. Multiple devices are shown compactly: `95/64/22%`.
- **Empty space filled with metrics.** Up to four blocks (FPS, GPU, CPU, HID) fit smoothly into a width from 340 DIP; when there is room, the clock and name are shown. Text scale adapts rather than being clipped.
- **Metric order arrows work.** The vertical widget groups sensors by hardware (GPU, CPU, RAM, FPS, drives, board), so ↑/↓/⇑/⇓ now move the selected group as a whole. For example, "GPU temperature" ↓ lowers the whole GPU block below the CPU block, and the order is preserved after restart.

## 2.3.0

- Fixed intersections of the clock and HID indicators with the name on the narrow vertical widget; the name is hidden first when space is short. Neon no longer differs from other themes in the spelling of `PulseEye`.
- Built-in settings in the control center are cleared of double frames and an extra header; the duplicate "Clock and appearance" block and the style switch button removed.
- The number of rows in the process top is configurable right on the "Processes" tab (5–20).
- The tray icon became contrasty: an accent colored tile with a dark number instead of a dark square.
- Shortcut creation: native IShellLink, temporary file, Shell.Application and WScript fallback; diagnostics in `shortcut.log`. A desktop write restriction inside the DSH sandbox is not a path calculation error.

## 2.2.0

- **Stability and interface.** Extra style switch button and double header on the built-in settings tab removed. Control center layout became more compact.
- **Clock moved to "Behavior".** The "Show clock in widget header" checkbox is now next to the general display settings; the clock is again visible in the vertical header when there is enough space and does not overlap HID charge.
- **HID batteries became clearer.** The icon depends on the device type (mouse, keyboard, headphones), the normal header shows up to three charges at once, the compact strip shows a summary like `95% · 64% · 22%`. Instead of technical `raw/open`, the state is displayed in words.
- **Fixed the temperature toggle in the compact strip.** The checkbox now actually hides or shows GPU and CPU temperatures.
- **Metrics are automatically grouped:** GPU, CPU, RAM, FPS, drives, motherboard. Arrows change the order within a group.
- **More processes in the top.** The configurable limit is increased to 20, the table can sort all rows by CPU, memory and GPU load without losing rows due to different data sets.
- **Cleaner game sessions and FPS.** The `wallpaper32` desktop, shells and background apps are no longer considered a game and do not spawn empty reports.
- **More reliable autostart and shortcut.** On startup the relevance of the path in autostart and the desktop shortcut is checked; a missing or outdated shortcut is recreated automatically. The "Disabled" mark in Task Manager is removed on explicit enabling of autostart in PulseEye.

## 2.1.0

- **Control center in a single window.** The "Settings" tab is built into the center, dark themes Midnight and Ember added, color and appearance selection.
- **GPU Hot Spot, extended NVML diagnostics,** automatic detection of cooling channels and improved security of fan commands.

## 2.0.0

- **Control center.** A separate dark window with sections: system overview, graphs and history, process top, game sessions, GPU fans, HID batteries, quick settings.
- **Resilience to NVIDIA driver reinstall.** GPU metrics and the card name are restored automatically after a temporary NVML loss: the session is released, re-initialization goes with an exponential pause up to 30 seconds, a successful read brings the interface back without a restart.
- **GPU diagnostics.** Frequency, power draw, VRAM, fan RPM and PWM, driver, throttling indicators and slowdown/shutdown thresholds.
- **GPU fans.** Auto, Quiet, Game, Max and manual percentage via NVML. Stepped curve with hysteresis; on overheating, command error, NVML loss or exit the app returns to Auto. Control only for NVIDIA GPU fans available via NVML.
- **History and export.** Up to 720 minutes in memory, metric and window selection, CSV export. Game session reports with FPS, temperatures, load and throttling events, Markdown/JSON export and storage of the last 20 reports locally.
- **Process top** by CPU/memory/name, **HID batteries** of compatible USB/Bluetooth devices.
- **Global hotkeys:** `Ctrl+Alt+S` — settings, `Ctrl+Alt+L` — click-through, `Ctrl+Alt+H` — compact strip.
- **Tray and clock.** The tray icon can show GPU/CPU temperature or RAM; the header clock is toggled and positioned correctly in vertical and compact view. The narrow compact strip hides the brand name first, keeping FPS/GPU/CPU, clock and buttons without gaps.
- **Security.** The elevated helper channel remains read-only for telemetry; the main process sends cooler control commands directly to NVML.

## 1.4.3

- A release with an explicitly updated version and a rebuilt shortcut. The previous 1.4.2 build from an early archive could remain in the extracted folder; replace it entirely with the 1.4.3 build.
- Shortcut verification and creation are done by the native Windows Shell Link; when direct writing is unavailable, a fallback path is used. After pressing the button the interface shows the actual path of the created shortcut.

## 1.4.2

- Added creation of a `PulseEye` desktop shortcut: a button in settings and a context menu item in the tray. The link points to the current executable and works after an update in the same folder.
- Fixed shortcut saving: instead of the policy-dependent WScript.Shell, the native Windows Shell Link (`IShellLinkW` / `IPersistFile`) is used with safe backup of the ready shortcut. Pressing again updates the existing shortcut.
- Documentation prepared for publication: privacy policy, security policy, list of third-party components, release packaging script and checksums.

## 1.4.1

- Fixed autostart at Windows sign-in: the `HKCU\...\Run` entry is checked, if unavailable a shortcut in the Startup folder is created, errors are shown in settings.
- After the first confirmed launch, the downloaded EXE clears the internet mark Zone.Identifier from its own binaries so the Windows warning does not repeat. This does not cancel code signing requirements.

## 1.4.0

- Completely new adaptive rendering: content reflows to the actual window size, fills it without empty fields and does not turn into a small centered snapshot.
- New compact mode: natural maximum 660×60 DIP, minimum 340×40 DIP, adaptive spacing and closer GPU/CPU metrics; the brand name is hidden first.
- New styling of all themes and settings, sharper typography, updated vertical and horizontal views, support for three languages.
- A 40×26 DIP tab can be dragged between all monitors and snaps to the top edge of the selected screen.

## 1.3.1

- Buttons for quickly moving a metric to the start and end of the list.
- Manual resizing on each side, a tooltip about click-through mode, fixed time overlapping the buttons.
- A reduced movable bookmark instead of a wide tab.

## 1.3.0

- Russian, English and Chinese interface.
- Refresh rate 250/500/1000/2000 ms, disk selection, temperatures in the compact strip.
- The LIVE badge removed, a setting for fully hiding into the tab added.

## 1.2.0–1.2.3

- Horizontal remote control and vertical themes Obsidian, Neon, Paper.
- First compact mode, active app badge near FPS, size and position saving.

## 1.0–1.1

- First release: monitoring of CPU, GPU, RAM, drives and FPS, Graphite and Aurora themes, sensor helper, settings and tray.
