# PulseEye 4.0.3 — исправления безопасности и надёжности

*Изменения на английском:* см. раздел «English summary» ниже.

PulseEye 4.0.3 — небольшое обновление с исправлениями, найденными при аудите 4.0.2. Оно делает надёжнее сохранение настроек, возврат схемы электропитания и защиту повышенного помощника датчиков.

## Что исправлено

- **Настройки при повреждённом профиле.** Если `settings.json` не удалось прочитать при запуске, программа больше не перезаписывает его заводскими настройками при закрытии или изменении параметров. В «Центре управления» появляется предупреждение, а рядом с повреждённым файлом сохраняется копия `settings.json.bad-<дата-время>`. Заменить файл текущими настройками можно только вручную — кнопкой «Сохранить поверх (с бэкапом)»; копия прежнего файла создаётся до перезаписи.
- **Схема электропитания.** Запись о схеме, которая была активна до запуска игры, теперь удаляется только после подтверждённого возврата. Если вернуть схему не удалось (например, из-за прав), попытка повторится при следующем запуске. Если вы сами сменили схему, старая запись больше не применяется.
- **Повышенный помощник — только из защищённой установки.** Запуск помощника через UAC и через задачу Планировщика, а также запуск `PresentMon.exe` и `PawnIO_setup.exe` разрешены только из `Program Files` / `ProgramData` с административным владельцем (проверяются путь, папка и вложенные `.exe`, `.dll`, `.json`, `.config`). Копия в пользовательской папке или портативная сборка работают без повышения: датчики ЦП и платы, FPS, управление кулером и лимитом мощности в них недоступны, а программа показывает сообщение с предложением установить её в `Program Files` для всех пользователей. Библиотека NVML загружается только из `System32` или `DriverStore`.
- **Локальные каналы помощника.** Каналы обмена с помощником больше не доступны по сети и не принимают анонимных подключений. Клиент проверяет, что отвечает тот же `PulseEye.exe` (при обычном запуске — повышенный), а помощник — что команды присылает `PulseEye.exe` вашего или интерактивного пользователя. Команды вентиляторам и лимиту мощности принимаются только с одноразовым ключом текущего сеанса.
- **Проверка установщика обновления.** Перед запуском скачанный установщик ещё раз сверяется с SHA-256, и файл остаётся открытым на чтение до конца установки — подменить его между проверкой и запуском больше нельзя.

## Проверка

- Функциональные тесты: **823 пройдено, 0 провалено**.
- UpdaterTests в офлайн-режиме (версия 4.0.3) — пройдены.
- Release-сборка без ошибок и предупреждений, установщик Inno Setup собран.
- Вручную проверены запуск повышенного помощника из `Program Files` и отказ для копии в пользовательской папке.

## Важно до установки

**Прочитайте [RISKS.md](RISKS.md).** Это бесплатный проект энтузиаста: возможны ошибки датчиков и драйверов; управление вентиляторами меняет реальные обороты и выполняется на ваш риск. Проверяйте SHA-256 файлов из `SHA256SUMS.txt`; не отключайте защиту Windows. Подробности о защите — в [SECURITY.md](SECURITY.md).

## Файлы релиза

- `PulseEye-Setup-4.0.3.exe` — установщик для Windows 10/11 x64 (рекомендуется).
- `PulseEye-4.0.3-win-x64.zip` — портативная автономная сборка (распаковать всю папку; повышенный помощник датчиков в ней не запускается).
- `SHA256SUMS.txt` — контрольные суммы обоих файлов.

## English summary (4.0.3)

- **Settings with a corrupt profile.** If `settings.json` cannot be read at startup, the app no longer overwrites it with factory defaults on exit or when settings change. The Control Center shows a warning, a copy `settings.json.bad-<date-time>` is kept next to the corrupt file, and replacing the file with current settings is possible only manually — with the "Save over (with backup)" button, which creates a backup of the previous file before overwriting.
- **Power plan.** The record of the plan that was active before a game launch is now deleted only after a confirmed restore. If restoring the plan fails (for example, due to permissions), the attempt is repeated on the next start. If you change the plan yourself, the old record is no longer applied.
- **Elevated helper — only from a protected installation.** Launching the helper via UAC and the Scheduled Task, as well as `PresentMon.exe` and `PawnIO_setup.exe`, is allowed only from `Program Files` / `ProgramData` with an administrative owner (the path, folder and nested `.exe`, `.dll`, `.json`, `.config` are checked). A copy in a user folder or the portable build works without elevation: CPU and board sensors, FPS, cooler and power-limit control are unavailable, and the app shows a message suggesting installation to `Program Files` for all users. The NVML library is loaded only from `System32` or `DriverStore`.
- **Local helper channels.** The helper's communication channels are no longer available over the network and do not accept anonymous connections. The client verifies that the same `PulseEye.exe` responds (elevated on a normal launch), and the helper verifies that commands come from `PulseEye.exe` of your or the interactive user. Fan and power-limit commands are accepted only with a one-time key of the current session.
- **Update installer verification.** Before launching, the downloaded installer is checked against SHA-256 once more, and the file stays open for reading until installation ends, so it can no longer be swapped between verification and launch.
