using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.IO;

namespace PulseEye.Services;

/// <summary>
/// Хранит настройки рядом с пользователем. Если основной каталог недоступен для записи
/// (ограниченные права, песочница, портативный запуск), сохраняет в следующий доступный:
/// %APPDATA%\PulseEye → %LOCALAPPDATA%\PulseEye → <папка с exe>\data.
/// При загрузке выбирает самый свежий профиль по собственному штампу SavedAtUtc (у старых
/// файлов — по времени изменения), поэтому настройки не теряются между запусками и не
/// перекрываются старым файлом в Roaming.
/// Профиль прежнего имени приложения (SysPulse) читается только как запасной вариант, если
/// профиля PulseEye ещё нет, и при первом запуске переносится в %APPDATA%\PulseEye.
/// </summary>
public sealed class SettingsService
{
    private const string FileName = "settings.json";
    // Имена каталогов и системных объектов прежнего бренда. Это исторические данные для миграции,
    // а не текущие имена приложения, поэтому они намеренно не заменяются на PulseEye.
    private const string LegacyFolderName = "SysPulse";
    private static readonly string[] LegacyDataFiles = { "session-reports.json", "power-plan.restore", "gpu-power-limit.restore" };

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private readonly List<string> _directories = new();
    private readonly List<string> _legacyDirectories = new();

    /// <summary>Каталог, в который реально пойдёт следующее сохранение (загруженный профиль, если он не прежнего имени).</summary>
    public string DirectoryPath => SaveOrder().First();
    /// <summary>Каталоги сохранения в порядке приоритета: действующий первым.</summary>
    public IReadOnlyList<string> SaveDirectories => SaveOrder().ToList();
    public string FilePath => Path.Combine(DirectoryPath, FileName);
    public IReadOnlyList<string> CandidateDirectories => _directories;
    public string? LoadedFromPath { get; private set; }
    public string? LastSavePath { get; private set; }
    public string? LastError { get; private set; }
    /// <summary>Что случилось с файлом настроек при загрузке — для сообщения пользователю. Пусто, если всё прочиталось.</summary>
    public LocText LoadProblem { get; private set; }
    /// <summary>Последняя резервная копия, созданная перед заменой нечитаемого файла.</summary>
    public string? LastBackupPath { get; private set; }
    /// <summary>Файл настроек не прочитан при запуске: автоматически сохранять поверх него нельзя.</summary>
    public bool SaveBlocked => _unreadPath != null;

    // Файл, который существует, но не прочитался: перед первой записью поверх него делаем копию.
    private string? _unreadPath;
    // Все файлы, которые не прочитались при последней загрузке: их нельзя перезаписывать
    // автоматически, даже если рабочим выбран другой профиль.
    private readonly HashSet<string> _failedPaths = new(StringComparer.OrdinalIgnoreCase);
    // Каталог, из которого прочитан действующий профиль. Туда и сохраняем в первую очередь:
    // иначе при нескольких копиях (Roaming и портативный data рядом с exe) чтение брало бы
    // свежий файл из одного каталога, а запись уходила в другой и профили расходились.
    private string? _loadedDirectory;
    // Второй каталог из пары, между которыми возник конфликт историй отчётов. Ответ «Нет»
    // в вопросе «Открыть отчёты из основной папки?» выбирает именно его, даже если настройки
    // загружены из основного каталога.
    private string? _conflictOther;
    // Объект настроек, прочитанный при последнем Load/TryUsePrimary: в него записывается
    // запомненный выбор источника отчётов, чтобы он попал в следующее сохранение.
    private AppSettings? _activeSettings;
    // Резервная копия предыдущего профиля нужна для разбора редких сбоев: не переписываем её на каждое сохранение.
    private static DateTime _lastPrevCopyUtc;

    internal SettingsService(IEnumerable<string> directories)
        : this(directories, Array.Empty<string>())
    {
    }

    // Для тестов: явные каталоги текущего профиля и каталоги прежнего имени (только для чтения).
    internal SettingsService(IEnumerable<string> directories, IEnumerable<string> legacyDirectories)
    {
        foreach (string directory in directories) AddCandidate(directory);
        foreach (string directory in legacyDirectories) AddLegacy(directory);
    }

    public SettingsService()
    {
        // PULSEEYE_DATA_DIR — изолированный профиль (портативный режим и автотесты).
        // Он намеренно исключительный: тестовый экземпляр не трогает основные настройки.
        string? customDir = Environment.GetEnvironmentVariable("PULSEEYE_DATA_DIR");
        if (!string.IsNullOrWhiteSpace(customDir))
        {
            AddCandidate(Path.GetFullPath(customDir));
            return;
        }
        AddCandidate(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PulseEye"));
        AddCandidate(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PulseEye"));
        AddCandidate(Path.Combine(AppContext.BaseDirectory, "data"));
        // Профиль прежнего имени приложения: читаем, только если профиля PulseEye ещё нет.
        AddLegacy(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), LegacyFolderName));
        AddLegacy(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), LegacyFolderName));
    }

    private void AddCandidate(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) return;
        try
        {
            string full = Path.GetFullPath(directory);
            if (!_directories.Contains(full, StringComparer.OrdinalIgnoreCase)) _directories.Add(full);
        }
        catch { }
    }

    private void AddLegacy(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) return;
        try
        {
            string full = Path.GetFullPath(directory);
            if (!_directories.Contains(full, StringComparer.OrdinalIgnoreCase) && !_legacyDirectories.Contains(full, StringComparer.OrdinalIgnoreCase))
                _legacyDirectories.Add(full);
        }
        catch { }
    }

    public bool HasAnySavedSettings => _directories.Concat(_legacyDirectories).Any(d => File.Exists(Path.Combine(d, FileName)));

    public AppSettings Load()
    {
        LoadedFromPath = null;
        LastError = null;
        LoadProblem = LocText.Empty;
        _unreadPath = null;
        _failedPaths.Clear();
        _loadedDirectory = null;
        _conflictOther = null;
        SelectedReportDirectory = null;
        _activeSettings = null;

        // Сначала ищем профиль текущего имени, и только если его нет вовсе — профиль SysPulse,
        // оставшийся от прежней версии. Старый каталог никогда не перекрывает новый профиль:
        // даже если файл PulseEye старше, он принадлежит действующей версии и важнее.
        var loaded = LoadFrom(_directories) ?? LoadFrom(_legacyDirectories);
        if (loaded != null)
        {
            _activeSettings = loaded;
            return loaded;
        }
        if (IsRealProfile())
            Diag($"ПРОФИЛЬ НЕ НАЙДЕН ни в одном каталоге — загружены заводские значения; pid={Environment.ProcessId}; args=[{Args()}]; "
                + $"суффикс={Environment.GetEnvironmentVariable("PULSEEYE_INSTANCE_SUFFIX") ?? "-"}; каталоги: {string.Join(" | ", _directories)}; "
                + $"legacy: {string.Join(" | ", _legacyDirectories)}");
        return Defaults();
    }

    private static AppSettings Defaults()
    {
        var defaults = new AppSettings();
        defaults.Normalize();
        return defaults;
    }

    // Возвращает null, только если в этих каталогах нет ни одного settings.json (тогда можно
    // пробовать следующий набор каталогов). Если файлы есть, но ни один не прочитался, это
    // проблема профиля: возвращаем запасные значения с сообщением, а не подсовываем чужой старый профиль.
    private AppSettings? LoadFrom(List<string> directories)
    {
        if (directories.Count == 0) return null;
        // Читаем все существующие файлы. Повреждённый или недоступный пропускаем, а не
        // сбрасываем настройки сразу: если рядом есть читаемый профиль, работаем с ним.
        var candidates = new List<(string Path, DateTime Modified)>();
        foreach (var dir in directories)
        {
            string path = Path.Combine(dir, FileName);
            try
            {
                if (File.Exists(path)) candidates.Add((path, File.GetLastWriteTimeUtc(path)));
            }
            catch (Exception ex) { LastError = ex.Message; }
        }
        if (candidates.Count == 0) return null;

        // Свежесть определяем по собственному штампу профиля SavedAtUtc. Время изменения файла
        // ненадёжно: копирование, синхронизация и переустановка его меняют, и после перезагрузки
        // старый профиль в Roaming мог «перебить» более новый файл из запасного каталога.
        // Профили без штампа (от старых версий) сравниваем по времени изменения файла.
        var readable = new List<(string Path, AppSettings Settings, List<string> Dropped, DateTime Stamp, DateTime Modified)>();
        (string Path, Exception Error, DateTime Modified)? failed = null;
        foreach (var candidate in candidates)
        {
            try
            {
                string json = ReadWithRetry(candidate.Path);
                var loaded = Parse(json, out var dropped);
                loaded.Normalize();
                DateTime stamp = loaded.SavedAtUtc?.ToUniversalTime() ?? candidate.Modified;
                readable.Add((candidate.Path, loaded, dropped, stamp, candidate.Modified));
            }
            catch (Exception ex)
            {
                _failedPaths.Add(candidate.Path);
                LastError = ex.Message;
                TryLog($"не удалось прочитать {candidate.Path}: {ex.Message}");
                // Для сообщения пользователю важнее самый свежий по времени файла из нечитаемых.
                if (failed == null || candidate.Modified > failed.Value.Modified)
                    failed = (candidate.Path, ex, candidate.Modified);
            }
        }

        if (readable.Count == 0)
        {
            if (failed is { } bad)
            {
                _unreadPath = bad.Path;
                if (bad.Error is JsonException)
                {
                    string copy = BackUp(bad.Path);
                    LoadProblem = copy != "—"
                        ? new LocText("Настройки не загружены из-за ошибки чтения, изменения не сохраняются до перезапуска. Файл повреждён, его копия: {0}", copy)
                        : new LocText("Настройки не загружены из-за ошибки чтения, изменения не сохраняются до перезапуска. Файл: {0}. Ошибка: {1}", bad.Path, bad.Error.Message);
                }
                else
                    LoadProblem = new LocText("Настройки не загружены из-за ошибки чтения, изменения не сохраняются до перезапуска. Файл: {0}. Ошибка: {1}", bad.Path, bad.Error.Message);
            }
            return Defaults();
        }

        // OrderByDescending устойчив: при равных штампах побеждает каталог, стоящий раньше
        // (Roaming — основной), а не случайный порядок файловой системы.
        var best = readable.OrderByDescending(r => r.Stamp).First();
        LoadedFromPath = best.Path;
        _loadedDirectory = Path.GetDirectoryName(best.Path);
        Diag($"загружен профиль {best.Path} (штамп {best.Stamp:O}, файл изменён {best.Modified:O}); файлов {candidates.Count}, прочитано {readable.Count}"
            + (_legacyDirectories.Contains(_loadedDirectory ?? "", StringComparer.OrdinalIgnoreCase) ? "; профиль прежнего имени приложения" : "")
            + (failed is { } fail ? $"; не прочитан {fail.Path}: {fail.Error.Message}" : "")
            + $"; настройки: {Fingerprint(best.Settings)}");

        // Если не прочитался файл, который по времени файла свежее выбранного, сообщаем об этом:
        // возможно, в нём были более новые настройки. Более старые сбои только пишем в журнал.
        if (failed is { } problem && problem.Modified > best.Modified && LoadProblem.IsEmpty)
        {
            _unreadPath = problem.Path;
            if (problem.Error is JsonException)
            {
                string copy = BackUp(problem.Path);
                LoadProblem = copy != "—"
                    ? new LocText("Настройки не загружены из-за ошибки чтения, изменения не сохраняются до перезапуска. Файл повреждён, его копия: {0}", copy)
                    : new LocText("Настройки не загружены из-за ошибки чтения, изменения не сохраняются до перезапуска. Файл: {0}. Ошибка: {1}", problem.Path, problem.Error.Message);
            }
            else
                LoadProblem = new LocText("Настройки не загружены из-за ошибки чтения, изменения не сохраняются до перезапуска. Файл: {0}. Ошибка: {1}", problem.Path, problem.Error.Message);
        }

        if (best.Dropped.Count > 0)
        {
            string copy = BackUp(best.Path);
            LoadProblem = new LocText("Часть настроек не прочиталась и сброшена: {0}. Копия прежнего файла: {1}", string.Join(", ", best.Dropped), copy);
            // Иначе та же копия и то же сообщение появлялись бы при каждом запуске.
            if (copy != "—") Save(best.Settings);
        }
        return best.Settings;
    }

    /// <summary>
    /// Закрепляет действующий профиль в основном каталоге (первый кандидат), если он прочитан
    /// из запасного. Иначе сохранения уходят в запасной файл, а после перезагрузки старый файл
    /// в основном каталоге может снова оказаться свежее (или равнее) и профили разойдутся.
    /// При неудаче остаёмся на рабочем каталоге — настройки продолжат сохраняться туда.
    /// </summary>
    public string? ReportConflict { get; private set; }
    internal string? SelectedReportDirectory { get; private set; }
    internal void SelectReports(bool primary)
    {
        if (ReportConflict == null || _loadedDirectory == null || _directories.Count == 0) return;
        string primaryDir = _directories[0];
        // «Резервная» — второй участник конфликта, а не обязательно загруженный каталог:
        // при основном профиле настройки уже лежат в основной папке, а спросить нужно о папке
        // с другой непустой историей того же профиля.
        string fallbackDir = _conflictOther != null && !string.Equals(_conflictOther, primaryDir, StringComparison.OrdinalIgnoreCase)
            ? _conflictOther : _loadedDirectory;
        string chosen = primary ? primaryDir : fallbackDir;
        // Preserve both originals before a selected history receives the next game.
        LastError = null;
        foreach (string dir in new[] { _loadedDirectory, primaryDir, fallbackDir }.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string path = Path.Combine(dir, SessionAnalyzer.ReportsFileName);
            if (!File.Exists(path)) continue;
            try
            {
                string backup = path + ".conflict.bak";
                if (!File.Exists(backup)) File.Copy(path, backup);
            }
            catch (Exception ex)
            {
                // Выбор не применяем: без резервной копии не гарантировать сохранность историй.
                LastError = path + ".conflict.bak: " + ex.Message;
                return;
            }
        }
        SelectedReportDirectory = chosen;
        ReportConflict = null;
        _conflictOther = null;
        if (_activeSettings is { } settings)
        {
            settings.ReportSource = new ReportSourceChoice
            {
                ProfileId = settings.ProfileId,
                Directory = chosen,
                Signature = ReportSourcesSignature(settings.ProfileId),
            };
        }
    }

    private void SetReportConflict(string from, string to)
    {
        ReportConflict = from + " ↔ " + to;
        string fromDir = Path.GetDirectoryName(from) ?? from;
        string toDir = Path.GetDirectoryName(to) ?? to;
        string? primary = _directories.Count > 0 ? _directories[0] : null;
        _conflictOther = primary != null && string.Equals(fromDir, primary, StringComparison.OrdinalIgnoreCase) ? toDir : fromDir;
    }

    // Каталог считается источником истории, только если в нём есть отчёты этого же профиля.
    private static bool IsReportSource(string dir, Guid profileId)
    {
        try
        {
            if (!File.Exists(Path.Combine(dir, SessionAnalyzer.ReportsFileName))) return false;
            string settingsPath = Path.Combine(dir, FileName);
            if (!File.Exists(settingsPath)) return false;
            var parsed = Parse(File.ReadAllText(settingsPath), out _);
            return parsed.ProfileId == profileId;
        }
        catch { return false; }
    }

    private static int ReportsCount(string dir)
    {
        try
        {
            string path = Path.Combine(dir, SessionAnalyzer.ReportsFileName);
            if (!File.Exists(path)) return 0;
            using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
            return doc.RootElement.TryGetProperty("reports", out var reports) && reports.ValueKind == JsonValueKind.Array
                ? reports.GetArrayLength() : 0;
        }
        catch { return 0; }
    }

    private static DateTime ReportsStamp(string dir)
    {
        try { return File.GetLastWriteTimeUtc(Path.Combine(dir, SessionAnalyzer.ReportsFileName)); }
        catch { return DateTime.MinValue; }
    }

    /// <summary>
    /// Отпечаток обнаруженных источников истории отчётов действующего профиля: каталоги, в
    /// которых лежит session-reports.json этого профиля. Содержимое файлов не входит, поэтому
    /// новая сессия в уже выбранном каталоге не сбрасывает выбор.
    /// </summary>
    private string ReportSourcesSignature(Guid profileId)
    {
        var parts = new List<string>();
        foreach (string dir in _directories)
        {
            if (IsReportSource(dir, profileId)) parts.Add(dir.ToLowerInvariant());
        }
        parts.Sort(StringComparer.Ordinal);
        return string.Join("|", parts);
    }

    private string? RememberedReportSource(AppSettings settings)
    {
        if (settings.ReportSource is not { } choice || settings.ProfileId == Guid.Empty) return null;
        if (choice.ProfileId != settings.ProfileId) return null;
        string? dir = _directories.FirstOrDefault(d => string.Equals(d, choice.Directory, StringComparison.OrdinalIgnoreCase));
        if (dir == null) return null;
        if (!string.Equals(choice.Signature, ReportSourcesSignature(settings.ProfileId), StringComparison.Ordinal)) return null;
        return dir;
    }

    /// <summary>
    /// Приводит историю отчётов каталогов действующего профиля в согласованное состояние:
    /// применяет запомненный выбор, переносит единственную историю того же профиля в основной
    /// каталог или сообщает о конфликте двух непустых историй. Возвращает false, только когда
    /// профиль из запасного каталога нельзя перенести в основной (конфликт или ошибка записи).
    /// </summary>
    private bool ResolveReports(AppSettings settings)
    {
        SelectedReportDirectory = null;
        ReportConflict = null;
        _conflictOther = null;
        if (settings.ProfileId != Guid.Empty && RememberedReportSource(settings) is { } remembered)
        {
            SelectedReportDirectory = remembered;
            return true;
        }
        if (_loadedDirectory == null || _directories.Count == 0) return true;
        string primary = _directories[0];
        if (!string.Equals(_loadedDirectory, primary, StringComparison.OrdinalIgnoreCase))
        {
            // Профиль пришёл из запасного каталога: его историю тянем в основной, как и раньше.
            if (!_directories.Contains(_loadedDirectory, StringComparer.OrdinalIgnoreCase)) return true;
            return StageReports(_loadedDirectory, primary, settings.ProfileId);
        }
        if (settings.ProfileId == Guid.Empty) return true;
        // Настройки уже в основном каталоге, но историю могли писать и в запасные каталоги:
        // проверяем их независимо от того, откуда пришли настройки.
        var others = new List<(string Dir, DateTime Stamp)>();
        foreach (string dir in _directories.Skip(1))
        {
            if (!IsReportSource(dir, settings.ProfileId) || ReportsCount(dir) == 0) continue;
            others.Add((dir, ReportsStamp(dir)));
        }
        if (others.Count == 0) return true;
        others.Sort((a, b) =>
        {
            int byStamp = b.Stamp.CompareTo(a.Stamp);
            return byStamp != 0 ? byStamp : _directories.IndexOf(a.Dir).CompareTo(_directories.IndexOf(b.Dir));
        });
        if (ReportsCount(primary) == 0)
        {
            // Основная история пуста, а у того же профиля есть готовая история в запасном
            // каталоге: переносим самую свежую, чтобы отчёты не пропадали из-за свежести настроек.
            var pick = others[0];
            if (!StageReports(pick.Dir, primary, settings.ProfileId)) return true;
            others.RemoveAt(0);
            if (others.Count == 0) return true;
        }
        // Две непустые истории одного профиля не смешиваем: выбор за пользователем.
        string other = others[0].Dir;
        SetReportConflict(Path.Combine(other, SessionAnalyzer.ReportsFileName), Path.Combine(primary, SessionAnalyzer.ReportsFileName));
        return true;
    }

    private bool StageReports(string source, string target, Guid profileId)
    {
        string from = Path.Combine(source, SessionAnalyzer.ReportsFileName);
        string to = Path.Combine(target, SessionAnalyzer.ReportsFileName);
        if (!File.Exists(from))
        {
            if (File.Exists(to))
            {
                SetReportConflict(from, to);
                return false;
            }
            return true;
        }
        try
        {
            string targetSettings = Path.Combine(target, FileName);
            if (File.Exists(targetSettings))
            {
                var existing = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(targetSettings), Options);
                if (profileId == Guid.Empty || existing?.ProfileId != profileId)
                {
                    SetReportConflict(from, to);
                    return false;
                }
            }
            var bytes = File.ReadAllBytes(from);
            using var doc = JsonDocument.Parse(bytes);
            var reports = doc.RootElement.GetProperty("reports");
            if (reports.GetArrayLength() == 0 && !File.Exists(to)) return true;
            bool replaceEmpty = File.Exists(to);
            if (replaceEmpty)
            {
                var original = File.ReadAllBytes(to);
                if (bytes.SequenceEqual(original)) return true;
                using var other = JsonDocument.Parse(original);
                if (other.RootElement.GetProperty("reports").GetArrayLength() != 0)
                {
                    SetReportConflict(from, to);
                    return false;
                }
                File.Copy(to, to + "." + Guid.NewGuid().ToString("N") + ".bak");
            }
            Directory.CreateDirectory(target);
            string tmp = to + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(tmp, bytes);
                if (!File.ReadAllBytes(tmp).SequenceEqual(bytes)) throw new IOException(from);
                File.Move(tmp, to, replaceEmpty);
            }
            finally { File.Delete(tmp); }
            return true;
        }
        catch (Exception ex) { LastError = ex.Message; SetReportConflict(from, to); return false; }
    }

    public bool TryUsePrimary(AppSettings settings)
    {
        // Нечитаемый при запуске профиль не перекрываем даже копией запасного профиля:
        // это мог быть более новый файл пользователя, и заменить его можно только его решением.
        if (_unreadPath != null)
        {
            LastError = "settings file was not read at startup: " + _unreadPath;
            return false;
        }
        if (_loadedDirectory == null || _directories.Count == 0) return false;
        _activeSettings = settings;
        string primary = _directories[0];
        bool loadedIsPrimary = string.Equals(_loadedDirectory, primary, StringComparison.OrdinalIgnoreCase);
        LastSavePath = null;
        LastError = null;
        ReportConflict = null;
        _conflictOther = null;
        if (loadedIsPrimary)
        {
            // Раньше здесь был ранний выход, и история отчётов в запасных каталогах не
            // проверялась, если свежее по штампу оказались настройки основного каталога.
            ResolveReports(settings);
            return true;
        }
        string json;
        try { json = JsonSerializer.Serialize(settings, Options); }
        catch (Exception ex)
        {
            LastError = ex.Message;
            TryLog("сериализация: " + ex.Message);
            return false;
        }
        if (_directories.Contains(_loadedDirectory, StringComparer.OrdinalIgnoreCase) && !ResolveReports(settings)) return false;
        if (TrySaveTo(primary, json))
        {
            _loadedDirectory = primary;
            Diag($"профиль перенесён в основной каталог {primary} (был {LoadedFromPath})");
            return true;
        }
        Diag($"не удалось перенести профиль в основной каталог {primary}: {LastError}");
        return false;
    }

    /// <summary>
    /// Переносит из каталогов прежнего имени (SysPulse) историю игровых сессий и файлы
    /// восстановления питания/лимита ГП в действующий каталог PulseEye. settings.json переносит
    /// <see cref="TryUsePrimary"/>; старые файлы не удаляются и остаются резервной копией.
    /// </summary>
    public void MigrateLegacyFiles()
    {
        if (_directories.Count == 0 || _legacyDirectories.Count == 0) return;
        // Целевой каталог — тот, куда реально сохраняются настройки (загруженный или основной).
        string target = _directories.FirstOrDefault(d => string.Equals(d, _loadedDirectory, StringComparison.OrdinalIgnoreCase)) ?? _directories[0];
        foreach (string name in LegacyDataFiles)
        {
            string dest = Path.Combine(target, name);
            try { if (File.Exists(dest)) continue; } catch { continue; }
            foreach (string legacy in _legacyDirectories)
            {
                string src = Path.Combine(legacy, name);
                try
                {
                    if (!File.Exists(src)) continue;
                    Directory.CreateDirectory(target);
                    File.Copy(src, dest, overwrite: false);
                    Diag($"перенесён {name} из {src} в {dest}");
                    break;
                }
                catch (Exception ex) { TryLog($"не удалось перенести {src}: {ex.Message}"); }
            }
        }
    }

    /// <summary>Файл бывает кратко занят антивирусом или синхронизацией — это не повод сбрасывать настройки.</summary>
    private static string ReadWithRetry(string path)
    {
        for (int attempt = 1; ; attempt++)
        {
            try { return File.ReadAllText(path); }
            catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && attempt < 5) { Thread.Sleep(100 * attempt); }
        }
    }

    /// <summary>
    /// Читает настройки. Если испорчено отдельное значение (правка руками, файл от другой версии),
    /// теряется только оно, а не весь файл. Полностью нечитаемый файл — <see cref="JsonException"/>.
    /// </summary>
    internal static AppSettings Parse(string json, out List<string> dropped)
    {
        dropped = new List<string>();
        try
        {
            if (JsonSerializer.Deserialize<AppSettings>(json, Options) is { } whole) return whole;
            throw new JsonException("null");
        }
        catch (JsonException)
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (doc.RootElement.ValueKind != JsonValueKind.Object) throw;
            var result = new AppSettings();
            var known = typeof(AppSettings).GetProperties()
                .Where(p => p.SetMethod is { IsPublic: true } && !Attribute.IsDefined(p, typeof(System.Text.Json.Serialization.JsonIgnoreAttribute)))
                .ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
            foreach (var item in doc.RootElement.EnumerateObject())
            {
                if (!known.TryGetValue(item.Name, out var property)) continue;
                try { property.SetValue(result, item.Value.Deserialize(property.PropertyType, Options)); }
                catch (JsonException) { dropped.Add(item.Name); }
            }
            return result;
        }
    }

    private string BackUp(string path)
    {
        string copy = path + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        try { File.Copy(path, copy, overwrite: true); LastBackupPath = copy; return copy; }
        catch (Exception ex) { TryLog($"не удалось скопировать {path}: {ex.Message}"); return "—"; }
    }

    private readonly object _saveSync = new();
    private Task _pending = Task.CompletedTask;

    internal Task<bool> QueueSave(AppSettings snapshot)
    {
        lock (_saveSync)
        {
            var write = _pending.ContinueWith(_ => SaveCore(snapshot), CancellationToken.None,
                TaskContinuationOptions.None, TaskScheduler.Default);
            _pending = write;
            return write;
        }
    }

    public bool Save(AppSettings settings)
    {
        lock (_saveSync)
        {
            _pending.GetAwaiter().GetResult();
            return SaveCore(settings);
        }
    }

    private bool SaveCore(AppSettings settings)
    {
        LastSavePath = null;
        LastError = null;
        // Файл настроек не прочитался при запуске (повреждён или был занят): автосохранение
        // поверх него могло бы уничтожить более новые настройки пользователя. Все обычные
        // сохранения (включая выход из приложения и выход из Windows) блокируются до
        // перезапуска либо до явного решения пользователя (ForceSave).
        if (_unreadPath != null)
        {
            LastError = "settings file was not read at startup: " + _unreadPath;
            if (IsRealProfile()) Diag($"СОХРАНЕНИЕ ЗАБЛОКИРОВАНО: не прочитан при загрузке {_unreadPath}; pid={Environment.ProcessId}; стек: {StackSummary()}");
            return false;
        }
        // Штамп — единственный надёжный признак свежести профиля: время файла меняют
        // копирование, синхронизация и переустановка, а штамп меняется только при сохранении.
        if (settings.ProfileId == Guid.Empty) settings.ProfileId = Guid.NewGuid();
        var stamp = DateTime.UtcNow;
        string json;
        try
        {
            var copy = settings.Clone();
            copy.SavedAtUtc = stamp;
            json = JsonSerializer.Serialize(copy, Options);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            TryLog("сериализация: " + ex.Message);
            return false;
        }

        if (IsRealProfile())
            Diag($"СОХРАНЕНИЕ pid={Environment.ProcessId}; {Fingerprint(settings)}");

        foreach (var dir in SaveOrder())
        {
            if (SelectedReportDirectory == null && _loadedDirectory != null && _directories.Contains(_loadedDirectory, StringComparer.OrdinalIgnoreCase)
                && !string.Equals(dir, _loadedDirectory, StringComparison.OrdinalIgnoreCase)
                && !StageReports(_loadedDirectory, dir, settings.ProfileId))
            {
                LastError = ReportConflict;
                continue;
            }
            if (TrySaveTo(dir, json))
            {
                settings.SavedAtUtc = stamp;
                LastError = null;
                return true;
            }
        }
        if (IsRealProfile()) Diag($"СОХРАНЕНИЕ НЕ УДАЛОСЬ: {LastError}; {Fingerprint(settings)}");
        return false;
    }

    /// <summary>
    /// Явное сохранение текущих настроек поверх нечитаемого при запуске файла — только по
    /// действию пользователя (кнопка «Сохранить поверх»). Перед любой попыткой перезаписи
    /// создаются резервные копии заменяемых файлов; если копию сделать не удалось, запись не
    /// выполняется. После успеха профиль закрепляется в основном каталоге, блокировка снимается.
    /// </summary>
    public bool ForceSave(AppSettings settings)
    {
        lock (_saveSync)
        {
            _pending.GetAwaiter().GetResult();
            return ForceSaveCore(settings);
        }
    }

    private bool ForceSaveCore(AppSettings settings)
    {
        LastSavePath = null;
        LastError = null;
        LastBackupPath = null;
        if (_directories.Count == 0) return false;
        string primary = _directories[0];
        string dest = Path.Combine(primary, FileName);
        var targets = new List<string>();
        var backups = new List<string>();
        try { if (File.Exists(dest)) targets.Add(dest); } catch { }
        try { if (_unreadPath != null && File.Exists(_unreadPath) && !string.Equals(_unreadPath, dest, StringComparison.OrdinalIgnoreCase)) targets.Add(_unreadPath); } catch { }
        foreach (string target in targets)
        {
            string copy = BackUp(target);
            if (copy == "—")
            {
                LastError = "backup failed: " + target;
                if (IsRealProfile()) Diag($"СОХРАНЕНИЕ ПОВЕРХ ЗАБЛОКИРОВАНО: не удалось сделать копию {target}");
                return false;
            }
            backups.Add(copy);
        }
        if (settings.ProfileId == Guid.Empty) settings.ProfileId = Guid.NewGuid();
        var stamp = DateTime.UtcNow;
        string json;
        try
        {
            var copy = settings.Clone();
            copy.SavedAtUtc = stamp;
            json = JsonSerializer.Serialize(copy, Options);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            TryLog("сериализация: " + ex.Message);
            return false;
        }
        if (IsRealProfile()) Diag($"СОХРАНЕНИЕ ПОВЕРХ (с бэкапом): pid={Environment.ProcessId}; {Fingerprint(settings)}");
        if (!TrySaveTo(primary, json, allowFailedOverwrite: true))
        {
            // Копии уже лежат на диске: если запись не удалась, сохраняем путь к ним для сообщения.
            if (backups.Count > 0 && LastError != null) LastError += "; backup: " + string.Join("; ", backups);
            return false;
        }
        settings.SavedAtUtc = stamp;
        _loadedDirectory = primary;
        _unreadPath = null;
        _failedPaths.Remove(dest);
        LoadProblem = LocText.Empty;
        LoadedFromPath = dest;
        return true;
    }

    private bool TrySaveTo(string dir, string json, bool allowFailedOverwrite = false)
    {
        string tmp = Path.Combine(dir, FileName + "." + Environment.ProcessId + ".tmp");
        string dest = Path.Combine(dir, FileName);
        try
        {
            // Нечитаемый при запуске файл в этом каталоге не затираем даже через запасной
            // путь записи: сохраняемся в следующий доступный каталог, а этот профиль остаётся.
            if (!allowFailedOverwrite && _failedPaths.Contains(dest))
            {
                LastError = "file was not read at startup, refusing to overwrite: " + dest;
                if (IsRealProfile()) Diag($"СОХРАНЕНИЕ В {dest} ПРОПУЩЕНО: файл не прочитан при загрузке");
                return false;
            }
            Directory.CreateDirectory(dir);
            // Два экземпляра PulseEye (в том числе с разными PULSEEYE_INSTANCE_SUFFIX) не должны
            // одновременно менять один settings.json: запись сериализуется именованным мьютексом.
            // Не удалось взять мьютекс за 3 секунды — не теряем сохранение: пишем как раньше,
            // подмена файла атомарна.
            Mutex? gate = null;
            bool held = false;
            try
            {
                try { gate = new Mutex(false, SaveLockName(dir)); } catch { }
                if (gate != null)
                {
                    try { held = gate.WaitOne(3000); }
                    catch (AbandonedMutexException) { held = true; }
                    if (!held && IsRealProfile()) Diag($"СОХРАНЕНИЕ БЕЗ БЛОКИРОВКИ В {dest}: мьютекс не получен за 3 с");
                }
            // Пишем во временный файл в том же каталоге, затем атомарно заменяем основной:
            // сбой питания или закрытие окна посреди записи не оставит обрезанный JSON.
            File.WriteAllText(tmp, json, Utf8NoBom);
            // Диагностика: перед перезаписью сохраняем предыдущий профиль, чтобы при следующем
            // сбросе было видно, что именно было в файле до него.
            if (IsRealProfile() && (DateTime.UtcNow - _lastPrevCopyUtc).TotalSeconds >= 30)
            {
                try
                {
                    if (File.Exists(dest))
                    {
                        File.Copy(dest, Path.Combine(dir, "settings.prev.json"), overwrite: true);
                        _lastPrevCopyUtc = DateTime.UtcNow;
                    }
                }
                catch { }
            }
            File.Move(tmp, dest, overwrite: true);
            LastSavePath = dest;
            LastError = null;
            }
            finally
            {
                if (held && gate != null) try { gate.ReleaseMutex(); } catch { }
                try { gate?.Dispose(); } catch { }
            }
            return true;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            TryLog($"не удалось сохранить в {dir}: {ex.Message}");
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            return false;
        }
    }

    /// <summary>Имя мьютекса записи settings.json — одинаковое для всех процессов, пишущих в этот каталог.</summary>
    private static string SaveLockName(string dir)
    {
        string norm = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToLowerInvariant();
        byte[] hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(norm));
        return "Local\\PulseEye.SettingsSave." + Convert.ToHexString(hash, 0, 8);
    }

    /// <summary>Каталог, откуда прочитан профиль, пробуем первым; остальные — запасные.</summary>
    private IEnumerable<string> SaveOrder()
    {
        if (_loadedDirectory == null) return _directories;
        // Профиль прежнего имени только читаем: сохранения всегда уходят в каталоги PulseEye.
        if (_legacyDirectories.Contains(_loadedDirectory, StringComparer.OrdinalIgnoreCase)) return _directories;
        return new[] { _loadedDirectory }
            .Concat(_directories.Where(d => !string.Equals(d, _loadedDirectory, StringComparison.OrdinalIgnoreCase)));
    }

    // Журнал только для настоящего пользовательского профиля: тесты и изолированные
    // экземпляры (PULSEEYE_DATA_DIR) не должны засорять журнал и создавать резервные копии.
    private bool IsRealProfile()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PULSEEYE_DATA_DIR"))) return false;
            string primary = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PulseEye"));
            return _directories.Count > 0 && string.Equals(_directories[0], primary, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private static string Args() => string.Join(" ", Environment.GetCommandLineArgs().Skip(1));

    internal static string StackSummary()
    {
        var kept = new List<string>();
        foreach (string raw in Environment.StackTrace.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("at System.", StringComparison.Ordinal) || line.StartsWith("at System ", StringComparison.Ordinal)) continue;
            kept.Add(line);
            if (kept.Count >= 8) break;
        }
        return string.Join(" <- ", kept);
    }

    // Технический отпечаток профиля для журнала — имена полей намеренно латиницей,
    // чтобы его не путать с пользовательскими строками локализации.
    // PIN веб-панели сюда не входит: журнал и баг-репорт не должны раскрывать секрет.
    internal static string Fingerprint(AppSettings s) =>
        $"theme={s.Theme}/{s.Format}/{s.VerticalTheme}/{s.HorizontalTheme} ui={s.UiStyle} scale={s.Scale} opacity={s.BackgroundOpacity} "
        + $"compact={s.Compact}({s.CompactWidth}x{s.CompactHeight}) window={s.WindowWidth}x{s.WindowHeight}@{s.WindowLeft},{s.WindowTop} "
        + $"autoStart={s.AutoStart} clock={s.ShowClock} hid={s.ShowHidBattery} ping={s.PingEnabled}/{s.PingTargetHost} "
        + $"strip={s.TaskbarStripEnabled}/{s.TaskbarStripStyle}/{s.TaskbarStripCompact}/{s.TaskbarStripSyncWithWidget}/[{string.Join(",", s.TaskbarStripMetrics)}] widgetDisabled={s.WidgetDisabled} "
        + $"disabled=[{string.Join(",", s.DisabledMetrics)}] order={s.MetricOrder.Count} top={s.TopProcessCount} lang={s.Language} "
        + $"potato={s.PotatoMode} web={s.WebPanelEnabled}:{s.WebPanelPort} games={s.GameProfiles.Count}";

    /// <summary>Каталог диагностики изолированного экземпляра (PULSEEYE_DATA_DIR), иначе null.</summary>
    private static string? IsolatedLogDirectory()
    {
        try
        {
            string? custom = Environment.GetEnvironmentVariable("PULSEEYE_DATA_DIR");
            if (string.IsNullOrWhiteSpace(custom)) return null;
            return Path.GetFullPath(custom);
        }
        catch { return null; }
    }

    /// <summary>Диагностическая запись из приложения (например, о причине выхода).</summary>
    public static void Note(string message) => Diag(message);

    private static void TryLog(string message)
    {
        try
        {
            // Изолированный экземпляр пишет и резервный журнал в свой каталог, а не в общий TEMP.
            string log = IsolatedLogDirectory() is { } isolated
                ? Path.Combine(isolated, "PulseEye-settings.log")
                : Path.Combine(Path.GetTempPath(), "PulseEye-settings.log");
            File.AppendAllText(log, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}", Utf8NoBom);
        }
        catch { }
        Diag(message);
    }

    // Отдельный журнал рядом с autostart.log: TEMP у бут-процесса может быть недоступен,
    // а LocalAppData\PulseEye — тот каталог, куда пишет и автослужба.
    private static void Diag(string message)
    {
        try
        {
            string dir = IsolatedLogDirectory()
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PulseEye");
            Directory.CreateDirectory(dir);
            string log = Path.Combine(dir, "settings.log");
            try
            {
                var info = new FileInfo(log);
                if (info.Exists && info.Length > 64 * 1024) File.Delete(log);
            }
            catch { }
            File.AppendAllText(log, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}", Utf8NoBom);
        }
        catch { }
    }
}
