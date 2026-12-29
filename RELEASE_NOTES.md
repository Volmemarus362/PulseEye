# PulseEye 4.0.6 — UI/UX-исправления по ревью и демонстрационные скриншоты

*English summary is at the end of this file.*

PulseEye 4.0.6 — обновление, которое включает исправления интерфейса и UX по итогам UI/UX-ревью 4.0.4 (находки 1–14). Предыдущий релиз 4.0.5 вышел до слияния этих исправлений, поэтому в 4.0.6 они появляются впервые.

## Что изменилось

- **Вентиляторы и «Обзор».** Страницы «Обзор» и «Вентиляторы» различают подтверждённые `0 об/мин` и отсутствие датчика оборотов; крупное значение выводится одной строкой (`58% · 1740 об/мин` или `58% · —`), пояснение — в подсказке и нижней строке. Предупреждение о риске управления вентиляторами показывается один раз — в закреплённой карточке с кнопкой «Вернуть авто».
- **Веб-панель и PIN.** Показанные PIN и QR-код скрываются при изменении состояния доступа или PIN; статус и флаги `ok` веб-панели отражают фактическое состояние.
- **Сессии.** Сравнение A → B допускается только для двух сессий одной игры; для пустого списка отчётов показывается понятное сообщение.
- **Графики и вкладки.** Увеличена высота графика, исправлен фокус вкладок при переключении с клавиатуры, убраны лишние `return` в обновлении сравнения.
- **Редактор кривой вентилятора.** Клавиатурное редактирование вынесено в тестируемый `ApplyKey`: выбор точки, перемещение температур и оборотов, добавление и удаление точки; добавлены регрессионные проверки.
- **Мелкие правки.** Длинные имена процессов больше не ломают строку (полное имя — в подсказке); текст в карточке режима «картошки» зависит от фактического состояния; удалён BOM из `Services/MonitorService.cs`; локализации во всех 10 языках обновлены.
- **Документация.** Скриншоты и GIF перерисованы на демонстрационных данных (RTX 4080, Ryzen 7 7800X3D, 32 ГБ, вымышленные накопители, мышь, клавиатура и наушники с зарядом, процессы и сессии); в README добавлена пометка об этом, а прежние изображения удалены из истории Git.

## Проверка

- Функциональные тесты: **963 пройдено, 0 провалено** (включая новые `Review405Tests` и `UiReview405Tests`).
- UpdaterTests в офлайн-режиме (версия 4.0.6) — пройдены.
- Release-сборка без ошибок и предупреждений, установщик Inno Setup собран.
- CI на pull request #13 и #14 прошёл полностью (сборка, UpdaterTests, FeatureTests, упаковка).

## Важно до установки

**Прочитайте [RISKS.md](RISKS.md).** Это бесплатный проект энтузиаста: возможны ошибки датчиков и драйверов; управление вентиляторами меняет реальные обороты и выполняется на ваш риск. Проверяйте SHA-256 файлов из `SHA256SUMS.txt`; не отключайте защиту Windows. Подробности о защите — в [SECURITY.md](SECURITY.md).

## Файлы релиза

- `PulseEye-Setup-4.0.6.exe` — установщик для Windows 10/11 x64 (рекомендуется; для повышенного помощника выберите установку для всех пользователей в `Program Files`).
- `PulseEye-4.0.6-win-x64.zip` — портативная автономная сборка (распаковать всю папку; повышенный помощник датчиков в ней не запускается).
- `SHA256SUMS.txt` — контрольные суммы обоих файлов.

## English summary (4.0.6)

PulseEye 4.0.6 brings the UI/UX fixes from the 4.0.4 review (findings 1–14). The previous 4.0.5 release was published before these fixes were merged, so they first ship in 4.0.6.

- **Fans and Overview.** The Overview and Fans pages distinguish a confirmed `0 RPM` from a missing tachometer; the large value is one line (`58% · 1740 RPM` or `58% · —`), with the explanation in the tooltip and bottom line. The fan-control risk warning is shown once, in the pinned card with the "Back to auto" button.
- **Web panel and PIN.** A displayed PIN and QR code are hidden when the access state or PIN changes; the status and `ok` flags reflect the actual state.
- **Sessions.** Comparison A → B is allowed only for two sessions of the same game; an empty report list shows a clear message.
- **Charts and tabs.** The chart height is increased, keyboard focus between tabs is fixed, and redundant `return` statements in the comparison update are removed.
- **Fan curve editor.** Keyboard editing is moved into the testable `ApplyKey`: point selection, temperature and RPM adjustments, point insertion and deletion; regression checks were added.
- **Miscellaneous.** Long process names no longer break the row (the full name is in the tooltip); the "potato" mode card text depends on the actual state; the BOM is removed from `Services/MonitorService.cs`; all 10 localizations are updated.
- **Documentation.** Screenshots and GIFs are redrawn with demo data (RTX 4080, Ryzen 7 7800X3D, 32 GB, fictional drives, mouse, keyboard and headphones with battery levels, processes and sessions); the READMEs note that, and the previous images are removed from Git history.

## Verification

- Functional tests: **963 passed, 0 failed** (including the new `Review405Tests` and `UiReview405Tests`).
- UpdaterTests in offline mode (version 4.0.6) — passed.
- Release build with no errors or warnings, Inno Setup installer built.
- CI on pull requests #13 and #14 passed completely (build, UpdaterTests, FeatureTests, packaging).

## Release files

- `PulseEye-Setup-4.0.6.exe` — installer for Windows 10/11 x64 (recommended; choose the all-users installation into `Program Files` for the elevated helper).
- `PulseEye-4.0.6-win-x64.zip` — portable self-contained build (extract the whole folder; the elevated sensor helper does not run in it).
- `SHA256SUMS.txt` — checksums of both files.
