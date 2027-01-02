using System.IO;
using System.Runtime.InteropServices;

namespace PulseEye.Services;

public interface IPowerPlanSwitcher
{
    Guid? GetActiveScheme();
    bool SetActiveScheme(Guid scheme);
}

/// <summary>Переключатель схем электропитания Windows через powrprof.dll (без прав администратора).</summary>
public sealed class WindowsPowerPlanSwitcher : IPowerPlanSwitcher
{
    public static readonly Guid Balanced = new("381b4222-f694-41f0-9685-ff5bb260df2e");
    public static readonly Guid HighPerformance = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    public static readonly Guid UltimatePerformance = new("e9a42b02-d5df-448d-aa00-03f14749eb61");

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr activePolicyGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveScheme(IntPtr userRootPowerKey, ref Guid schemeGuid);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);

    public Guid? GetActiveScheme()
    {
        try
        {
            if (PowerGetActiveScheme(IntPtr.Zero, out IntPtr ptr) == 0 && ptr != IntPtr.Zero)
            {
                try { return Marshal.PtrToStructure<Guid>(ptr); }
                finally { LocalFree(ptr); }
            }
        }
        catch { }
        return null;
    }

    public bool SetActiveScheme(Guid scheme)
    {
        try
        {
            Guid g = scheme;
            return PowerSetActiveScheme(IntPtr.Zero, ref g) == 0;
        }
        catch { return false; }
    }

    public static Guid? ParsePlanKey(string? key) => (key ?? "").Trim().ToLowerInvariant() switch
    {
        "balanced" => Balanced,
        "high_performance" => HighPerformance,
        "ultimate" => UltimatePerformance,
        _ => null,
    };
}

/// <summary>
/// Помнит на диске, какую схему питания и какой лимит мощности GPU вернуть, если PulseEye закрылся посреди игры не по-хорошему.
/// Без этого Windows осталась бы на «Максимальной производительности» навсегда, а видеокарта — на игровом лимите до перезагрузки.
/// </summary>
public sealed class PowerPlanJournal
{
    private readonly string? _path;
    private readonly string? _limitPath;
    private readonly string[] _planPaths = Array.Empty<string>();
    private readonly string[] _limitPaths = Array.Empty<string>();

    public PowerPlanJournal(string? directory, IEnumerable<string>? fallbackDirectories = null)
    {
        var dirs = new List<string>();
        void Add(string? d)
        {
            if (!string.IsNullOrWhiteSpace(d) && !dirs.Contains(d, StringComparer.OrdinalIgnoreCase)) dirs.Add(d);
        }
        Add(directory);
        if (fallbackDirectories != null) foreach (string d in fallbackDirectories) Add(d);
        if (dirs.Count == 0) return;
        _planPaths = dirs.Select(d => Path.Combine(d, "power-plan.restore")).ToArray();
        _limitPaths = dirs.Select(d => Path.Combine(d, "gpu-power-limit.restore")).ToArray();
        _path = _planPaths[0];
        _limitPath = _limitPaths[0];
    }

    /// <summary>Лимит мощности GPU до игры, в процентах от штатного; null — возвращать нечего.</summary>
    public int? GpuPowerLimit => ReadLimit()?.Percent;

    internal PowerOrigin? ReadLimit()
    {
        foreach (string path in _limitPaths)
        {
            try
            {
                if (!File.Exists(path)) continue;
                string raw = File.ReadAllText(path);
                if (int.TryParse(raw, out int legacy) && legacy is > 0 and <= 200)
                    return new(legacy, 0, "");
                var value = System.Text.Json.JsonSerializer.Deserialize<PowerOrigin>(raw);
                if (value is { Milliwatts: > 0, Percent: >= 40 and <= 130, DeviceId.Length: > 0 })
                    return value;
            }
            catch { }
        }
        return null;
    }

    internal bool SaveLimit(PowerOrigin value) => value.Milliwatts == 0
        ? TrySetGpuPowerLimit(value.Percent)
        : _limitPath == null || TryWriteAtomic(_limitPath, System.Text.Json.JsonSerializer.Serialize(value));


    /// <summary>Запоминает исходный лимит (null — удаляет запись). false — журнал записать не удалось.</summary>
    public bool TrySetGpuPowerLimit(int? percent)
    {
        if (_limitPath == null) return true;
        if (percent is not int p)
        {
            bool all = true;
            foreach (string path in _limitPaths)
            {
                try { File.Delete(path); }
                catch { all = false; }
            }
            return all;
        }
        return TryWriteAtomic(_limitPath, p.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>Пишет через временный файл: сбой посреди записи не должен испортить журнал восстановления.</summary>
    private static bool TryWriteAtomic(string path, string text)
    {
        string tmp = path + "." + Environment.ProcessId + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(tmp, text, new System.Text.UTF8Encoding(false));
            File.Move(tmp, path, overwrite: true);
            return true;
        }
        catch
        {
            try { File.Delete(tmp); } catch { }
            return false;
        }
    }

    public bool Remember(Guid original, Guid applied)
    {
        if (_path == null) return true;
        return TryWriteAtomic(_path, original.ToString("D") + "|" + applied.ToString("D"));
    }

    public bool Forget()
    {
        if (_path == null) return true;
        bool all = true;
        foreach (string path in _planPaths)
        {
            try { File.Delete(path); }
            catch { all = false; }
        }
        return all;
    }

    /// <summary>Возвращает схему, которая была до игры, если сейчас всё ещё включена та, что поставил PulseEye.</summary>
    public bool RecoverAfterCrash(IPowerPlanSwitcher power)
    {
        string? path = _planPaths.FirstOrDefault(File.Exists);
        if (path == null) return false;
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch
        {
            // Файл занят или временно недоступен — оставляем до следующего запуска.
            SettingsService.Note("журнал схемы питания: файл не прочитан, повтор при следующем запуске");
            return false;
        }
        string[] parts = text.Split('|');
        if (parts.Length != 2 || !Guid.TryParse(parts[0], out var original) || !Guid.TryParse(parts[1].Trim(), out var applied))
        {
            SettingsService.Note("журнал схемы питания: файл повреждён и удалён");
            Forget();
            return false;
        }
        Guid? active;
        try { active = power.GetActiveScheme(); }
        catch { active = null; }
        if (active is null)
        {
            // Windows не сообщила схему — судить, наша ли она, нельзя; журнал остаётся для повтора.
            SettingsService.Note("журнал схемы питания: не удалось определить активную схему, повтор при следующем запуске");
            return false;
        }
        if (active != applied)
        {
            // Схему уже сменили (пользователь или другая программа) — возвращать нечего, журнал устарел.
            Forget();
            return false;
        }
        bool restored;
        try { restored = power.SetActiveScheme(original); }
        catch { restored = false; }
        if (!restored)
        {
            // Не удалось вернуть прежнюю схему — журнал остаётся, попытка повторится при следующем запуске.
            SettingsService.Note("журнал схемы питания: не удалось вернуть прежнюю схему, повтор при следующем запуске");
            return false;
        }
        Forget();
        return true;
    }
}

/// <summary>Отличает игру от прочих программ, которые выводят кадры: игра занимает весь монитор.</summary>
public static class GameWindowProbe
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public Native.RECT Monitor; public Native.RECT Work; public uint Flags; }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    // Имя процесса переднего плана нужно раз в несколько секунд, а не каждый тик: кэшируем по PID.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (string? Name, long Until)> _names = new();

    private static string? NameOf(int pid)
    {
        long now = Environment.TickCount64;
        if (_names.TryGetValue(pid, out var cached) && now < cached.Until) return cached.Name;
        string? name;
        try { using var process = System.Diagnostics.Process.GetProcessById(pid); name = process.ProcessName; }
        catch { name = null; }
        if (_names.Count > 64) _names.Clear();
        _names[pid] = (name, now + (name == null ? 1000 : 5000));
        return name;
    }

    /// <summary>true — программа с таким именем сейчас на переднем плане и закрывает монитор целиком (в том числе «окно без рамки»).</summary>
    public static bool IsFullscreenForeground(string processName)
    {
        try
        {
            IntPtr window = GetForegroundWindow();
            if (window == IntPtr.Zero || !Native.GetWindowRect(window, out var r)) return false;
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(MonitorFromWindow(window, 2), ref info)) return false;
            if (r.Left > info.Monitor.Left || r.Top > info.Monitor.Top || r.Right < info.Monitor.Right || r.Bottom < info.Monitor.Bottom) return false;
            GetWindowThreadProcessId(window, out uint pid);
            string? name = NameOf((int)pid);
            return name != null && string.Equals(name, GameProfileService.CleanName(processName), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }
}

/// <summary>Что нужно изменить в программе. null — это поле не трогать.</summary>
public sealed record ProfileAction(
    bool IsEnteringGame,
    string GameName,
    LocText ProfileName,
    bool? SetCompact,
    bool? SetClickThrough,
    string? SetFanMode,
    int? SetGpuPowerLimitPercent,
    bool RestoreStockPowerLimit,
    string? SetPowerPlan)
{
    internal PowerOrigin? Origin { get; init; }
    internal bool Returning { get; init; }
}

internal sealed record PowerOrigin(int Percent, int Milliwatts, string DeviceId)
{
    internal static int Mw(double watts) => (int)Math.Round(watts * 1000);
    internal bool Matches(SensorSnapshot s) => Milliwatts == 0
        ? MonitorService.CurrentPowerLimitPercent(s) == Percent
        : s.GpuDeviceId == DeviceId && Mw(s.GpuPowerLimitW) == Milliwatts;

    internal bool CanReturn(SensorSnapshot s)
    {
        if (Percent is < 40 or > 130 || s.GpuPowerDefaultW <= 0) return false;
        if (Milliwatts == 0) return true; // old percentage-only journal
        double watts = Milliwatts / 1000.0;
        return DeviceId == s.GpuDeviceId && watts >= s.GpuPowerDefaultW * .4 && watts <= s.GpuPowerDefaultW * 1.3
            && s.GpuPowerMinW > 0 && s.GpuPowerMinW <= watts && watts <= s.GpuPowerMaxW;
    }
}

/// <summary>
/// Автоматические профили под игры:
/// при запуске игры (по PresentMon / FpsLabel) применяет выбранный режим виджета, кулеров, Power Limit и схемы питания;
/// после выхода из игры (с паузой защиты от Alt-Tab) возвращает исходное состояние.
/// Каждое поле ведётся отдельно: исходное значение запоминается, когда профиль меняет его впервые, и возвращается,
/// как только ни один действующий профиль его больше не задаёт. Ручной выбор пользователя во время игры не откатывается.
/// </summary>
public sealed class GameProfileService : IDisposable
{
    /// <summary>Имя встроенного профиля, собранного из быстрых настроек «для любой игры», — ключ словаря.</summary>
    public const string QuickProfileName = "Авто-режим игры";
    private const string QuickProfileId = "\0quick";

    /// <summary>Сколько незнакомая программа должна занимать весь экран, чтобы считаться игрой.</summary>
    private static readonly TimeSpan GenericEnterDelay = TimeSpan.FromSeconds(4);

    private readonly IPowerPlanSwitcher _power;
    private readonly PowerPlanJournal _journal;
    private readonly Func<DateTime> _clock;
    private readonly Func<string, bool>? _looksLikeGame;
    private readonly Func<string>? _currentFanMode;
    private readonly TimeSpan _exitGrace;
    private readonly object _sync = new();

    private string? _activeGame;
    private string? _activeProfileId;
    private LocText _activeProfileName;
    private LocText _warning;
    private GameProfileConfig _target = new();
    private DateTime _lastGameSeenUtc = DateTime.MinValue;
    private string? _candidate;
    private DateTime _candidateSinceUtc;
    private bool _closed;

    // Состояние «до игры» по каждому полю; Changed — значение сейчас держит профиль.
    private bool _compactChanged, _prevCompact;
    private bool _clickThroughChanged, _prevClickThrough;
    private bool _fanChanged;
    private string _prevFanMode = "auto";
    private bool _powerLimitChanged;
    private PowerOrigin? _origin;
    private int? _prevPowerLimit;
    private int? _returningLimit;   // лимит уже возвращаем, но видеокарта его ещё не подтвердила
    private bool _recoverLimit;     // прошлый запуск оборвался посреди игры
    private const int MaxReturnAttempts = 3;
    private static readonly TimeSpan ReturnRetryDelay = TimeSpan.FromSeconds(5);
    private int _returnAttempts;    // сколько команд возврата лимита уже выдано с начала цикла возврата
    private DateTime _nextReturnAttemptUtc = DateTime.MinValue;
    private bool _planChanged;
    private Guid _prevPlan, _appliedPlan;
    private bool _planRestoreWarned;

    public string? ActiveGame { get { lock (_sync) return _activeGame; } }
    public LocText ActiveProfileName { get { lock (_sync) return _activeProfileName; } }
    /// <summary>Почему часть профиля не сработала (например, на этом компьютере нет выбранной схемы питания).</summary>
    public LocText Warning { get { lock (_sync) return _warning; } }
    /// <summary>Режим кулера сейчас задаёт профиль игры, а не сохранённые настройки.</summary>
    public bool OverridesFan { get { lock (_sync) return _fanChanged; } }

    /// <param name="looksLikeGame">Проверка для общих профилей («*» и быстрые настройки): похожа ли программа на игру. null — верить любой.</param>
    /// <param name="currentFanMode">Действующий режим кулера GPU. null — брать сохранённый в настройках.</param>
    public GameProfileService(IPowerPlanSwitcher? power = null, TimeSpan? exitGrace = null, Func<DateTime>? clock = null,
        Func<string, bool>? looksLikeGame = null, Func<string>? currentFanMode = null, PowerPlanJournal? journal = null)
    {
        _power = power ?? new WindowsPowerPlanSwitcher();
        _exitGrace = exitGrace ?? TimeSpan.FromSeconds(5);
        _clock = clock ?? (() => DateTime.UtcNow);
        _looksLikeGame = looksLikeGame;
        _currentFanMode = currentFanMode;
        _journal = journal ?? new PowerPlanJournal(null);
        _journal.RecoverAfterCrash(_power);
        _origin = _journal.ReadLimit();
        _returningLimit = _origin?.Percent;
        _recoverLimit = _returningLimit.HasValue;
    }

    /// <summary>
    /// Следит за возвратом лимита мощности. После аварийного завершения отдаёт команду вернуть его; обычный возврат
    /// считает законченным, только когда видеокарта сообщила прежнее значение: без помощника он откладывается.
    /// </summary>
    private ProfileAction? TrackReturningLimitLocked(SensorSnapshot snapshot)
    {
        if (_returningLimit is not int before || MonitorService.CurrentPowerLimitPercent(snapshot) is not int now) return null;
        if (_origin == null || !_origin.CanReturn(snapshot))
        {
            _warning = "Точный возврат лимита GPU невозможен";
            return null;
        }
        // После перезагрузки видеокарта сама возвращается к 100% — тогда восстанавливать нечего.
        // Совпадение с сохранённым значением — только точное (устройство и мВт), без округления процентов.
        if (_origin.Matches(snapshot) || _recoverLimit && now == 100)
        {
            ClearPowerJournal();
            return null;
        }
        // Возврат не подтверждён: повторяем ограниченное число раз с паузой, каждый раз сверяясь со свежим снимком.
        DateTime nowUtc = _clock();
        if (nowUtc < _nextReturnAttemptUtc) return null;
        if (_returnAttempts >= MaxReturnAttempts)
        {
            if (_warning.IsEmpty) _warning = "Не удалось вернуть лимит мощности GPU — PulseEye попробует снова при следующем запуске.";
            return null;
        }
        _returnAttempts++;
        _nextReturnAttemptUtc = nowUtc + ReturnRetryDelay;
        return ReturnPowerActionLocked(before, _origin);
    }

    private static ProfileAction ReturnPowerActionLocked(int before, PowerOrigin origin) =>
        new(false, "", LocText.Empty, null, null, null, before == 100 ? null : before, before == 100, null)
        { Origin = origin, Returning = true };

    /// <summary>Лимит мощности вернулся к значению до игры: помнить его больше не нужно.</summary>
    // Compatibility for callers with no readback. They cannot acknowledge a versioned journal.
    public void ConfirmPowerLimitReturned()
    {
        lock (_sync) { if (_origin?.Milliwatts == 0) ClearPowerJournal(); }
    }

    internal void ConfirmReadback(PowerOrigin? origin)
    {
        lock (_sync) { if (origin != null && origin == _origin) ClearPowerJournal(); }
    }

    private void ClearPowerJournal()
    {
        lock (_sync)
        {
            if (_powerLimitChanged) return;
            if (!_journal.TrySetGpuPowerLimit(null))
            {
                SettingsService.Note("журнал лимита мощности: файл не удалён, повтор при следующем запуске");
                return;
            }
            _returningLimit = null;
            _origin = null;
            _returnAttempts = 0;
            _nextReturnAttemptUtc = DateTime.MinValue;
            _recoverLimit = false;
        }
    }

    /// <summary>Оценивает текущий снимок и возвращает действие, если нужно применить, сменить или откатить профиль.</summary>
    public ProfileAction? Evaluate(SensorSnapshot snapshot, AppSettings settings)
    {
        lock (_sync)
        {
            if (_closed) return null;
            if (TrackReturningLimitLocked(snapshot) is { } recovery) return recovery;
            if (!settings.GameProfilesEnabled) return RestoreLocked();

            DateTime now = _clock();
            string game = "";
            if (snapshot.FpsOk && FpsTracker.IsGameActivity(snapshot.FpsLabel)) game = CleanName(snapshot.FpsLabel);
            // Наблюдение прервалось (окно игры свёрнуто, счётчик кадров недоступен): накопленное
            // кандидатом время общей игры больше не считается непрерывным.
            else _candidate = null;
            var profile = game.Length > 0 ? MatchProfile(game, settings) : null;
            if (profile != null && !AdmitLocked(game, profile, now)) profile = null;

            if (profile == null)
            {
                if (_activeProfileId == null) return null;
                // Профиль этой игры удалили или выключили — откатываем сразу; иначе это может быть Alt-Tab.
                bool sameGame = game.Length > 0 && string.Equals(game, _activeGame, StringComparison.OrdinalIgnoreCase);
                return sameGame || now - _lastGameSeenUtc >= _exitGrace ? RestoreLocked() : null;
            }

            _lastGameSeenUtc = now;
            _activeGame = game;
            string id = ProfileId(profile);
            bool switched = !string.Equals(id, _activeProfileId, StringComparison.OrdinalIgnoreCase);
            if (!switched && SameTargets(profile, _target)) return null;

            _activeProfileId = id;
            _activeProfileName = string.IsNullOrWhiteSpace(profile.Name) ? new LocText("{0}", profile.MatchProcess.Trim()) : DisplayName(profile);
            return TransitionLocked(profile, switched, snapshot, settings);
        }
    }

    /// <summary>Общий профиль включается, только если программа похожа на игру; действующий продолжает работать без проверки.</summary>
    private bool AdmitLocked(string game, GameProfileConfig profile, DateTime now)
    {
        if (!IsGeneric(profile) || _looksLikeGame == null) return true;
        if (_activeProfileId != null && string.Equals(game, _activeGame, StringComparison.OrdinalIgnoreCase)) return true;
        if (!_looksLikeGame(game)) { _candidate = null; return false; }
        if (!string.Equals(_candidate, game, StringComparison.OrdinalIgnoreCase))
        {
            _candidate = game;
            _candidateSinceUtc = now;
        }
        return now - _candidateSinceUtc >= GenericEnterDelay;
    }

    /// <summary>Возвращает исходные значения Compact / ClickThrough до входа в игру, если профиль их временно переопределил.</summary>
    public bool TryGetPreGameUiState(out bool? prevCompact, out bool? prevClickThrough)
    {
        lock (_sync)
        {
            prevCompact = _compactChanged ? _prevCompact : null;
            prevClickThrough = _clickThroughChanged ? _prevClickThrough : null;
            return _compactChanged || _clickThroughChanged;
        }
    }

    /// <summary>Пользователь сам изменил значение во время игры: уважаем его выбор и после выхода ничего не возвращаем.</summary>
    public void NotifyManualUiChange(bool? compact = null, bool? clickThrough = null, bool fan = false, bool powerLimit = false)
    {
        lock (_sync)
        {
            if (compact.HasValue) _compactChanged = false;
            if (clickThrough.HasValue) _clickThroughChanged = false;
            if (fan) _fanChanged = false;
            if (powerLimit)
            {
                _powerLimitChanged = _recoverLimit = false;
                ClearPowerJournal();
            }
        }
    }

    /// <summary>Откат при выходе из программы. После вызова профили больше не включаются.</summary>
    public ProfileAction? ForceRestore(AppSettings settings)
    {
        lock (_sync)
        {
            _closed = true;
            var restore = RestoreLocked();
            if (restore != null) return restore;
            // Выход из программы — последняя попытка вернуть лимит, который не подтвердил ни профиль, ни прошлый запуск.
            if (_returningLimit is int before && _origin != null)
            {
                _returnAttempts++;
                _nextReturnAttemptUtc = _clock() + ReturnRetryDelay;
                return ReturnPowerActionLocked(before, _origin);
            }
            return null;
        }
    }

    /// <summary>Имя процесса без пути-хвоста «.exe» и лишних пробелов.</summary>
    public static string CleanName(string? name)
    {
        string clean = (name ?? "").Trim().Trim('"').Trim();
        return clean.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? clean[..^4].Trim() : clean;
    }

    /// <summary>В одном профиле можно перечислить несколько программ через запятую или точку с запятой.</summary>
    private static IEnumerable<string> Names(GameProfileConfig p) =>
        (p.MatchProcess ?? "").Split(',', ';').Select(CleanName).Where(n => n.Length > 0);

    private static bool IsGeneric(GameProfileConfig p) => p.MatchProcess == QuickProfileId || Names(p).Contains("*");

    private static string ProfileId(GameProfileConfig p) => string.Join(',', Names(p));

    /// <summary>Название профиля: встроенное переводится, а данное пользователем показывается как есть.</summary>
    private static LocText DisplayName(GameProfileConfig p) =>
        p.MatchProcess == QuickProfileId ? new LocText(QuickProfileName) : new LocText("{0}", p.Name.Trim());

    public static GameProfileConfig? MatchProfile(string gameName, AppSettings settings)
    {
        string clean = CleanName(gameName);
        if (clean.Length == 0) return null;

        // Интерфейс не правит список на месте, а подменяет его новым, поэтому перебор здесь безопасен.
        var profiles = (settings.GameProfiles ?? new()).Where(p => p is { Enabled: true }).ToArray();

        // 1) Профиль под конкретную игру. 2) Свой профиль «*». 3) Быстрые настройки «для любой игры».
        return profiles.FirstOrDefault(p => Names(p).Any(n => n != "*" && string.Equals(n, clean, StringComparison.OrdinalIgnoreCase)))
            ?? profiles.FirstOrDefault(p => Names(p).Contains("*"))
            ?? QuickProfile(settings);
    }

    private static GameProfileConfig? QuickProfile(AppSettings s)
    {
        if (!s.AutoGameCompact && !s.AutoGameClickThrough && string.IsNullOrWhiteSpace(s.AutoGameFanMode) && string.IsNullOrWhiteSpace(s.AutoGamePowerPlan))
            return null;
        return new GameProfileConfig
        {
            Name = QuickProfileName,
            MatchProcess = QuickProfileId,
            SwitchToCompact = s.AutoGameCompact ? true : null,
            ClickThrough = s.AutoGameClickThrough ? true : null,
            FanMode = s.AutoGameFanMode,
            WindowsPowerPlan = s.AutoGamePowerPlan,
        };
    }

    private static string Key(string? value) => (value ?? "").Trim().ToLowerInvariant();

    private static bool SameTargets(GameProfileConfig a, GameProfileConfig b) =>
        a.SwitchToCompact == b.SwitchToCompact && a.ClickThrough == b.ClickThrough && Key(a.FanMode) == Key(b.FanMode)
        && a.GpuPowerLimitPercent == b.GpuPowerLimitPercent && Key(a.WindowsPowerPlan) == Key(b.WindowsPowerPlan);

    private ProfileAction? RestoreLocked()
    {
        _candidate = null;
        if (_activeProfileId == null) return null;
        var action = TransitionLocked(null, switched: true, null, null);
        _activeProfileId = null;
        _activeGame = null;
        _activeProfileName = LocText.Empty;
        return action;
    }

    /// <summary>
    /// Переход к профилю <paramref name="p"/> (null — выход из игры). <paramref name="switched"/>=false — тот же профиль отредактировали:
    /// применяются только изменённые поля, чтобы не отменить то, что пользователь уже переключил вручную.
    /// </summary>
    private ProfileAction TransitionLocked(GameProfileConfig? p, bool switched, SensorSnapshot? s, AppSettings? settings)
    {
        _warning = LocText.Empty;
        var old = _target;
        _target = p == null ? new GameProfileConfig() : new GameProfileConfig
        {
            SwitchToCompact = p.SwitchToCompact, ClickThrough = p.ClickThrough, FanMode = Key(p.FanMode),
            GpuPowerLimitPercent = p.GpuPowerLimitPercent, WindowsPowerPlan = Key(p.WindowsPowerPlan),
        };

        bool? compact = null;
        if (switched || _target.SwitchToCompact != old.SwitchToCompact)
        {
            if (_target.SwitchToCompact is bool wanted)
            {
                if (!_compactChanged) { _prevCompact = settings!.Compact; _compactChanged = true; }
                compact = wanted;
            }
            else if (_compactChanged) { compact = _prevCompact; _compactChanged = false; }
        }

        bool? clickThrough = null;
        if (switched || _target.ClickThrough != old.ClickThrough)
        {
            if (_target.ClickThrough is bool wanted)
            {
                if (!_clickThroughChanged) { _prevClickThrough = settings!.ClickThrough; _clickThroughChanged = true; }
                clickThrough = wanted;
            }
            else if (_clickThroughChanged) { clickThrough = _prevClickThrough; _clickThroughChanged = false; }
        }

        string? fanMode = null;
        if (switched || _target.FanMode != old.FanMode)
        {
            if (_target.FanMode.Length > 0)
            {
                if (!_fanChanged) { _prevFanMode = Key(_currentFanMode?.Invoke() ?? settings!.FanMode); _fanChanged = true; }
                fanMode = _target.FanMode;
            }
            else if (_fanChanged) { fanMode = _prevFanMode.Length > 0 ? _prevFanMode : "auto"; _fanChanged = false; }
        }

        int? powerLimit = null;
        bool stockLimit = false;
        if (switched || _target.GpuPowerLimitPercent != old.GpuPowerLimitPercent)
        {
            if (_target.GpuPowerLimitPercent is int wanted)
            {
                if (!_powerLimitChanged)
                {
                    // Прежний возврат мог ещё не дойти до видеокарты: тогда её текущий лимит — игровой, а не исходный.
                    int? source = _returningLimit ?? MonitorService.CurrentPowerLimitPercent(s!);
                    if (source is not int before)
                    {
                        // Исходный лимит неизвестен: подменять его 100% нельзя, иначе после игры останется чужое значение.
                        _warning = new LocText("Видеокарта не сообщает лимит мощности");
                    }
                    else if (before is < 40 or > 130 || (s!.GpuOk && string.IsNullOrWhiteSpace(s.GpuDeviceId))
                        || !(_origin ??= new PowerOrigin(before, s.GpuDeviceId.Length == 0 ? 0 : PowerOrigin.Mw(s.GpuPowerLimitW), s.GpuDeviceId)).CanReturn(s))
                    {
                        if (_returningLimit == null) _origin = null;
                        _warning = "Точный возврат лимита GPU невозможен";
                    }
                    else if (!_journal.SaveLimit(_origin))
                    {
                        if (_returningLimit == null) _origin = null;
                        _warning = new LocText("Не удалось записать журнал восстановления — изменение не применено.");
                    }
                    else
                    {
                        _prevPowerLimit = before;
                        _returningLimit = null;
                        _returnAttempts = 0;
                        _nextReturnAttemptUtc = DateTime.MinValue;
                        _powerLimitChanged = true;
                        powerLimit = wanted;
                    }
                }
                else if (_prevPowerLimit is int before)
                {
                    // Журнал обязан быть на диске до любой команды лимита: если файл пропал, пишем его снова.
                    if (_origin != null && _origin.CanReturn(s!) && (_journal.ReadLimit() == _origin || _journal.SaveLimit(_origin))) powerLimit = wanted;
                    else _warning = new LocText("Не удалось записать журнал восстановления — изменение не применено.");
                }
            }
            else if (_powerLimitChanged)
            {
                _powerLimitChanged = false;
                _returningLimit = _prevPowerLimit;
                // Первая попытка возврата уходит этим же действием, дальше — ограниченные повторы.
                _returnAttempts = 1;
                _nextReturnAttemptUtc = _clock() + ReturnRetryDelay;
                if (_prevPowerLimit is int before && before != 100) powerLimit = before;
                else stockLimit = true;
            }
        }

        string? plan = null;
        if (switched || _target.WindowsPowerPlan != old.WindowsPowerPlan) plan = SwitchPowerPlanLocked(_target.WindowsPowerPlan);

        return new ProfileAction(p != null, _activeGame ?? "", _activeProfileName, compact, clickThrough, fanMode, powerLimit, stockLimit, plan) { Origin = _origin, Returning = !_powerLimitChanged };
    }

    private string? SwitchPowerPlanLocked(string planKey)
    {
        if (WindowsPowerPlanSwitcher.ParsePlanKey(planKey) is not Guid wanted)
        {
            if (!_planChanged) return null;
            // Если схему за время игры сменил сам пользователь или другая программа, их выбор важнее.
            Guid? nowActive = _power.GetActiveScheme();
            if (nowActive is Guid now && now != _appliedPlan)
            {
                _planChanged = false;
                _planRestoreWarned = false;
                if (!_journal.Forget())
                    SettingsService.Note("журнал схемы питания: не удалось удалить файл журнала после смены схемы пользователем, файл будет очищен при следующем запуске");
                return null;
            }
            if (nowActive is Guid && _power.SetActiveScheme(_prevPlan))
            {
                _planChanged = false;
                _planRestoreWarned = false;
                if (!_journal.Forget())
                    SettingsService.Note("журнал схемы питания: не удалось удалить файл журнала после возврата прежней схемы, файл будет очищен при следующем запуске");
                return "restored";
            }
            // Не удалось вернуть схему (или Windows не сообщила её): журнал остаётся на диске,
            // _prevPlan сохраняется, попытка повторится при следующем переключении и после перезапуска.
            if (!_planRestoreWarned)
            {
                _planRestoreWarned = true;
                SettingsService.Note("журнал схемы питания: прежнюю схему пока вернуть не удалось, повтор при следующем запуске");
            }
            return null;
        }

        Guid? current = _power.GetActiveScheme();
        if (current is not Guid active)
        {
            _warning = "Windows не сообщила текущую схему питания, поэтому профиль её не меняет.";
            return null;
        }
        Guid original = _planChanged ? _prevPlan : active;
        // Запись на диск — до переключения: сбой между ними не должен оставить игровую схему навсегда.
        bool Persist(Guid scheme)
        {
            if (_journal.Remember(original, scheme)) return true;
            _warning = new LocText("Не удалось записать журнал восстановления — изменение не применено.");
            return false;
        }
        Guid applied = wanted;
        bool persisted = Persist(wanted);
        bool ok = persisted && _power.SetActiveScheme(wanted);
        if (!ok && persisted && wanted == WindowsPowerPlanSwitcher.UltimatePerformance)
        {
            applied = WindowsPowerPlanSwitcher.HighPerformance;
            persisted = Persist(applied);
            ok = persisted && _power.SetActiveScheme(applied);
        }
        if (!ok)
        {
            if (_warning.IsEmpty) _warning = "Выбранной схемы питания нет на этом компьютере — она не изменена.";
            bool restoredJournal = _planChanged ? _journal.Remember(_prevPlan, _appliedPlan) : _journal.Forget();
            if (!restoredJournal)
                SettingsService.Note("журнал схемы питания: не удалось восстановить прежнюю запись после неудачного переключения, файл будет очищен при следующем запуске");
            return null;
        }
        _prevPlan = original;
        _appliedPlan = applied;
        _planChanged = true;
        _planRestoreWarned = false;
        return planKey;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _closed = true;
            if (!_planChanged) return;
            try { SwitchPowerPlanLocked(""); } catch { }
        }
    }
}
