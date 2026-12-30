# PulseEye

> ⚠️ **[重要：风险、限制与数字签名](RISKS.en.md)** —— 安装前请先阅读。这是一个爱好者项目：传感器和驱动的读数可能有误，控制风扇会改变真实的散热状态。

[Русский](README.md) · [English](README.en.md) · [简体中文](README.zh.md)

**面向 Windows 的系统监控、无需向游戏注入 DLL 的游戏叠加层、Web SensorPanel 与统一控制中心。** 桌面上的精美小部件、任务栏迷你条，或通过二维码在手机屏幕上查看：NVIDIA + AMD + Intel 显卡、处理器、内存、磁盘、网络/Ping、PresentMon 2.x（FPS、1%/0.1% low、帧时间、GPU/CPU 瓶颈）、自动卡顿分析、两局会话 A/B 对比、无线外设电量（Attack Shark X11/X6 通过 2.4 GHz 接收器的 HID 报告、Logitech、Razer、SteelSeries、Corsair、DualSense、Xbox、蓝牙）、可视化风扇曲线、GPU 功耗限制以及按游戏自动切换的配置。全部在本地运行，无广告、无遥测。

> **反作弊提示：** PulseEye 不向游戏注入 DLL。FPS 与帧时间来自 Windows ETW 事件（通过 Intel PresentMon 2.x），传感器通过已签名的 PawnIO 驱动读取，而不是 WinRing0。这可以降低冲突风险，但不能保证兼容：每个反作弊系统会自行决定屏蔽哪些驱动。随附 PawnIO 2.2.0；如果系统中已安装更旧的版本，PulseEye 不会自动升级，请手动更新。

![PulseEye — 横向 Horizon 视图，显示 HID 鼠标电量](docs/screenshots/widget-horizon.png)

各版本的详细变更见 [CHANGELOG.en.md](CHANGELOG.en.md)，当前版本的发布说明见 [RELEASE_NOTES.md](RELEASE_NOTES.md)。

## 功能

- **16 项指标：** 显卡负载与温度、GPU Hot Spot、显存、显卡功耗、处理器负载、处理器温度、各核心负载、内存、内存速度、当前游戏 FPS、SSD 温度与活动、主板温度、网络速率、Ping 与丢包。可按需开启或隐藏；指标顺序会按硬件自动分组，组内可用箭头排序。
- **纵向卡片与横向模拟仪表盘。** 两种格式各有专属设计：纵向为 Graphite、Obsidian、Neon、Paper、Midnight 与 Ember；横向为 Horizon、Obsidian、Ember、Graphite、Neon 与 Midnight。
- **真正的自适应布局。** 小部件会按照实际窗口尺寸重新排布：列、仪表与网格填满可用空间，而不是在空白中央显示缩小后的画面。可拖动任意边、角或右下角的握柄。
- **紧凑条。** 窗口变窄时仍保留 FPS、处理器与显卡负载及温度、HID 电量和时钟；空间不足时优先收起多余的 HID 设备、图标和文字，核心指标不会消失。宽度为 400–660 DIP（不显示电量时最小 320），高度为 40–60 DIP。电量按钮可开关 HID 电量显示。缺少温度传感器时显示破折号而不是「0°」。
- **Windows 任务栏迷你条。** 四种样式：Aurora（渐变）、「经典」（图标与数字）、「单色」（单色）、「带曲线」（处理器/显卡迷你图表）。处理器、显卡、内存、网络、Ping、FPS 可分别开关。迷你条会避开 Windows 11 居中的应用按钮组，空间不足时降低高度而不是遮挡应用按钮。设置位置：「控制中心 → Web / 配置 → 任务栏、网络与免 UAC 启动」。
- **隐藏舌片** 40×26 DIP，可完全折叠小部件，并可沿任意已连接显示器的上边缘拖动。
- **始终置顶与鼠标穿透。** 小部件保持可见且不拦截鼠标；按 `Ctrl+Alt+L` 退出穿透模式。
- **背景透明度、刷新率 250 ms / 500 ms / 1 s / 2 s、缩放 60–200%**，支持选择磁盘以及 10 种界面语言。
- **设置立即生效并自动保存。** 可靠的 Windows 登录自启动，可从设置或托盘菜单创建桌面快捷方式。
- **「土豆模式」：** 小部件标题栏按钮和「快速设置」开关。只保留 FPS 与处理器/显卡负载和温度，并停止对内存、磁盘、网络和进程的轮询；关闭后恢复原有指标配置。
- **游戏会话、FPS 与 Stutter Autopsy 卡顿分析。** PresentMon 2.x 通过 ETW 提供 FPS、1% / 0.1% low、帧时间与 GPU Busy，并给出「受限于处理器还是显卡」的实时结论。会话中只记录游戏：工具、浏览器和启动器不会生成记录。每局结束后 PulseEye 会分析卡顿原因（显存不足、降频、Chrome/Defender 等后台进程），支持两局「前后」对比，并导出 Markdown 或 JSON 报告。最近 20 份报告保存在本地。不需要跟踪的游戏或程序可在「会话」页取消跟踪。
- **无需 G HUB / Synapse / iCUE 的无线外设电量：** **Logitech HID++ 2.0**（Unifying、Logi Bolt、Lightspeed）、**Razer**（30 多款型号）、**SteelSeries**、**Corsair**、**Sony DualSense / DualShock 4**、**Xbox（XInput）**、蓝牙，以及 **Attack Shark X11/X6**（2.4 GHz 接收器 `1D57:FA60` 与有线模式 `1D57:FA55`）。PulseEye 不会修改设备设置。
- **风扇、功耗限制与按游戏配置。** NVIDIA 风扇曲线可用鼠标编辑，温度来源可选（`GPU`、`Hotspot`、`CPU`、`Max(CPU, GPU)`），模式包括「自动」「静音」「游戏」「最大」「手动 %」；过热、NVML 出错或程序退出时会把控制权还给固件。显卡功耗限制一键切换（65% / 80% / 100% / 110%）。修改需要管理员权限，因此由助手执行命令。LibreHardwareMonitor 支持的 USB 控制器（如 NZXT Grid 和 Kraken）会通过助手显示；不支持 Corsair 控制器。按游戏配置可以把小部件折叠、开启鼠标穿透、切换风扇模式和 NVIDIA 功耗限制、选择 Windows 电源计划，并在退出后恢复原值。
- **通过二维码访问的 Web SensorPanel 与透明 OBS Browser Source（默认关闭）：** 本地 HTTP + WebSocket 服务器，供旧手机、平板、机箱内小屏、OBS（`/obs`）、脚本（`/api/snapshot`）和实时数据（`/ws`）使用。最初仅本机可访问：`127.0.0.1:9845`。Wi-Fi/LAN 访问需单独开启并要求 PIN：PIN 已包含在二维码中，也可在页面输入。首次登录后浏览器会收到 HttpOnly cookie `pe_token` 并跳转到不含 PIN 的地址，因此 PIN 不会留在地址栏；脚本仍可通过 `?token=PIN` 或 `X-PulseEye-Token` 请求头传入。连接不加密，请仅在可信网络中开启局域网访问。
- **通知**会提示外设电量低、显卡/处理器/SSD 过热以及显卡风扇在负载下停转，可选择声音提示。全部在「控制中心 → Web / 配置」中设置。
- **10 种界面语言：** Русский、English、简体中文、Español、Português、Deutsch、Français、日本語、한국어、Türkçe —— 在「设置」或控制中心标题栏即时切换。
- **免 UAC 启动助手（可选）：** 在「控制中心 → Web / 配置」中启用 Windows 计划任务。只有为所有用户安装（即位于 `Program Files`）时才可用 —— 安装程序会提供该选项。当前用户安装和便携版有意不提供该功能：位于用户可写目录中的文件可能被替换后以提升的权限运行。

> 控制风扇会改变真实转速。请勿关闭自动回退，也不要同时运行 MSI Afterburner/FanControl 对同一风扇进行手动控制。

## PulseEye 控制中心

可从设置、托盘菜单或再次运行 `PulseEye.exe` 打开控制中心。顶部导航采用统一的深色风格，所有页面均在本地运行。

- **系统概览。** 显卡负载与温度、显存、功耗、核心频率、风扇转速与 PWM、驱动、降频迹象以及 slowdown/shutdown 阈值。**NVML 会自动重连：** 重装驱动后无需重启，PulseEye 会发现设备消失、释放旧的 NVML 会话，并按 1→2→4→8→16→30 秒的间隔重试初始化。成功后指标与显卡名称会自动恢复，无需手动重启。
- **图表与历史。** 最多 720 分钟的内存历史（默认 30，可在快速设置中修改），时间窗口 1 分钟至 2 小时，可选择曲线（处理器、显卡、内存、FPS 等）并导出原始 CSV。历史记录不写入磁盘，退出时清空。
- **进程列表。** 最多 20 个进程（可设置），可按处理器、内存或显卡负载排序，实时刷新。PulseEye 只读取进程指标，不会结束进程。
- **游戏会话。** 根据当前 FPS 应用自动识别游戏：时长、平均与最低 FPS、1% low、最差帧、显卡最高温度、降频事件和卡顿分析。报告可导出为 Markdown 或 JSON；最近 20 份保存在本地 `session-reports.json`。
- **风扇。** 页面显示可用风扇、PWM 范围、当前转速和驱动策略、曲线与模式。**模式和曲线通过 NVML 作用于 NVIDIA 显卡风扇。主板、处理器和控制器风扇只有在 LibreHardwareMonitor 找到对应控制接口时才可修改；在按下「应用」之前，PulseEye 不会改动它们。** 控制风扇会改变真实转速 —— 请勿关闭自动回退。
- **HID 电量。** 支持鼠标、键盘、耳机与手柄的剩余电量、设备类型和状态（电池供电、充电中、已充满）；后台 HID 页面不会阻塞设备。
- **Web / 配置。** Web 面板、PIN、端口、局域网访问、二维码、游戏配置、通知、任务栏迷你条以及免 UAC 启动助手。
- **快速与完整设置。** 指标顺序与可见性、语言、格式与设计、主题、缩放、透明度、快捷键、托盘、刷新率和通知阈值。

> 处理器、主板和 SSD 温度、GPU Hot Spot 与 FPS 需要正在运行的传感器助手（UAC）。没有助手时，概览会显示「不可用」或「需要助手」，其余功能照常工作。

## 截图

截图中的所有数据均为演示数据：硬件、磁盘、进程、外设与游戏会话均为虚构，并非从用户电脑采集。

![PulseEye 控制中心 — 系统概览](docs/screenshots/overview.png)

![游戏会话 — 卡顿分析与会话 A/B 对比](docs/screenshots/sessions.png)

![PulseEye 控制中心 —— 标签页切换](docs/screenshots/control-center-tabs.gif)

![PulseEye 小部件实时视图](docs/screenshots/widget-live.gif)

截图中的界面为俄语；PulseEye 支持 10 种界面语言。

| 图表与历史 | 风扇 |
|---|---|
| ![图表](docs/screenshots/charts.png) | ![风扇](docs/screenshots/fans.png) |

| HID 电量 | 快速设置 |
|---|---|
| ![电量](docs/screenshots/batteries.png) | ![快速设置](docs/screenshots/quick-settings.png) |

| 进程 | Web / 配置 |
|---|---|
| ![进程](docs/screenshots/processes.png) | ![Web / 配置](docs/screenshots/web-profiles.png) |

带时钟的紧凑条：宽版 660×60，最小 400×40（不显示电量时最小 320×40）—— 品牌名最先隐藏，指标与时间保留：

![紧凑条 660×60](docs/screenshots/compact-wide.png)
![紧凑条 400×40](docs/screenshots/compact-narrow.png)

| 横向 Horizon | 纵向 Graphite |
|---|---|
| ![Horizon](docs/screenshots/widget-horizontal.png) | ![Graphite](docs/screenshots/widget-vertical.png) |

| 紧凑条 | 设置 |
|---|---|
| ![紧凑条](docs/screenshots/widget-compact.png) | ![设置](docs/screenshots/settings.png) |

## 下载与运行

推荐使用安装程序：

1. 从仓库的 **Releases** 页面下载 `PulseEye-Setup-<version>.exe`（见 [最新版本](https://github.com/Volmemarus362/PulseEye/releases/latest)）。
2. 用同一版本的 `SHA256SUMS.txt` 校验文件的 SHA-256（文件中包含两行：安装程序与便携压缩包）。
3. 运行安装程序并选择安装范围。「仅为我安装」安装到 `%LOCALAPPDATA%\Programs\PulseEye`，无需管理员权限；「为所有用户安装」安装到 `Program Files`，会弹出 UAC，且只有该方式支持免 UAC 启动助手。桌面快捷方式和自启动为可选项。
4. 可通过「设置 → 应用」或开始菜单中的「卸载 PulseEye」快捷方式卸载。`%APPDATA%\PulseEye` 中的用户设置不会被删除。

便携版：下载 `PulseEye-<version>-win-x64.zip`，核对哈希后**完整解压整个目录**（例如 `C:\Apps\PulseEye`）。无需安装：这是面向 64 位 Windows 10/11 的自包含构建，内置 .NET 和所需组件。手动更新时先关闭程序再替换文件：设置与会话报告单独保存在 `%APPDATA%\PulseEye`。

```powershell
# 以 4.0.6 为例 —— 请替换为实际下载的版本
Get-FileHash .\PulseEye-Setup-4.0.6.exe -Algorithm SHA256
Get-FileHash .\PulseEye-4.0.6-win-x64.zip -Algorithm SHA256
```

**代码签名：** PulseEye 使用 SignPath Foundation 为发布版本进行代码签名——该基金会为开源项目提供免费的 Authenticode 签名。项目获批后，发布的 `PulseEye.exe` 和安装程序将通过 SignPath 签名；4.0.6 及更早版本未签名。参见 [CODE_SIGNING.en.md](CODE_SIGNING.en.md)。

### 首次启动与 Windows 警告

4.0.6 及更早版本的构建**没有代码签名**，因此 Windows SmartScreen 可能在首次运行下载的 EXE 时发出一次警告。该警告针对缺少数字签名，并不代表检测到恶意软件。

- 请确认文件来自官方 Releases 页面，且 SHA-256 与 `SHA256SUMS.txt` 一致。
- 安装程序没有付费数字签名，SmartScreen 可能显示「未知发布者」警告。便携压缩包可在解压前移除网络标记：**压缩包属性 → 解除锁定 → 确定**，或执行 `Unblock-File .\PulseEye-<version>-win-x64.zip`。
- 若警告已在启动时出现：**更多信息 → 仍要运行**（或在「Windows 安全」窗口中允许运行）。首次允许运行后，PulseEye 会移除自身 EXE/DLL 上的网络标记，之后不再对它们提示。

只有使用代码签名（Authenticode）并积累 Microsoft 信誉，才能彻底消除新用户的首次警告；参见 [SECURITY.en.md](SECURITY.en.md) 与 [CODE_SIGNING.en.md](CODE_SIGNING.en.md)。

### 传感器助手

处理器负载、各核心图表、内存、磁盘信息、SSD 活动以及 NVIDIA 指标（含功耗）无需管理员权限。处理器、主板和磁盘温度、GPU Hot Spot、FPS 以及完整的 AMD/Intel 指标需要助手。

在「为所有用户安装」（位于 `Program Files`）的情况下，开启需要助手的传感器后启动 PulseEye 时，Windows 会显示 UAC —— 请点击**「是」**。助手以同一个 `PulseEye.exe --helper` 运行，不安装服务。传感器通过官方 PawnIO 驱动访问。若驱动缺失，可在助手设置中勾选「安装 PawnIO 驱动以获取 CPU 和主板温度」并确认问题：只有在明确同意并确认 UAC 后，助手才会运行随附的官方安装程序 `Resources\PawnIO_setup.exe`（启动前会校验安装程序的 SHA-256 和签名）。默认不安装。可在 Windows「已安装的应用」中卸载驱动。FPS 由官方 PresentMon 通过 ETW 测量。可在设置中手动停止或启动助手。如果拒绝 UAC，卡片会显示「需要助手」，其余功能继续工作。在「仅为我安装」和便携版中不会启动提权助手：需要助手的指标保持不可用，并提示为所有用户安装到 `Program Files`。

## 指标

| 指标 | 显示内容 | 来源 |
|---|---|---|
| 显卡负载 | 图形处理器占用率 | NVIDIA NVML；AMD/Intel — Windows 计数器或 LibreHardwareMonitor + 助手 |
| 显卡温度 | 显卡核心温度 | NVIDIA NVML；AMD/Intel — LibreHardwareMonitor + 助手 |
| GPU Hot Spot | 芯片最热点温度 | LibreHardwareMonitor + 助手 |
| 显存 | 已用 / 总显存 | NVIDIA NVML；AMD/Intel — Windows 计数器或 LibreHardwareMonitor + 助手 |
| 显卡功耗 | 显卡功耗，瓦 | NVIDIA NVML；AMD/Intel — LibreHardwareMonitor + 助手 |
| 处理器负载 | 总占用 + 曲线 | Windows 计数器 |
| 处理器温度 | 封装温度，备用值取各核心最大值 | LibreHardwareMonitor + 助手 |
| 各核心负载 | 线程迷你图表 | Windows 计数器 |
| 内存 | 已用 / 总量、填充条 | Windows API |
| 内存速度 | 频率、条数、容量、通道 | WMI |
| 游戏 FPS | 当前应用的帧率、名称与图标 | PresentMon + 助手 |
| SSD 温度 | 所选硬盘温度 | LibreHardwareMonitor + 助手 |
| SSD 活动 | 所选物理硬盘活动度，% | Windows 计数器 |
| 主板温度 | SuperIO 传感器 | LibreHardwareMonitor + 助手 |
| 网络 | 接收与发送速率，Mbit/s | 网络适配器计数器 |
| Ping | 延迟、抖动与丢包 | ICMP，默认关闭 |

传感器不可用时显示「—」「无传感器」或「需要助手」。NVIDIA 需要安装驱动。AMD 与 Intel 在无助手的条件下提供名称、负载与显存；温度、Hot Spot、功耗、风扇转速和频率需要助手。风扇控制与功耗限制仅支持 NVIDIA。

## 操作

| 操作 | 方法 |
|---|---|
| 移动小部件 | 拖动空白区域 |
| 调整大小 | 拖动任意边、角或右下角握柄 |
| 整体缩放 | 设置中的滑块，或在小部件上 `Ctrl + 鼠标滚轮` |
| 折叠为紧凑条 | 标题栏箭头按钮，或设置/托盘菜单项 |
| 完全隐藏 | 标题栏方形按钮；点击舌片或托盘菜单项恢复 |
| 鼠标穿透 | `Ctrl+Alt+L`；再次按下或用托盘菜单恢复正常模式 |
| 折叠 / 展开紧凑条 | `Ctrl+Alt+H` 或标题栏箭头按钮 |
| 设置 | `Ctrl+Alt+S`、再次运行 EXE 或托盘菜单 |
| 控制中心：概览、图表、进程、报告 | 托盘菜单 →「控制中心…」；也可从设置重新打开 |
| 托盘菜单 | 右键点击托盘中的 PulseEye 图标或小部件 |

操作立即生效并自动保存。切换格式后小部件会在当前显示器上居中。快捷键在「控制中心 → 快速」中修改。

## 设置与数据存储

设置文件：`%APPDATA%\PulseEye\settings.json`（原子写入）。若该目录不可用，则使用 `%LOCALAPPDATA%\PulseEye\settings.json` 或程序旁的 `data\settings.json`。如果启动时无法读取文件，自动保存在重启前会被暂停，控制中心会显示警告、`settings.json.bad-<日期-时间>` 备份路径以及「覆盖保存（带备份）」按钮。设置只在程序启动时读取；在界面中修改会立即生效。若在 PulseEye 运行时手动编辑该文件，改动要等程序重启后才会应用（并且在界面中下一次保存时可能覆盖手动修改，因此请在关闭程序后再编辑文件）。

保存内容：窗口位置与尺寸、格式、各格式的设计、紧凑条尺寸、指标顺序与可见性、所选磁盘、语言、透明度、刷新率、始终置顶、鼠标穿透、舌片状态与坐标、自启动、时钟显示、全局快捷键、托盘图标模式、历史长度、进程行数、风扇模式与阈值、Web 面板与 PIN、游戏配置、通知阈值、风扇曲线、Ping、任务栏迷你条设置，以及取消跟踪的游戏列表。旧版本的设置会自动读取，缺少的字段使用安全的默认值。游戏会话报告保存在同一数据目录的 `session-reports.json`。

- **自启动：** 主要方式是在 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 中写入带 `--autostart` 参数的 `PulseEye` 值；若策略禁止写入注册表，则改为创建「启动」文件夹中的快捷方式。结果会被验证并显示在设置中，诊断信息写入 `%LOCALAPPDATA%\PulseEye\autostart.log`。
- **桌面快捷方式：** 设置中行为区域底部的「创建桌面快捷方式」按钮或托盘菜单项。创建带程序图标的 `PulseEye.lnk`，不会修改设置。详见 [PRIVACY.en.md](PRIVACY.en.md)。

## 从源码构建

要求：Windows 10/11 x64 与 [.NET SDK 9](https://dotnet.microsoft.com/download/dotnet/9.0)。

```powershell
git clone https://github.com/Volmemarus362/PulseEye.git PulseEye
cd PulseEye
dotnet build .\PulseEye.csproj -c Release
dotnet run --project .\PulseEye.csproj -c Release
```

测试是控制台运行器（不是 `dotnet test`）；详情与要求见 [CONTRIBUTING.md](CONTRIBUTING.md)：

```powershell
dotnet run --project .\tests\UpdaterTests\UpdaterTests.csproj -c Release -- --offline
dotnet run --project .\tests\FeatureTests\FeatureTests.csproj -c Release
```

生成正式版本还需要 [Inno Setup 6](https://jrsoftware.org/isinfo.php)（`ISCC.exe`）。安装程序、便携压缩包与校验和由脚本生成：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\package-release.ps1
```

脚本会把自包含的 `win-x64` 版本发布到 `publish/`，在 `dist/` 生成便携压缩包 `PulseEye-<version>-win-x64.zip` 和安装程序 `PulseEye-Setup-<version>.exe`，并生成 `dist/SHA256SUMS.txt`。`publish/`、`dist/`、`bin/`、`obj/`、`.uitest/` 不提交到 Git。

第三方组件：.NET、[LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)、[PresentMon](https://github.com/GameTechDev/PresentMon)、[PawnIO](https://github.com/namazso/PawnIO)。完整许可证清单见 [THIRD-PARTY-NOTICES.en.md](THIRD-PARTY-NOTICES.en.md)；PresentMon 与 PawnIO 的许可证文本随附于 `Resources` 目录。

## 文档

- [CHANGELOG.en.md](CHANGELOG.en.md) —— 版本历史。
- [RELEASE_NOTES.md](RELEASE_NOTES.md) —— 当前 GitHub Release 的说明文本。
- [docs/RELEASE_NOTES_TEMPLATE.md](docs/RELEASE_NOTES_TEMPLATE.md) —— 带英文摘要的发布说明模板。
- [scripts/check-distribution-manifests.ps1](scripts/check-distribution-manifests.ps1) —— 按已发布的 `SHA256SUMS.txt` 校验 `winget` 与 `Scoop` 清单。
- [CONTRIBUTING.md](CONTRIBUTING.md) —— 构建、测试、代码风格与 PR 规则。
- [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) —— 行为准则。
- [SECURITY.en.md](SECURITY.en.md) —— 安全模型与漏洞报告。
- [PRIVACY.en.md](PRIVACY.en.md) —— 程序在本地读取和保存的内容。
- [RISKS.en.md](RISKS.en.md) —— 风险与限制。
- [THIRD-PARTY-NOTICES.en.md](THIRD-PARTY-NOTICES.en.md) —— 第三方组件与许可证。
- [CODE_SIGNING.en.md](CODE_SIGNING.en.md) 与 [docs/SIGNING_AND_DISTRIBUTION.en.md](docs/SIGNING_AND_DISTRIBUTION.en.md) —— 代码签名、`winget` 与 `Scoop`。
- [docs/audits/2026-12-28-audit.md](docs/audits/2026-12-28-audit.md) —— 独立审计与修复状态。

英文文档即上述 `.en.md` 文件；俄文原件位于同一目录。

## 贡献者

- [Volmemarus362](https://github.com/Volmemarus362) —— 作者与维护者。
- [Vorand3Dart](https://github.com/Vorand3Dart) —— 3.0.0 更新。

## 许可证

本项目使用 **MIT** 许可证 —— 见 [LICENSE](LICENSE)。
