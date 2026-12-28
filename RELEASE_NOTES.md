# PulseEye 4.0.5 — безопасность кулеров и лимита ГП, надёжность профилей и диагностика

*English summary is at the end of this file.*

PulseEye 4.0.5 — обновление по итогам внешнего ревью 4.0.4: исправления в управлении вентиляторами и лимитом мощности видеокарты, профилях игр, журнале восстановления и диагностике.

## Что изменилось

- **Вентиляторы и лимит мощности ГП.** В облегчённом режиме (Potato) тик теперь передаёт реальную температуру NVML в супервизор вентиляторов. Первая ручная команда кулера проверяет температуру и доступность NVML до записи и при отказе возвращает Auto (включая вход через профиль); обе команды NVML проверяют наличие пути возврата в Auto до записи. Облегчённый снимок сохраняет исходный лимит мощности ГП. Пропавшие каналы кулеров не считаются возвращёнными в Auto и повторяются после появления, а также после ошибки сканирования.
- **Профили игр и журнал восстановления.** Ручные изменения из интерфейса сообщаются профилю только после успешной команды; неподтверждённый лимит ГП подтверждается следующим фактическим чтением. Сбой записи журнала останавливает смену схемы питания и лимита; ошибки очистки и восстановления журнала проверяются и логируются. После разрыва наблюдения профиль заново отсчитывает задержку входа.
- **Диагностика и приватность.** PIN веб-панели больше не попадает в отпечаток настроек и журнал выхода; шаблон обращения просит только отредактированные строки журнала вместо файла целиком. Изолированные экземпляры (`PULSEEYE_DATA_DIR`) пишут диагностику в собственный каталог; `PRIVACY.md` и `PRIVACY.en.md` обновлены.
- **Инфраструктура.** Метка Интернета снимается только с `PulseEye.exe`/`PulseEye.dll`; `global.json` фиксирует SDK 9.0.321, CI и релиз печатают версию SDK.

## Проверка

- Функциональные тесты: **888 пройдено, 0 провалено**.
- UpdaterTests в офлайн-режиме (версия 4.0.5) — пройдены.
- Release-сборка без ошибок и предупреждений, установщик Inno Setup собран.
- CI на pull request прошёл полностью (сборка, UpdaterTests, FeatureTests, упаковка).

## Важно до установки

**Прочитайте [RISKS.md](RISKS.md).** Это бесплатный проект энтузиаста: возможны ошибки датчиков и драйверов; управление вентиляторами меняет реальные обороты и выполняется на ваш риск. Проверяйте SHA-256 файлов из `SHA256SUMS.txt`; не отключайте защиту Windows. Подробности о защите — в [SECURITY.md](SECURITY.md).

## Файлы релиза

- `PulseEye-Setup-4.0.5.exe` — установщик для Windows 10/11 x64 (рекомендуется; для повышенного помощника выберите установку для всех пользователей в `Program Files`).
- `PulseEye-4.0.5-win-x64.zip` — портативная автономная сборка (распаковать всю папку; повышенный помощник датчиков в ней не запускается).
- `SHA256SUMS.txt` — контрольные суммы обоих файлов.

## English summary (4.0.5)

- **Fans and GPU power limit.** Potato-mode ticks pass the real NVML temperature to the fan supervisor again. The first manual fan command validates temperature and NVML availability before writing and returns to Auto when refused (including profile entry); both NVML commands check the return-to-Auto path before writing. Potato snapshots keep the original GPU power limit. Missing fan channels are not treated as returned to Auto and are retried after reappearing and after a scan error.
- **Game profiles and recovery journal.** Manual UI changes are reported to the profile only after a successful command, and an unconfirmed GPU limit is confirmed by the next actual reading. A failed journal write stops power-plan and limit changes; journal cleanup and restore errors are checked and logged. After an observation gap the profile restarts its entry delay.
- **Diagnostics and privacy.** The web panel PIN no longer appears in the settings fingerprint or the exit log; the bug report template asks only for sanitized log lines instead of the whole file. Isolated instances (`PULSEEYE_DATA_DIR`) write diagnostics to their own directory; `PRIVACY.md` and `PRIVACY.en.md` updated.
- **Infrastructure.** Zone.Identifier is removed only from `PulseEye.exe`/`PulseEye.dll`; `global.json` pins SDK 9.0.321 and CI and the release print the SDK version.

## Verification

- Functional tests: **888 passed, 0 failed**.
- UpdaterTests in offline mode (version 4.0.5) — passed.
- Release build with no errors or warnings, Inno Setup installer built.
- CI on the pull request passed completely (build, UpdaterTests, FeatureTests, packaging).

## Release files

- `PulseEye-Setup-4.0.5.exe` — installer for Windows 10/11 x64 (recommended; choose the all-users installation into `Program Files` for the elevated helper).
- `PulseEye-4.0.5-win-x64.zip` — portable self-contained build (extract the whole folder; the elevated sensor helper does not run in it).
- `SHA256SUMS.txt` — checksums of both files.
