# Аудит PulseEye / SysPulse 4.0.2

Дата: 2026-12-28. Репозиторий: `E:\DSH\SysPulse`, HEAD `8989532` ("Pin Scoop and winget manifests to published 4.0.2 checksums"), релиз v4.0.2.
Формат: read-only аудит, файлы не изменялись. Сведения собраны статическим чтением кода (автор + три субагента: безопасность помощника, состояние/профили, панель/обновление/релиз), ключевые находки перепроверены по исходникам.

## Ограничения

- .NET SDK на машине нет (только runtime), поэтому сборка из исходников не выполнялась; тесты запускались из готовых бинарей `tests/FeatureTests` и могут отставать от исходников.
- Результат тестов: **775 passed, 1 failed** («write completes»). Провал с высокой вероятностью артефакт песочницы: проба named pipe из shell дала `UnauthorizedAccessException: Отказано в доступе по данному пути`. В RELEASE_NOTES.md 4.0.2 заявлено 776/0.
- Отдельно: `WirelessBatteryService.WriteWithTimeout` (Services/WirelessBatteryService.cs:1813-1826) не проверяет `lpNumberOfBytesWritten` при синхронном успехе `WriteFile` — стоит поправить для надёжности.
- Пункт «Гонка UI ↔ поток таймера на `_settings`» требует воспроизведения.
- Какие IOCTL/модули PawnIO доступны непривилегированному процессу — не проверялось.

## Сводка

| Критичность | Кол-во |
|---|---|
| Критические | 0 |
| Высокие | 4 |
| Средние | 9 |
| Низкие | 8 |

Критических pre-auth RCE не найдено.

---

## Высокие (4)

### 1. Сбой чтения настроек затирает профиль дефолтами
- `Services/SettingsService.cs:184-195`: если ни один `settings.json` не прочитан, `LoadFrom` возвращает `Defaults()` и ставит `_unreadPath`.
- `App.xaml.cs:769` (`ExitApplication`) сохраняет безусловно; `App.xaml.cs:787-819` (`SaveSoon`, дебаунс 250 мс) — по любому изменению.
- `Services/SettingsService.cs:365-397` (`TrySaveTo`): бэкап `.bad-<ts>`, затем `File.Move(..., overwrite:true)`.
- Кратковременная блокировка файла дольше ретраев `ReadWithRetry` (100–400 мс, `Services/SettingsService.cs:292-299`) или битый JSON → язык, профили игр, скрытые метрики и настройки истории перезаписаны дефолтами.
- **Фикс:** при `_unreadPath != null` блокировать автосохранение до решения пользователя (или сохранять в новый файл, не поверх).

### 2. Журнал схемы питания удаляется даже при неудачном восстановлении
- `Services/GameProfileService.cs:116-127`: `finally { Forget(); }` удаляет `power-plan.restore`, даже если `SetActiveScheme` вернул `false` или файл невалиден.
- То же при сбое restore в `SwitchPowerPlanLocked`: `Services/GameProfileService.cs:505`, `:533`.
- Пользователь навсегда остаётся на игровой схеме (Ultimate/High Performance), повторов восстановления нет.
- **Фикс:** удалять журнал только при подтверждённом восстановлении; повторять попытку на следующем старте; невалидный файл терять с явной диагностикой.

### 3. DLL-хайджекинг `nvml.dll` в повышенном помощнике
- `Services/NvmlSensor.cs:863-874`: кандидаты `System32\nvml.dll`, затем голое `"nvml.dll"`; загрузка — `Services/NvmlSensor.cs:602` (`NativeLibrary.Load`).
- Используется из `Services/Fans/FanHelperHost.cs:68`, `:371`, `:382` (gpu_power_limit / gpu_fan).
- На машинах без NVIDIA-драйвера (AMD/Intel) `System32\nvml.dll` нет → LoadLibrary ищет в каталоге приложения/PATH. Локальный пользователь может подложить DLL (каталог приложения или PATH через HKCU\Environment) и получить код под admin при смене лимита/кулера в UI или игровым профилем (`App.xaml.cs:442-445`).
- **Фикс:** только доверенные пути (`System32\DriverStore`, `System32`) с проверкой `TrustedPath`, запрет голых имён.

### 4. Повышенный помощник запускает соседние EXE без `TrustedPath`-проверки
- `Services/HelperClient.cs:104-127`: runas-ветка `Process.Start` без `TrustedPath.IsProgramTamperProof`.
- `Services/SensorsHost.cs:192-210`: `Resources\PawnIO_setup.exe -install -silent` из `AppContext.BaseDirectory` под admin.
- `Services/FpsTracker.cs:208`: `PresentMon.exe` из `AppContext.BaseDirectory`.
- В scheduled-task-ветке проверка есть: `Services/ScheduledTaskHelper.cs:134-140`, `:269-272`, `:51-66`; в UAC-ветке — нет.
- Портативная копия в пользовательском каталоге → любой локальный пользователь подкладывает `PresentMon.exe` / `PawnIO_setup.exe` и получает исполнение кода от admin после автоматического UAC-запроса PulseEye.
- **Фикс:** применять `TrustedPath.IsProgramTamperProof` перед каждым запуском/загрузкой из каталога приложения.

---

## Средние (9)

### 5. Pipe помощник→UI доступен `Authenticated Users` и не аутентифицирует сервер
- `Services/SensorsHost.cs:148-173`: `NamedPipeServerStreamAcl` с SDDL `D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GRGW;;;AU)`, имя `PulseEye.Sensors.Helper.v1` (`Services/HelperProtocol.cs:144`) без префикса `Local\`.
- `AU` = любой аутентифицированный локальный пользователь: читает телеметрию (путь активного приложения `FpsAppPath`, инвентарь железа), может занять единственный экземпляр — UI перестаёт получать данные.
- Клиент не проверяет сервер: `Services/HelperClient.cs:141-145` (подложный pipe → поддельные датчики).
- **Фикс:** DACL только SYSTEM/Admin/текущий пользователь по SID, аутентификация сервера (секрет из admin-only файла / проверка владельца pipe).

### 6. Fan/GPU-каналы авторизуют клиента только по пути образа
- `Services/Fans/FanHelperHost.cs:582-597`: `IsOwnClient` сверяет `GetImagePath` клиента (стр. ~646-658: `GetNamedPipeClientProcessId` + `QueryFullProcessImageName`) с `Environment.ProcessPath` помощника; SID/уровень целостности/PID не проверяются.
- DACL стр. 603-622 даёт текущему пользователю ReadWrite (в повышенном: ReadWrite|Synchronize, стр. 620-622).
- Тот же пользователь может запустить тот же `PulseEye.exe` (свой `%LOCALAPPDATA%`-профиль / инъекция) и через повышенный помощник слать `gpu_fan` / `gpu_power_limit`; клиент не проверяет сервер: `Services/Fans/FanControlClient.cs:41-53`.
- **Фикс:** проверять SID клиента и целостность/подпись, ограничить права pipe, аутентификация сервера.

### 7. TOCTOU при обновлении
- `Services/UpdateService.cs:275-277`: установщик качается в `%TEMP%\PulseEye\Updates` (доступный пользователю каталог).
- `Services/UpdateService.cs:323-332`: SHA-256 проверяется, затем `File.Move`.
- `Services/UpdateService.cs:347-388`: PowerShell через `-EncodedCommand` запускает установщик позже (после закрытия PulseEye) без повторной проверки хэша.
- Окно подмены между проверкой и запуском; влияние — админ-код, если установщик поднимает права без явного UAC (проверить манифест).
- **Фикс:** хранить установщик в каталоге с ACL только admin/SYSTEM, перепроверять хэш непосредственно перед запуском.

### 8. Вечный кэш классификации игр
- `Services/GameSessionDetector.cs:112-147`: `Cache.GetOrAdd(name, key => ...)` зависит от того, запущен ли процесс и на переднем ли плане (`IsForegroundFullscreen`), проверки пути; `ClearCache()` вызывается только тестами.
- Игра с нестандартным exe, впервые попавшая в `IsGameSessionApp` без процесса/фуллскрина (`Services/SessionAnalyzer.cs:340, 380, 417`), остаётся `false` до конца жизни процесса — сессии не пишутся; обратная ситуация — закрытая игра навсегда «игра».
- **Фикс:** TTL / перепроверка при появлении процесса и переходе в полноэкранный режим.

### 9. Синхронный helper-IPC под lock супервизора — фриз UI при выходе
- `Services/GpuFanSupervisor.cs:129`, `:182`, `:198`, `:225`, `:264`, `:309`, `:349-357`: `lock (_sync)` держится во время `_send`.
- `_send` = `MonitorService.SendGpuHelperCommand` (`Services/MonitorService.cs:54`, `:117-136`): `ConnectAsync(800ms)` + `SendAsync(1500ms)` синхронно через `GetAwaiter().GetResult()`.
- `Close()` (`Services/GpuFanSupervisor.cs:180-190`) вызывается с UI-потока в `MonitorService.Dispose` (`App.xaml.cs:778`) и в обработчике необработанных исключений (`App.xaml.cs:83`) — ждёт lock за идущим `Step`/heartbeat и сам может сделать до двух вызовов (до ~2.3 с каждый).
- **Фикс:** таймауты/асинхронность, не держать lock на время IPC, `Close` без ожидания под lock.

### 10. Тяжёлое перечисление процессов каждый тик и блокирующий старт
- `Services/MonitorService.cs:158-174`, `:338` → `Services/ProcessSampler.cs:290`, `:488-491`, `:550-558`: каждый тик (минимум 250 мс) `NtQuerySystemInformation` по всем процессам, 5 новых коллекций + объект `ProcessUsage` на процесс; PDH-массив раз в 2 с. На 200–400 процессах — заметный CPU/Gen0-мусор на слабых машинах (PotatoMode отключает: `Services/MonitorService.cs:163-169`).
- `Services/MonitorService.cs:57-65`: `Start` синхронно на UI-потоке делает `Thread.Sleep(MinSampleMs+20)` и полный `BuildSnapshot()`.
- **Фикс:** старт в фоне / показ окна после первого снимка, переиспользование буферов, адаптивный интервал.

### 11. Гонка UI ↔ поток таймера на `_settings` (требует воспроизведения)
- `App.xaml.cs:787-819`: `SaveSettingsPreservingPreGameState` на UI-потоке временно подменяет `_settings.ClickThrough/Compact/WindowLeft/WindowTop`, вызывает `_store.Save` (сериализация+диск; `_store.Save` меняет `SavedAtUtc` — `Services/SettingsService.cs:344`), затем возвращает значения.
- Параллельно поток таймера в `OnMonitorUpdated` вызывает `_profiles.Evaluate(s, _settings)` (`App.xaml.cs:398`), который при переходе профиля читает `Compact`/`ClickThrough` (`Services/GameProfileService.cs:439, 450`) и может зафиксировать временные значения как «доигровые».
- **Фикс:** не мутировать общий объект, передавать снимок/копию.

### 12. Молчаливая установка kernel-драйвера PawnIO
- `Services/SensorsHost.cs:182-247`: если нет ключа `HKLM\SYSTEM\CurrentControlSet\Services\PawnIO`, запускается `Resources\PawnIO_setup.exe -install -silent` под admin (таймаут 120 с), проверяется только наличие ключа реестра. Нет явного согласия и проверки подписи/хэша.
- Доступ через LHM `Computer` (`Services/SensorsHost.cs:354-362`); какие IOCTL/модули PawnIO доступны непривилегированному процессу — не проверялось.
- **Фикс:** явное согласие пользователя, проверка подписи/хэша файла, отказ при несоответствии.

### 13. CI/релиз без пинов
- `.github/workflows/ci.yml`, `.github/workflows/release.yml`: `actions/checkout@v4`, `actions/setup-dotnet@v4` — теги, не SHA; `choco install innosetup` без версии/контрольной суммы.
- **Фикс:** пиннить actions по SHA, версию/сумму choco, рассмотреть `packages.lock.json`.

---

## Низкие (8)

- `App.xaml.cs:13-14`, `:67-77`: `--exit` и `ShowSettings` используют именованные события `Local\PulseEye.Exit`+suffix и `Local\PulseEye.ShowSettings` без DACL — любой процесс того же пользователя останавливает приложение/помощник.
- `App.xaml.cs:116-125`: `--enable-autostart` включает автозапуск HKCU Run без UI; `Services/HelperClient.cs:102`: `PULSEEYE_HELPER_NOELEVATE` отключает UAC (только в пределах того же пользователя).
- `Services/SettingsService.cs:367`: tmp-файл `settings.json.<PID>.tmp`, нет межпроцессной блокировки; `PULSEEYE_INSTANCE_SUFFIX` позволяет два инстанса → потерянные обновления, расхождение Roaming/LocalAppData.
- `App.xaml.cs:758-763`: fire-and-forget восстановления лимита ГП: `ContinueWith(t => { if (t.Result.Ok) ... })` — на faulted-задаче `t.Result` бросит `AggregateException` (unobserved), подтверждение журнала не выполнится; при таймауте (`_monitor.Dispose()` 5 с, `App.xaml.cs:778`) восстановление переносится на следующий запуск через `gpu-power-limit.restore` (`Services/GameProfileService.cs:245-257`).
- Блокировки старта на UI-потоке: `ReadWithRetry` 100+200+300+400 мс (`Services/SettingsService.cs:292-299`); `Thread.Sleep` + `BuildSnapshot()` (`Services/MonitorService.cs:57-65`).
- `Services/GameProfileService.cs:143-157`: `IsFullscreenForeground` делает `Process.GetProcessById` на каждый вызов, раз в тик до 4 с (пока generic-профиль не подтверждён), исключения проглатываются.
- `Services/SettingsService.cs:354-355`, `:384`: каждый Save на UI-потоке пишет диагностику со стеком (`StackSummary`/`Fingerprint`) и копирует предыдущий файл в `settings.prev.json`; при дебаунсе 250 мс — лишний I/O.
- Токен доступа веб-панели передаётся в query-параметре URL — попадает в историю браузера и логи; лучше заголовок/cookie/фрагмент.

### Информационно
Локальные `dist/PulseEye-4.0.2-win-x64.zip` и `dist/PulseEye-Setup-4.0.2.exe` отличаются по SHA-256 от опубликованных ассетов GitHub-релиза v4.0.2, но манифесты scoop/winget совпадают с `digest` опубликованных ассетов (проверено через GitHub API: release id 500102356; zip 6821e79d…, setup 4fe3d42e…, SHA256SUMS.txt 37490282…). Подмены нет, но сборка не воспроизводима побайтно; `dist` в `.gitignore`.

---

## Что проверено и в порядке

- **Помощник:** `Services/TrustedPath.cs:40-108` (владелец Admin/SYSTEM/TI, отказ при праве записи, reparse point, рекурсия); `Services/ScheduledTaskHelper.cs:142-163` (строгий разбор XML, ровно одно `Exec`, аргумент `--helper`, путь под Program Files), `:231-260` (`RunElevatedCommand` проверяет `IsElevated` и SID), `:35` schtasks по абсолютному `SystemDirectory`, `ArgumentList`; `Services/Fans/FanProtocol.cs:111-397` (allowlist полей/команд, отказ при дублях/лишних/неверных типах, percent 0..100, watts 0..2000, проверка charset, лимиты длины/глубины, строгий UTF-8); `Services/NvmlSensor.cs:375-376`, `:492-500` (clamp); `Services/LanFirewallService.cs` (netsh из `SystemDirectory`, `ArgumentList`); нет `Process.Start` со склейкой пользовательских данных; журнал помощника в admin-only `%ProgramData%\PulseEye` (`Services/SensorsHost.cs:36-46`).
- **Веб-панель:** `Services/WebPanelServer.cs:680-997` — `textContent`/`createElement` вместо `innerHTML` (DOM-XSS нет), проверки `Host`/`Origin`, PIN с антибрутфорсом (10 попыток / 5 мин, `:31-35`), лимиты заголовков/кадров/клиентов, строгий JSON.
- **Данные:** `HistoryJournal` под lock (лимит 250k сэмплов, CSV), `SnapshotRecorder`, `AlertService` (гистерезис под lock); `SettingsService`: выбор свежего профиля по `SavedAtUtc` (не mtime), частичный разбор JSON с дропом только битых полей (`:305-329`), атомарная замена через tmp + `File.Move`, миграция из `%APPDATA%\SysPulse` без удаления.
- **Профили:** применение идемпотентно (`SameTargets`, `GameProfileService.cs:296-300`), журнал схемы питания пишется ДО переключения (`:520-521`), restore только если активна применённая схема (`:507`), восстановление лимита ГП сохраняет журнал при сбое; `GpuFanSupervisor` heartbeat/lease/восстановление кулера; `MonitorService` single-flight Tick (`:160`), StepFan (`:139-148`), сериализация команд (`:97-109`); `ProcessSampler` освобождает буфер/PDH в Dispose; `AutoStartService`/`ShortcutService` освобождают COM; `FpsTracker` защищён от гонок при перезапуске PresentMon.
- **Установщик/релиз:** `installer/PulseEye.iss` — `PrivilegesRequired=lowest`, admin-задача удаляется через `schtasks /Delete /F` при обычной установке, автозапуск при обновлении не сбрасывается (удаление HKCU Run по `IsOurPath`); `RELEASE_NOTES.md` 4.0.2 подтверждает исправление сброса настроек при выходе из Windows.

---

## Приоритет исправлений

1. **Самые дешёвые и болезненные:** п. 1 и 2 (потеря настроек / залипание схемы питания) — несколько строк в `SettingsService.cs` и `GameProfileService.cs`.
2. **Затем п. 3 и 4** (хайджекинг `nvml.dll` и запуск подложных exe из elevated-помощника) — единая проверка `TrustedPath` перед всеми загрузками/запусками.
3. **После них п. 5–7** (границы IPC и обновления).
4. Остальное — устойчивость и производительность.
