# PulseEye — important before installing

> English version. Русская версия: [RISKS.md](RISKS.md)

**Read before launching. PulseEye is a free enthusiast project, not certified medical, industrial, or corporate software. The author provides no guarantee of suitability for a specific task.**

PulseEye is a local application with elevated privileges: for some sensors, FPS, fan control, and Power Limit, a separate helper and driver are used. Feedback and bugs are a normal part of development; back up important data and do not use PulseEye as the only means of monitoring critical equipment.

## What can go wrong

- **Sensors and drivers.** Temperatures, voltages, and fan speeds depend on the motherboard, BIOS, and driver version. Incorrect readings are possible; rely on multiple sources and on the PC's behavior. PawnIO/WinRing0-like drivers and PresentMon may conflict with the anti-cheat of some games. There are no compatibility guarantees; update PawnIO manually.
- **Fan control.** Manual mode, curves, maximum speeds, and profiles change actual cooling. Noise, overheating, instability, mechanical wear, and equipment damage are possible, especially in case of a firmware/controller error or simultaneous operation with MSI Afterburner, FanControl, and similar tools. Do not disable the emergency return to Auto. The user bears the risk. The section is not intended for laptops and exotic controllers without verification.
- **Power Limit and profiles.** Lowering or raising the limit and changing the power scheme affect performance, heat, and stability. After a failure, check the settings in NVIDIA App/BIOS.
- **Web panel.** It is local unencrypted HTTP. Enable LAN access only on a trusted private network and with a PIN. Do not share the PIN with others; the firewall rule is created only for private networks and the local subnet.
- **Third-party components.** The package includes LibreHardwareMonitor, PresentMon, PawnIO, and other libraries with their own licenses and risks; see `THIRD-PARTY-NOTICES.md`.
- **Updates.** The script/button can only check for a new version and open the releases page. There is no automatic installation. Download releases only from the official repository.
- **Privacy.** PulseEye contains no ads or telemetry. Settings, reports, and session history are stored locally, but screenshots/CSV may contain process and device names — check them before sharing.

## Digital signature

The current build may not have a paid commercial signature, so Windows SmartScreen may show "Unknown publisher". Do not disable Windows protection or add random certificates to the trusted store. Verify SHA-256 against the attached `SHA256SUMS.txt`. A free trusted signature is possible through SignPath Foundation for a public OSS project after review and approval — the application requires action by the account owner. Instructions: `CODE_SIGNING.md`.

By using fan control, overclocking, power profiles, and network access, you accept these risks.
