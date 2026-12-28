# Подпись кода, winget и Scoop

**English version:** [SIGNING_AND_DISTRIBUTION.en.md](SIGNING_AND_DISTRIBUTION.en.md)

Документ описывает, как выпустить подписанный релиз PulseEye и опубликовать его в менеджерах пакетов. Все внешние шаги (регистрация в SignPath, PR в `microsoft/winget-pkgs` и `ScoopInstaller/Extras`) выполняет владелец аккаунта: подготовленные в репозитории манифесты сами никуда не отправляются.

**Статус на версию 4.0.5.** Релиз опубликован; манифесты `winget/` и `scoop/pulseeye.json` сверены с `SHA256SUMS.txt` из опубликованного релиза (установщик `d8347424…01f8e`, zip `4460dce4…06946`), но во внешние репозитории ещё не отправлялись. Цифровая подпись не настроена: её подключает владелец после одобрения SignPath. Не используйте хеши из локальной папки `dist/` — локальная пересборка меняет контрольные суммы.

## 1. Бесплатная подпись кода (SignPath Foundation)

PulseEye распространяется под MIT, поэтому проект может получить бесплатную Authenticode-подпись через [SignPath Foundation](https://signpath.org/). Сертификат выдаётся на имя SignPath Foundation, а не на PulseEye; репутация SmartScreen набирается не мгновенно. Обзор вариантов и ограничений — в [CODE_SIGNING.md](../CODE_SIGNING.md).

### Что делает владелец

1. Регистрируется на https://signpath.org/, подаёт заявку на проект PulseEye: публичный репозиторий, лицензия MIT, политика `SECURITY.md`, сборка в GitHub Actions. Включает MFA на аккаунте и у мейнтейнеров.
2. Устанавливает GitHub App SignPath для репозитория и получает от SignPath параметры проекта: `organization_id`, `project_slug`, `signing_policy_slug`, `artifact_configuration_slug` для EXE и для установщика.
3. Заводит в настройках GitHub (`Settings → Secrets and variables → Actions`):
   - секрет `SIGNPATH_API_TOKEN` (берётся в SignPath в момент подписи, не коммитится);
   - переменные `SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG`, `SIGNPATH_SIGNING_POLICY_SLUG`, `SIGNPATH_EXE_CONFIGURATION_SLUG`, `SIGNPATH_INSTALLER_CONFIGURATION_SLUG`.
4. По инструкции SignPath закрепляет их GitHub Action по коммиту SHA (не по плавающему тегу) и переносит черновик в рабочий workflow.
5. До сборки релиза проверяет подпись: `signtool verify /pa /all PulseEye.exe` и `signtool verify /pa /all PulseEye-Setup-<версия>.exe` в свойствах файлов появляется «Цифровая подпись» SignPath Foundation.

### Что уже подготовлено в репозитории

- [docs/workflows/signpath-draft.yml](workflows/signpath-draft.yml) — черновик workflow. Лежит **вне** `.github/workflows`, поэтому GitHub его не запускает. Это скелет с `TODO` и плейсхолдерами `<PIN_SHA>` / `<PIN_SIGNPATH_ACTION_SHA>`: перед переносом в `.github/workflows` их нужно заменить на реальные коммиты действий из документации SignPath, а inputs сверены с актуальной версией `signpath/github-action-submit-signing-request`.
- Порядок подписи зафиксирован в черновике: опубликовать неподписанный `PulseEye.exe` → подписать → собрать zip и установщик из подписанного exe → подписать установщик → **только после подписи** считать `SHA256SUMS.txt` и публиковать. Подпись меняет содержимое файла, поэтому хеши, посчитанные раньше, к релизу не подходят.
- Текущий `scripts/package-release.ps1` делает publish, zip, установщик и `SHA256SUMS.txt` за один проход. Для рабочего SignPath-workflow его нужно разделить на шаги: publish → подпись `publish\PulseEye.exe` → упаковка zip из publish → сборка установщика → подпись `dist\PulseEye-Setup-<версия>.exe` → расчёт `dist\SHA256SUMS.txt`. Черновик workflow показывает требуемую последовательность заданий.
- Обновлять `winget/` и `scoop/pulseeye.json` нужно уже под контрольные суммы **опубликованного подписанного** релиза (см. раздел 4).

## 2. winget

Манифесты лежат в `winget/` (версия 4.0.5):

- `Volmemarus362.PulseEye.yaml` — версия;
- `Volmemarus362.PulseEye.installer.yaml` — тип `inno`, `Scope: user`, `UpgradeBehavior: install`, `ProductCode`, URL установщика и его SHA-256;
- `Volmemarus362.PulseEye.locale.en-US.yaml` и `...locale.ru-RU.yaml` — описания.

Проверка манифестов: `winget validate .\winget\` (для 4.0.5 выполнена успешно), а также скрипт из раздела 4.

### Как обновить после нового релиза

1. После успешной публикации релиза `vX.Y.Z` скачайте `SHA256SUMS.txt` из его ассетов.
2. В `winget/` обновите: `PackageVersion` во всех четырёх файлах; `InstallerUrl` на `.../releases/download/vX.Y.Z/PulseEye-Setup-X.Y.Z.exe`; `InstallerSha256` — хеш установщика из скачанного `SHA256SUMS.txt`; `AppsAndFeaturesEntries.DisplayName`; при необходимости описание в locale-файлах.
3. Проверьте: `winget validate .\winget\` и `scripts/check-distribution-manifests.ps1 -SumsPath <скачанный SHA256SUMS.txt>`.
4. Отправьте PR в [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs): форк, ветка, каталог `manifests/v/Volmemarus362/PulseEye/<версия>/` с четырьмя файлами, коммит и PR (или `wingetcreate submit`, если он доступен; на машине релиза `wingetcreate` не установлен). **PR во внешний репозиторий отправляется только по согласованию с владельцем аккаунта.**

## 3. Scoop

`scoop/pulseeye.json` версии 4.0.5 указывает на zip-ассет релиза, хранит `hash` из опубликованного `SHA256SUMS.txt`, `extract_dir: PulseEye-<версия>-win-x64`, ярлык `PulseEye.exe`. `checkver: github` и `autoupdate` уже настроены: при новом релизе версия берётся из GitHub, url — из шаблона `v$version/PulseEye-$version-win-x64.zip`, хеш — из `$baseurl/SHA256SUMS.txt`.

Варианты публикации (выбирает владелец): собственный bucket (создать репозиторий bucket и положить манифест в `bucket/pulseeye.json`) или PR в [ScoopInstaller/Extras](https://github.com/ScoopInstaller/Extras) с учётом их критериев. На машине релиза Scoop не установлен, поэтому локально проверяется только сверка полей скриптом из раздела 4; установку `scoop install pulseeye` можно проверить после публикации bucket/PR.

## 4. Сверка манифестов с опубликованным релизом

```powershell
# 1) скачать суммы из опубликованного релиза (не из dist\)
Invoke-WebRequest https://github.com/Volmemarus362/PulseEye/releases/download/v4.0.5/SHA256SUMS.txt -OutFile .\sums.txt
# 2) сверить winget и Scoop с версией из PulseEye.csproj и с этими суммами
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\check-distribution-manifests.ps1 -SumsPath .\sums.txt
```

Ожидаемый результат — `TOTAL: all checks passed` и код выхода `0`. Скрипт проверяет `PackageIdentifier`, версию, URL и SHA-256 установщика в четырёх манифестах winget, а в Scoop — версию, URL, хеш, `extract_dir` и `checkver`.

## 5. Английская сводка в заметках релиза

`.github/workflows/release.yml` берёт текст релиза из `RELEASE_NOTES.md` и требует, чтобы первая строка содержала версию. Шаблон для следующих релизов — [docs/RELEASE_NOTES_TEMPLATE.md](RELEASE_NOTES_TEMPLATE.md): русский заголовок и вступление, затем короткий блок `## Summary (EN)`, затем остальные разделы.

Уже опубликованные релизы задним числом не переписываются; `RELEASE_NOTES.md` версии 4.0.5 остаётся как есть. В новых текстах не упоминается прежнее имя продукта.
