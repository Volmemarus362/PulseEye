# PulseEye Privacy Policy

> English version. Русская версия: [PRIVACY.md](PRIVACY.md)

PulseEye is a local computer monitoring program. It has no accounts, ads, analytics, telemetry, cloud sync, or built-in error reporting.

## What data is used

On this computer, the program reads:

- CPU, core, and memory load;
- graphics processor information: NVIDIA via NVML; AMD and Intel via LibreHardwareMonitor and Windows counters;
- RAM frequency and configuration via WMI;
- drive models, letters, and activity;
- when the helper is running — CPU, motherboard, and drive temperatures, graphics card power draw, and FPS;
- the name and icon of the application currently presenting frames to the foreground (for the taskbar mini-strip at the FPS metric).
- in normal mode PulseEye samples processes even when Control Center is closed (names, PIDs, CPU, GPU and memory usage). Local game reports can include background process names, peak CPU usage and counts of overlaps with stutters. Timing alone does not establish a cause. Exported reports can contain this information;
- battery levels of compatible mice, keyboards, headsets, and gamepads. For Razer, Logitech, SteelSeries, and Corsair devices PulseEye sends a service charge request, and for the others it reads HID, XInput, or Windows data. Device settings are not changed;
- NVIDIA NVML parameters: temperature, power draw, clocks, fan speeds, signs of throttling, and available PWM ranges. The "Fans" tab sends the graphics card the fan mode you selected and, at your option, the power limit (Power Limit); on exit or in an emergency, the fan returns to firmware control.

This data is used for display in the widget, the Control Center, local reports, and, if you enabled it, the web panel. The application does not sell or share it with third parties.

## What is stored locally

- `%APPDATA%\PulseEye\settings.json` — selected metrics, appearance, sizes, positions, language, autostart options, game profiles, and other settings. If `%APPDATA%` is not writable, `%LOCALAPPDATA%\PulseEye\settings.json` or the `data` folder next to the program is used. The same file stores the web panel PIN in plain text; remove it before sending the file to anyone.
- `%LOCALAPPDATA%\PulseEye\helper.log` — technical diagnostics of the sensor helper: startup, PawnIO installation, names of discovered sensors, PresentMon errors, and the temperature source. Screen content or typed text is not written to the log.
- `%LOCALAPPDATA%\PulseEye\autostart.log` — diagnostics of creating the autostart entry or shortcut.
- `%LOCALAPPDATA%\PulseEye\crash.log` and `crash.log.1` — timestamps and technical text of application errors (up to 256 KB each). It may contain file paths that include the Windows user name. The files are not sent anywhere.
- `%LOCALAPPDATA%\PulseEye\shortcut.log`, `%LOCALAPPDATA%\PulseEye\settings.log`, `%TEMP%\PulseEye-settings.log`, `%TEMP%\PulseEye-helper.log` — diagnostics of the shortcut, settings, and helper. The web panel PIN is not written to these logs.
- `%TEMP%\PulseEye\Updates` — downloaded update installers.
- Task Scheduler task `PulseEyeSensorHelper` — only if you enabled launching the helper without UAC.
- `session-reports.json` in the data directory — up to the last 20 game session reports: game name, time, duration, FPS, aggregated metrics, and names of background processes that loaded the CPU during freezes. The reports are saved automatically. They can be deleted with the "Clear History" button in the Control Center or together with the data directory. Graph history (up to 30 minutes by default) is kept only in RAM and disappears on exit.
- Export of reports `.md`/`.json` and graphs `.csv` is performed only by an explicit button press into a file you choose.
- Autostart entry in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` and/or a shortcut in the Startup folder, if you enabled this feature.
- Desktop shortcut `PulseEye.lnk` — created by the installer or a button and restored on launch if it is missing or points to an old copy.

PulseEye contains no advertising identifiers, API keys, or embedded credentials. The only secret is the random web panel PIN, which is generated on your computer.

In PulseEye 4.0.4 and earlier, the web panel PIN could appear in `settings.log` (settings-save and exit records). If you have shared this log with anyone, change the PIN on the web panel tab in the Control Center.

## Network and third-party components

Sensors are read locally; no internet connection is required for operation. PulseEye accesses the network only in three cases:

- **Update check — only on button press.** The application requests the latest release from GitHub (`api.github.com`) and, after your confirmation, downloads the installer and `SHA256SUMS.txt` to `%TEMP%\PulseEye\Updates`. GitHub sees your IP address and the client name `PulseEye-Updater/1.0` during this.
- **Ping — disabled by default.** Once enabled, an ICMP request is sent every few seconds to `1.1.1.1` (Cloudflare) or to the server you specify; for a server name, a DNS query is performed.
- **Web panel (Web SensorPanel) — disabled by default.** Once enabled, the server is available only on this computer (`127.0.0.1:9845`), and no PIN is required. If local network access is enabled separately, the server accepts connections on all network interfaces and requires a PIN. Data is transmitted over HTTP without encryption: metrics, CPU, GPU, and drive models, the name of the active application or game, the network adapter name, the ping server, and wireless device names and charge. Enable access only on a trusted network.

Communication between the helper and the main window goes through local Windows named pipes and does not leave the computer.

For additional sensors, the package includes the signed third-party components PresentMon and PawnIO; their operation and licenses are described in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). During PawnIO installation, the official driver installer is launched.

## Data removal

Close PulseEye and delete the `%APPDATA%\PulseEye` and `%LOCALAPPDATA%\PulseEye` folders, any shortcut you created manually, and, if desired, the autostart entry. If a registry entry was enabled, it can also be removed in the Startup section of Task Manager. Also delete `%TEMP%\PulseEye`, the `%TEMP%\PulseEye-*.log` files, and, if you enabled it, the `PulseEyeSensorHelper` task in Task Scheduler. PawnIO can be uninstalled through Windows "Installed apps" if needed.
