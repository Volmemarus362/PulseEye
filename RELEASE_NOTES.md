# PulseEye 4.0.4 — установщик в фирменном стиле, PawnIO по согласию и надёжный выход

*English summary is at the end of this file.*

PulseEye 4.0.4 — небольшое обновление с обновлённым установщиком, явным согласием на установку драйвера PawnIO и исправлением гонки при выходе из программы.

## Что изменилось

- **Установщик в фирменном стиле.** Штатный мастер Inno Setup переведён на тему `modern dynamic` с фирменными иллюстрациями PulseEye. В приветствии и в диалоге выбора режима установки поясняется выбор: установка для всех пользователей в `Program Files` требует прав администратора, и только в ней доступен повышенный помощник (температуры ЦП, платы и SSD, FPS, управление кулером и лимитом мощности ГП); режим «только для меня» работает без повышения прав, эти функции в нём недоступны.
- **Драйвер PawnIO — только по вашему согласию.** Тихая автоматическая установка драйвера отключена. Установить его можно флажком «Устанавливать драйвер PawnIO для температур ЦП и платы» в настройках помощника и подтверждением: только тогда, после согласия и подтверждения UAC, помощник запустит вложенный официальный `Resources\PawnIO_setup.exe` (и только если драйвера ещё нет). Перед запуском проверяются SHA-256 установщика и подпись Authenticode с закреплённым отпечатком сертификата подписанта `namazso.eu`.
- **Закрытие во время запуска.** При выходе программа дожидается фоновой инициализации датчиков (до 8 секунд), поэтому закрытие сразу после запуска больше не может привести к обращению к уже освобождённым датчикам.
- **Документация веб-панели.** В `SECURITY.md` и README добавлено описание HttpOnly-cookie `pe_token`: после первого входа браузер переходит на адрес без PIN; `?token=` и `X-PulseEye-Token` остаются для скриптов и API.

## Проверка

- Функциональные тесты: **837 пройдено, 0 провалено**.
- UpdaterTests в офлайн-режиме (версия 4.0.4) — пройдены.
- Release-сборка без ошибок и предупреждений, установщик Inno Setup собран.
- Экраны установщика проверены вручную: приветствие, выбор режима установки, выбор папки, дополнительные задачи, готовность к установке.

## Важно до установки

**Прочитайте [RISKS.md](RISKS.md).** Это бесплатный проект энтузиаста: возможны ошибки датчиков и драйверов; управление вентиляторами меняет реальные обороты и выполняется на ваш риск. Проверяйте SHA-256 файлов из `SHA256SUMS.txt`; не отключайте защиту Windows. Подробности о защите — в [SECURITY.md](SECURITY.md).

## Файлы релиза

- `PulseEye-Setup-4.0.4.exe` — установщик для Windows 10/11 x64 (рекомендуется; для повышенного помощника выберите установку для всех пользователей в `Program Files`).
- `PulseEye-4.0.4-win-x64.zip` — портативная автономная сборка (распаковать всю папку; повышенный помощник датчиков в ней не запускается).
- `SHA256SUMS.txt` — контрольные суммы обоих файлов.

## English summary (4.0.4)

- **Branded installer.** The stock Inno Setup wizard now uses the `modern dynamic` theme with PulseEye artwork. The welcome page and the install-mode dialog explain the choice: an all-users installation in `Program Files` requires administrator rights and is the only one where the elevated helper (CPU, motherboard and SSD temperatures, FPS, fan and GPU power-limit control) is available; the "Just me" mode runs without elevation and those features are unavailable there.
- **PawnIO driver only with your consent.** The silent automatic installation is disabled. Enable it with the "Install the PawnIO driver for CPU and motherboard temperatures" checkbox in the helper settings and confirm: only then, after your consent and the UAC confirmation, does the helper run the bundled official `Resources\PawnIO_setup.exe` (and only if the driver is missing yet). Before launch it verifies the installer's SHA-256 and its Authenticode signature against the pinned certificate thumbprint of the signer `namazso.eu`.
- **Closing during startup.** On exit the app waits for background sensor initialization (up to 8 seconds), so closing right after launch can no longer touch already-disposed sensors.
- **Web panel documentation.** `SECURITY.md` and the READMEs now describe the HttpOnly `pe_token` cookie: after the first login the browser is redirected to a URL without the PIN; `?token=` and `X-PulseEye-Token` remain for scripts and the API.

## Verification

- Functional tests: **837 passed, 0 failed**.
- UpdaterTests in offline mode (version 4.0.4) — passed.
- Release build with no errors or warnings, Inno Setup installer built.
- Installer pages checked manually: welcome, install mode, folder choice, additional tasks, ready to install.

## Release files

- `PulseEye-Setup-4.0.4.exe` — installer for Windows 10/11 x64 (recommended; choose the all-users installation into `Program Files` for the elevated helper).
- `PulseEye-4.0.4-win-x64.zip` — portable self-contained build (extract the whole folder; the elevated sensor helper does not run in it).
- `SHA256SUMS.txt` — checksums of both files.
