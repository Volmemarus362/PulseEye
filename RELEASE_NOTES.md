# PulseEye 4.0.8 — .NET 10 LTS и исправления по ревью

*English summary is at the end of this file.*

PulseEye 4.0.8 переводит проект на .NET 10 LTS, закрывает восемь пунктов внешнего ревью сборки на .NET 10 и включает накопленные улучшения центра управления, мини-полоски на панели задач и установщика. Сборка по-прежнему без подписи кода.

## Что изменилось

- **.NET 10 LTS.** Проект переведён на `net10.0-windows` и SDK 10.0.100 (`global.json`, `rollForward: latestFeature`), пакеты `System.Diagnostics.PerformanceCounter` и `System.Management` обновлены до 10.0.2, CI и релизный workflow используют `10.0.x`, `scripts/package-release.ps1` требует SDK 10, документация обновлена. Публикация остаётся self-contained: готовый `PulseEye.exe` несёт .NET в себе, поэтому ставить .NET 10 отдельно не нужно.
- **Отчёты сессий (пункты 01 и 02 ревью).**
  - Если резервную копию `.v1.bak` нельзя создать при первом чтении старых отчётов v1, отчёты всё равно загружаются и остаются видны; причина ошибки показывается, а запись на диск блокируется до успешного создания резервной копии (кнопка «Повторить запись»).
  - Если сохранённые сессии нашлись сразу в нескольких каталогах (например, `%APPDATA%\PulseEye` и `data` рядом с программой), PulseEye спрашивает, откуда их открыть, и запоминает выбор для того же профиля и того же набора каталогов — при следующих запусках вопрос не повторяется. Конфликтующие файлы сохраняются как `.conflict.bak`.
- **Лимит мощности GPU (пункт 04).** Возврат лимита после профиля и при выходе подтверждается чтением: если карта не подтвердила значение, PulseEye повторяет возврат (до трёх попыток с интервалом 5 секунд и последняя попытка принудительно при выходе) и показывает понятное уведомление вместо ложного «готово». Точный возврат учитывает устройство и значение в милливаттах, а не только процент.
- **Темы и мини-полоска (пункты 11 и 13).**
  - Отсутствующие показания ЦП и ОЗУ в темах показываются прочерком, а не нулём.
  - Мини-полоска на панели задач больше не перекрывает область уведомлений, даже если границы кнопок панели задач неизвестны: положение измеряется через UI Automation (вспомогательный `powershell.exe`), а при недоступности остаётся прежний расчёт.
- **Сравнение сессий (пункт 16).** В сравнении A/B появилась доля времени троттлинга: строка «троттлинг X% → Y% времени (Z п.п.)» и пояснение, что совпадения по времени не доказывают причину.
- **Автозагрузка и установщик (пункты 21 и 05).**
  - Автозагрузка переключается одной операцией: запись Windows и профиль меняются вместе, при ошибке сохранения профиля запись возвращается к прежнему состоянию.
  - Тихая установка и обновление больше не меняют выбор автозагрузки пользователя: установщик передаёт его приложению (`--installer-startup-on` / `--installer-startup-off`) и сообщает об ошибке, если синхронизация не удалась.
  - Обновление сохраняет область и папку установки: обновлённая версия ставится туда же, где установлена (Program Files или папка пользователя), и не переносит установку между режимами.
- **Виджет и мини-полоска.** В настройках появилась кнопка «Отключить виджет» (и «Включить виджет»): виджет полностью скрывается, а на панели задач остаётся мини-полоска с показателями. Мини-полоску можно синхронизировать с дизайном активной темы виджета («Синхронизировать с дизайном виджета»): берутся палитра, фон, шрифт и характер оформления, выбранный стиль раскладки сохраняется, а не помещающиеся показатели временно скрываются. Размещение полоски относительно центральной группы кнопок Windows 11 и области уведомлений улучшено.
- **Центр управления и дизайн.** Доработаны темы Studio (Cards, Chrome, Compact, Horizon): плитка загрузки ЦП по потокам («ПО ПОТОКАМ», «МАКС.»), состояния «Норма», «Нет сети», «Гарнитура», «Нет данных», оформление Ember, подписи и масштабирование.
- **Обновления.** Карточка обновлений снова показывает «Установить обновление» для копий, установленных установщиком или распакованных вручную: установленная копия PulseEye определяется по реестру, а установщик ставит обновление в Program Files (для ручной распаковки это прямо сказано в подсказке).
- **Веб-панель.** В карточке веб-панели появилась кнопка «Разрешить в брандмауэре» с запросом UAC и понятными сообщениями о результате; правило брандмауэра учитывает активный профиль сети (в том числе «Общедоступная»), поэтому телефон в сети может открыть панель.
- **Процессы.** Поиск по списку процессов идёт по всем процессам; наведение на имя показывает имя и PID.

## Проверка

- Функциональные тесты: **1072 из 1072**, 0 ошибок.
- UpdaterTests в офлайн-режиме (версия 4.0.8): **21 из 21** — пройдены.
- Audit (**294 из 294**) и Edge-проверки — пройдены.
- Release-сборка на SDK 10.0.405; установщик Inno Setup и портативный ZIP собираются в CI.

## Важно до установки

**Прочитайте [RISKS.md](RISKS.md).** Это бесплатный проект энтузиаста: возможны ошибки датчиков и драйверов; управление вентиляторами меняет реальные обороты и выполняется на ваш риск. Проверяйте SHA-256 файлов из `SHA256SUMS.txt`; не отключайте защиту Windows. Подробности о защите — в [SECURITY.md](SECURITY.md).

Сборка 4.0.8 и более ранние **не подписаны сертификатом кода**, поэтому Windows SmartScreen может один раз предупредить о запуске скачанного EXE. Это предупреждение относится к отсутствию цифровой подписи, а не к обнаружению вредоносной программы. См. [CODE_SIGNING.md](CODE_SIGNING.md).

## Файлы релиза

- `PulseEye-Setup-4.0.8.exe` — установщик для Windows 10/11 x64 (рекомендуется; для повышенного помощника выберите установку для всех пользователей в `Program Files`).
- `PulseEye-4.0.8-win-x64.zip` — портативная автономная сборка (распаковать всю папку; повышенный помощник датчиков в ней не запускается).
- `SHA256SUMS.txt` — контрольные суммы обоих файлов.

---

## English summary (4.0.8)

PulseEye 4.0.8 moves the project to .NET 10 LTS, closes the eight findings of the external review of the .NET 10 build, and includes accumulated improvements to the Control Center, taskbar mini-strip and installer. The build is still unsigned.

- **.NET 10 LTS.** The project targets `net10.0-windows` with SDK 10.0.100 (`global.json`, `rollForward: latestFeature`); `System.Diagnostics.PerformanceCounter` and `System.Management` are updated to 10.0.2; CI and the release workflow use `10.0.x`; `scripts/package-release.ps1` requires SDK 10; documentation is updated. The build remains self-contained, so users do not need to install .NET 10 separately.
- **Session reports (review items 01 and 02).** When the `.v1.bak` backup cannot be created on the first read of v1 reports, the reports still load and stay visible; the error reason is shown and saving is blocked until the backup succeeds (the "Retry save" button). When saved sessions are found in several folders (for example `%APPDATA%\PulseEye` and a `data` folder next to the program), PulseEye asks which folder to open reports from and remembers the choice for the same profile and the same set of folders; conflicting files are kept as `.conflict.bak`.
- **GPU power limit (item 04).** Restoring the limit after a profile and on exit is confirmed by readback: if the graphics card does not confirm the value, PulseEye retries (up to three attempts 5 seconds apart, plus a final forced attempt on exit) and shows a clear notification instead of a false "done". Exact restore tracks the device and the value in milliwatts, not just the percentage.
- **Themes and mini-strip (items 11 and 13).** Missing CPU and RAM readings are shown as a dash instead of zero. The taskbar mini-strip no longer overlaps the notification area even when the taskbar button bounds are unknown: its position is measured via UI Automation in a helper `powershell.exe`, with the previous estimate as a fallback.
- **Session comparison (item 16).** The A/B comparison now shows the throttling time share ("throttling X% → Y% of the time (Z pp)") and notes that timing alone does not prove causation.
- **Autostart and installer (items 21 and 05).** Autostart toggles as one operation: the Windows entry and the profile change together, and the entry is rolled back if saving the profile fails. Silent install/update no longer overrides the user's autostart choice: the installer passes it to the app (`--installer-startup-on` / `--installer-startup-off`) and reports a failure. Updates keep the installation scope and folder (Program Files or per-user folder).
- **Widget and mini-strip.** Settings gain "Disable widget" / "Enable widget": the widget is completely hidden and a taskbar mini-strip with readings remains. The mini-strip can sync with the active widget theme's palette, background, font and finish ("Sync with the widget design") while keeping its layout style; metrics that do not fit are hidden temporarily. Placement around the centered Windows 11 buttons and the notification area is improved.
- **Control Center and design.** Studio themes (Cards, Chrome, Compact, Horizon) are refined: a per-thread CPU load tile ("PER THREAD", "MAX."), "Normal", "No network", "Headset" and "No data" states, Ember styling, labels and scaling.
- **Updates.** The update card shows "Install update" again for copies installed by the installer or unpacked by hand: an installed PulseEye copy is detected via the registry, and the installer puts the update into Program Files (the hint says so explicitly for manual copies).
- **Web panel.** The web-panel card gains an "Allow in firewall" button with a UAC prompt and clear result messages; the firewall rule respects the active network profile (including Public), so a phone on the network can open the panel.
- **Processes.** Process search covers all processes; hovering a name shows the name and PID.

## Verification

- Functional tests: **1072 of 1072**, 0 failures.
- UpdaterTests offline (version 4.0.8): **21 of 21** — passed.
- Audit (**294 of 294**) and Edge probes — passed.
- Release build on SDK 10.0.405; the Inno Setup installer and portable ZIP are built in CI.

## Important before installing

**Read [RISKS.md](RISKS.md).** This is a free enthusiast project: sensor and driver errors are possible; fan control changes real RPM and is at your own risk. Verify the SHA-256 of the files against `SHA256SUMS.txt`; do not disable Windows security. See [SECURITY.md](SECURITY.md) for details.

Build 4.0.8 and earlier are **not code-signed**, so Windows SmartScreen may warn once when launching the downloaded EXE. That warning is about the missing digital signature, not a malware detection. See [CODE_SIGNING.md](CODE_SIGNING.md).

## Release files

- `PulseEye-Setup-4.0.8.exe` — installer for Windows 10/11 x64 (recommended; choose the all-users installation into `Program Files` for the elevated helper).
- `PulseEye-4.0.8-win-x64.zip` — portable self-contained build (extract the whole folder; the elevated sensor helper does not run in it).
- `SHA256SUMS.txt` — checksums of both files.
