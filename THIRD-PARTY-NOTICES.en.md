# PulseEye Third-Party Components

> English version. Русская версия: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)

PulseEye is an independent program; the projects listed below are used as separate components and do not claim to endorse PulseEye.

| Component | Purpose | License / source |
|---|---|---|
| .NET 10 Runtime, WPF, Windows Desktop Runtime | Application platform; included in the self-contained build | MIT, © .NET Foundation and Contributors — https://github.com/dotnet/runtime |
| LibreHardwareMonitorLib 0.9.6 | Reading temperature and power sensors through the helper | MPL-2.0 — https://github.com/LibreHardwareMonitor/LibreHardwareMonitor |
| System.Diagnostics.PerformanceCounter 9.0.0 | Windows performance counters | MIT — https://github.com/dotnet/runtime |
| System.Management 10.0.2 | WMI queries about memory modules and drives | MIT — https://github.com/dotnet/runtime |
| HidSharp 2.6.4 | Access to HID devices, dependency of LibreHardwareMonitor | Apache-2.0 — https://www.zer7.com/software/hidsharp |
| BlackSharp.Core 1.0.7, DiskInfoToolkit 1.1.2, RAMSPDToolkit-NDD 1.4.2 | Drive and memory information, dependencies of LibreHardwareMonitor | MPL-2.0 — https://github.com/Blacktempel |
| Mono.Posix.NETStandard 1.0.0 | Dependency of LibreHardwareMonitor | MIT — https://github.com/mono/mono |
| System.IO.Ports, System.CodeDom, System.Threading.AccessControl 10.x | Dependencies of LibreHardwareMonitor and WMI | MIT — https://github.com/dotnet/runtime |
| PresentMon 2.6.1 | FPS measurement via ETW | MIT, © Intel Corporation — https://github.com/GameTechDev/PresentMon |
| PawnIO 2.2.0 | Sensor access driver, required by LibreHardwareMonitor | GPL-2.0, © namazso — https://github.com/namazso/PawnIO , https://pawnio.eu/ |

## Files in Resources

- `Resources/PresentMon.exe` — unmodified official PresentMon executable. License text: `Resources/PresentMon-LICENSE.txt`.
- `Resources/PawnIO_setup.exe` — unmodified official PawnIO 2.2.0 installer. License text and notice: `Resources/PawnIO-LICENSE.txt`, `Resources/PawnIO-NOTICE.txt`.
- The digital signatures of both files can be verified with the `Get-AuthenticodeSignature` command. The PulseEye archive and installer that contain them are verified against the release's `SHA256SUMS.txt`.

The source code of third-party projects is distributed by their authors under their own terms; the links point to the official repositories. PulseEye does not modify the listed binary files.
