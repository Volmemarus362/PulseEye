# PulseEye 4.0.7 — Ember-редизайн и исправления по аудиту

*English summary is at the end of this file.*

PulseEye 4.0.7 — крупное обновление оформления и надёжности: центр управления и виджеты получили новый облик Ember, кулер ГП перерисован по форме R1, а по итогам аудита исправлены жизненный цикл окна настроек, протокол помощника вентиляторов, восстановление лимита мощности ГП, брандмауэр и упаковка. Сборка по-прежнему без подписи кода.

## Что изменилось

- **Ember-редизайн центра управления и виджетов.** Новый центр управления в оформлении Ember (тёплый янтарь на графите): шапка с живыми показателями, боковая навигация и страницы «Обзор», «Графики», «Процессы», «Сессии», «Вентиляторы», «Устройства», «Web и профили», «Быстрые», «Настройки». Кулер ГП нарисован заново по форме R1 (7 лопастей, прозрачный фон), в «Обзоре» — три карточки оборудования с графиком-искрой и кулер справа. В настройках у показателей бейджи и стрелки, положение виджета убрано (виджет перетаскивается), мини-полоска панели задач настраивается во вкладке «Web и профили». Выбор стиля центра (6 дизайнов) — в шапке и в настройках; виджеты и мини-полоска поддерживают те же 6 дизайнов. Формат отображения больше не меняет дизайн центра управления.
- **Исправления по аудиту 4.0.7 (code-mentor).**
  - Смена языка пересоздаёт окно настроек, и центр управления теперь открывает актуальное окно.
  - Необработанные исключения при запуске больше не оставляют скрытый процесс с занятым мьютексом.
  - Возврат лимита мощности ГП при выходе дожидается завершения и не обращается к освобождённым профилям.
  - Обновление заряда HID-устройств в интерфейсе выполняется в UI-потоке.
  - В протоколе помощника вентиляторов проверяется команда ответа, отмена запроса корректно отключает клиент, отклонённое приветствие не считается подключением, гонка между Auto и пресетом при опросе устранена; пакеты приветствия и ручные команды больше не теряются при слиянии очереди, приветствие отправляется немедленно.
  - Брандмауэр проверяет правило через PowerShell и `Get-NetFirewallRule` вместо разбора локализованного вывода `netsh`; `HelperClient` перезапускает зависший помощник; снимок Potato применяет фолбэк температуры ГП; в имени приложения FPS отрезается суффикс `: pid`.
  - Упаковка в Windows PowerShell 5.1 больше не падает при отсутствии `tar.exe`.
  - Сообщения об ошибках протокола вентиляторов переведены на все 10 языков.
- **Исправления по аудиту 4.0.6 (вошли в релиз впервые).** Переключатели в центре управления и редакторе профилей реагируют на программный `Toggle` (UI Automation); `IsTrustedLibraryPath` отвергает неполные имена библиотек; смена масштаба виджета сохраняет ручной компактный размер пропорционально; статус локальной веб-панели явно говорит «PIN не нужен, только этот компьютер»; `lossPct` в `/api/snapshot` равен `null` при `pingOk = false`; README (RU/EN/ZH) уточняют, что настройки читаются при старте.
- **Очистка.** Удалены устаревшие скриншоты, старый отчёт аудита и артефакты сборки; локальная сборка кладётся в корень проекта и исключена из Git.

## Проверка

- Функциональные тесты: **976 пройдено, 0 провалено**.
- UpdaterTests в офлайн-режиме (версия 4.0.7) — пройдены.
- Release-сборка без ошибок и предупреждений, установщик Inno Setup собран.
- Релизный workflow на теге `v4.0.7`: сборка, тесты, упаковка и публикация release-артефактов.

## Важно до установки

**Прочитайте [RISKS.md](RISKS.md).** Это бесплатный проект энтузиаста: возможны ошибки датчиков и драйверов; управление вентиляторами меняет реальные обороты и выполняется на ваш риск. Проверяйте SHA-256 файлов из `SHA256SUMS.txt`; не отключайте защиту Windows. Подробности о защите — в [SECURITY.md](SECURITY.md).

Сборка 4.0.7 и более ранние **не подписаны сертификатом кода**, поэтому Windows SmartScreen может один раз предупредить о запуске скачанного EXE. Это предупреждение относится к отсутствию цифровой подписи, а не к обнаружению вредоносной программы. См. [CODE_SIGNING.md](CODE_SIGNING.md).

## Файлы релиза

- `PulseEye-Setup-4.0.7.exe` — установщик для Windows 10/11 x64 (рекомендуется; для повышенного помощника выберите установку для всех пользователей в `Program Files`).
- `PulseEye-4.0.7-win-x64.zip` — портативная автономная сборка (распаковать всю папку; повышенный помощник датчиков в ней не запускается).
- `SHA256SUMS.txt` — контрольные суммы обоих файлов.

## English summary (4.0.7)

PulseEye 4.0.7 is a major visual and reliability update: the control center and widgets get the new Ember look, the GPU cooler is redrawn in the R1 shape, and an audit fixed the settings-window lifecycle, the fan-helper protocol, GPU power-limit restore, the firewall check and packaging. The build is still unsigned.

- **Ember redesign.** The control center now uses warm amber on graphite: a header with live readings, side navigation, and the Overview, Charts, Processes, Sessions, Fans, Devices, Web & profiles, Quick and Settings pages. The GPU cooler is redrawn in the R1 shape (7 blades, transparent background); the Overview shows three equipment cards with sparklines and the cooler on the right. In Settings metric rows have badges and arrows, the widget position option is gone (the widget is dragged), and taskbar mini-strip settings live in the Web & profiles tab. The center style (6 designs) is chosen in the header and in Settings; widgets and the mini-strip support the same 6 designs. The display format no longer changes the control-center design.
- **4.0.7 audit fixes.** Switching the language rebuilds the settings window and the Control Center opens the current one; unhandled startup exceptions no longer leave a hidden process holding the mutex; restoring the GPU power limit on exit is awaited and no longer touches disposed profiles; HID battery updates are marshaled to the UI thread. The fan-helper protocol validates the response command, cancellation disconnects the client, a rejected hello is not treated as connected, and the Auto/preset poll race is fixed; handshake and manual packets are no longer lost when the queue is merged, and the handshake is sent immediately. The firewall rule is checked through PowerShell and `Get-NetFirewallRule` instead of parsing localized `netsh` output; `HelperClient` restarts a hung helper; the Potato snapshot applies the GPU temperature fallback; FPS app names drop the `: pid` suffix. Packaging in Windows PowerShell 5.1 no longer fails when `tar.exe` is missing. Fan protocol error messages are translated into all 10 languages.
- **4.0.6 audit fixes (first shipped in this release).** Switches in the control center and the profile editor respond to programmatic Toggle (UI Automation); `IsTrustedLibraryPath` rejects partial library names; changing the widget scale keeps a manual compact size proportionally; the local web-panel status now says "PIN not needed, this computer only"; `lossPct` in `/api/snapshot` is `null` when `pingOk = false`; the READMEs (RU/EN/ZH) note that settings are read at startup.
- **Cleanup.** Old screenshots, the outdated audit report and build artifacts are removed; the local build now lands in the project root and is ignored by Git.

## Verification

- Functional tests: **976 passed, 0 failed**.
- UpdaterTests in offline mode (version 4.0.7) — passed.
- Release build with no errors or warnings, Inno Setup installer built.
- Release workflow on tag `v4.0.7`: build, tests, packaging and publishing the release assets.

## Important before installing

**Read [RISKS.md](RISKS.md).** This is a free enthusiast project: sensor and driver errors are possible; fan control changes real RPM and is at your own risk. Verify the SHA-256 of the files against `SHA256SUMS.txt`; do not disable Windows security. See [SECURITY.md](SECURITY.md) for details.

Build 4.0.7 and earlier are **not code-signed**, so Windows SmartScreen may warn once when launching the downloaded EXE. That warning is about the missing digital signature, not a malware detection. See [CODE_SIGNING.md](CODE_SIGNING.md).

## Release files

- `PulseEye-Setup-4.0.7.exe` — installer for Windows 10/11 x64 (recommended; choose the all-users installation into `Program Files` for the elevated helper).
- `PulseEye-4.0.7-win-x64.zip` — portable self-contained build (extract the whole folder; the elevated sensor helper does not run in it).
- `SHA256SUMS.txt` — checksums of both files.
