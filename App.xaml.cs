using System.Windows;
using System.Windows.Threading;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using PulseEye.Controls;
using PulseEye.Services;

namespace PulseEye;

public partial class App : Application
{
    private static readonly string InstanceSuffix = Environment.GetEnvironmentVariable("PULSEEYE_INSTANCE_SUFFIX") ?? "";
    private static readonly string MutexName = @"Local\PulseEye.SingleInstance" + InstanceSuffix;
    private static readonly string OpenEventName = @"Local\PulseEye.ShowSettings" + InstanceSuffix;
    private static readonly string ExitEventName = @"Local\PulseEye.Exit" + InstanceSuffix;
    /// <summary>Просит запущенную копию штатно выйти; так её закрывает программа удаления.</summary>
    private const string ExitArgument = "--exit";

    private readonly SettingsService _store = new();
    private Mutex? _mutex;
    private EventWaitHandle? _openEvent;
    private EventWaitHandle? _exitEvent;
    private MonitorService? _monitor;
    private MainWindow? _main;
    // Окно настроек пересоздаётся при смене языка, поэтому всегда берём актуальное из центра управления.
    private SettingsWindow? _settingsWindow => _controlCenter?.SettingsView;
    private ControlCenterWindow? _controlCenter;
    private TrayService? _tray;
    private HistoryJournal? _journal;
    private SessionAnalyzer? _sessions;
    private AlertService? _alerts;
    private GameProfileService? _profiles;
    private WebPanelServer? _webPanel;
    private TaskbarStripWindow? _taskbarStrip;
    private SnapshotRecorder? _recorder;
    private AppSettings _settings = new();
    // Помощник (--helper) и служебные запуски не читают настройки: их заводской объект нельзя сохранять поверх профиля пользователя.
    private bool _settingsLoaded;
    private bool _startupCompleted;
    private volatile bool _exiting;
    private int _uiUpdatePending;
    private DispatcherTimer? _saveTimer;
    // Последние значения, о которых профили игр уже знают: по разнице видно ручное переключение из любого окна.
    private bool _knownCompact;
    private bool _knownClickThrough;
    private (double? Left, double? Top)? _preGamePosition;
    private bool _helperAutoStarted;
    private WirelessBatteryService? _hidBatteries;
    private readonly HashSet<int> _firewallAttemptedPorts = new();
    private DispatcherTimer? _hidTimer;
    private IReadOnlyList<WirelessBatteryInfo> _hidSnapshot = Array.Empty<WirelessBatteryInfo>();
    private bool _hidPaused;

    /// <summary>События управления копией: только текущий пользователь, SYSTEM и администраторы.</summary>
    private static EventWaitHandle CreateLocalEvent(string name)
    {
        var security = new EventWaitHandleSecurity();
        SecurityIdentifier? user = WindowsIdentity.GetCurrent().User;
        if (user != null)
            security.AddAccessRule(new EventWaitHandleAccessRule(user, EventWaitHandleRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new EventWaitHandleAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), EventWaitHandleRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new EventWaitHandleAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), EventWaitHandleRights.FullControl, AccessControlType.Allow));
        return EventWaitHandleAcl.Create(false, EventResetMode.AutoReset, name, out _, security);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Length == 1 && e.Args[0] is AutoStartSwitch.EnableArgument or AutoStartSwitch.DisableArgument)
        {
            // Служебная команда установщика. Запись Windows и профиль меняются одной операцией:
            // при отказе сохранения профиля автозапуск возвращается к прежнему состоянию, а
            // установщик, увидев ненулевой код возврата, сообщает пользователю об отказе.
            // Профиль создаётся здесь же, поэтому первый интерактивный запуск увидит firstRun=false
            // и возьмёт сохранённый здесь выбор, не переспрашивая систему заново.
            bool enabled = e.Args[0] == AutoStartSwitch.EnableArgument;
            bool newUser = !_store.HasAnySavedSettings;
            var profile = _store.Load();
            if (newUser) profile.Language = Loc.FromSystem();
            if (_store.SaveBlocked)
            {
                AutoStartService.Log("installer: settings were not read at startup; autostart is unchanged");
                Shutdown(1);
                return;
            }
            var outcome = AutoStartSwitch.Apply(enabled, AutoStartService.IsEnabled, AutoStartService.SetEnabled,
                value => profile.AutoStart = value,
                () => _store.Save(profile), () => _store.LastError ?? "",
                message => AutoStartService.Log("installer: " + message));
            Shutdown(outcome.ExitCode);
            return;
        }
        if (e.Args.Any(a => string.Equals(a, HelperProtocol.HelperArgument, StringComparison.OrdinalIgnoreCase)))
        {
            // Повышенный помощник датчиков: без окна, без трея, только сбор телеметрии в канал.
            int code = SensorsHost.Run();
            Shutdown(code);
            return;
        }
        if (e.Args.Length > 0 && e.Args[0] is ScheduledTaskHelper.InstallArgument or ScheduledTaskHelper.RemoveArgument)
        {
            // Повышенный запуск на долю секунды: создать или удалить задачу Планировщика и сообщить результат кодом выхода.
            Shutdown(ScheduledTaskHelper.RunElevatedCommand(e.Args[0], e.Args.Length > 1 ? e.Args[1] : null));
            return;
        }
        if (e.Args.Any(a => string.Equals(a, ExitArgument, StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                using var running = EventWaitHandle.OpenExisting(ExitEventName);
                running.Set();
            }
            catch { /* запущенной копии нет */ }
            Shutdown();
            return;
        }
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) LogAppError("UnhandledException", ex);
            // Без помощника кулером управляет сама программа, и вернуть его после сбоя больше некому.
            try { _monitor?.ReleaseFanOnCrash(); } catch { }
        };

        _mutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // Уже запущен второй экземпляр — просим первый показать настройки.
            try
            {
                using var ev = EventWaitHandle.OpenExisting(OpenEventName);
                ev.Set();
            }
            catch { }
            Shutdown();
            return;
        }

        bool firstRun = !_store.HasAnySavedSettings;
        // Скачанный архив получает метку зоны Интернета. После первого подтверждения
        // снимаем её со своей папки, иначе Windows спрашивает снова при каждом запуске.
        ZoneUnblocker.TryClearOwnDirectory();
        _settings = _store.Load();
        _settingsLoaded = true;
        Themes.CenterStyle.Apply(_settings.CenterStyle);
        // Если профиль пришёл из запасного каталога (например, после сбоя записи в Roaming),
        // закрепляем его в основном: иначе сохранения уйдут в запасной файл, а после
        // перезагрузки старый файл в основном каталоге мог бы снова «перебить» свежий.
        _store.TryUsePrimary(_settings);
        if (_store.ReportConflict is { } conflict)
        {
            Loc.SetLanguage(_settings.Language);
            var answer = MessageBox.Show(Loc.T("Открыть отчёты из основной папки? «Нет» — из резервной.") + "\n\n" + conflict,
                Loc.T("Конфликт отчётов"), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            _store.SelectReports(answer == MessageBoxResult.Yes);
            if (_store.ReportConflict != null)
            {
                // Выбор не применён: без резервной копии нельзя гарантировать сохранность прежних
                // историй. Показываем причину; оригиналы не тронуты, можно повторить после запуска.
                MessageBox.Show(Loc.Format("Не удалось сохранить резервную копию отчётов: {0}", _store.LastError ?? ""),
                    Loc.T("Конфликт отчётов"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        // Переезд с прежнего имени приложения (SysPulse): переносим историю сессий и файлы
        // восстановления питания/лимита ГП в действующий каталог PulseEye. Старые файлы остаются.
        _store.MigrateLegacyFiles();
        ApplyPotatoProfile();
        // Первый запуск — на языке Windows, если он есть среди переводов; иначе по-английски.
        if (firstRun) _settings.Language = Loc.FromSystem();
        bool installerAutoStart = e.Args.Any(a => string.Equals(a, EnableAutoStartFlag, StringComparison.OrdinalIgnoreCase));
        // С этим аргументом программу запускает сам Windows через автозапуск.
        bool launchedByWindows = e.Args.Any(a => string.Equals(a, AutoStartService.AutostartArgument, StringComparison.OrdinalIgnoreCase));
        if (installerAutoStart)
        {
            // Выбор соответствующего пункта в установщике. Дальше состояние живёт в settings.json
            // и в штатном переключателе автозапуска, поэтому выключить его можно как обычно.
            _settings.AutoStart = true;
            _store.Save(_settings);
        }
        // Не просто читаем реестр: если автозапуск был включён, но запись не сохранилась,
        // восстанавливаем её (реестр или ярлык в папке автозагрузки).
        // Если файла настроек ещё нет (первый запуск или файл удалили), «выключено» — лишь значение
        // по умолчанию, а не выбор пользователя: берём состояние из системы, иначе запуск из Windows
        // сам удалял бы запись автозапуска. То же, если Windows только что запустил нас с аргументом
        // автозапуска. Если файл не прочитался, автозапуск не трогаем.
        bool savedAutoStart = _settings.AutoStart;
        bool osAutoStart = AutoStartService.IsEnabled();
        bool fromSystem = installerAutoStart || launchedByWindows;
        bool wantAutoStart = StartupAutoStart(savedAutoStart, firstRun, !_store.LoadProblem.IsEmpty,
            osAutoStart, installerAutoStart, launchedByWindows);
        _settings.AutoStart = fromSystem || _store.LoadProblem.IsEmpty
            ? AutoStartService.Reconcile(wantAutoStart) : osAutoStart;
        // Язык и принятое из системы состояние автозапуска запоминаем уже на первом запуске,
        // а также если Windows запустил нас, а в файле почему-то стояло «выключено».
        if (_store.LoadProblem.IsEmpty && (firstRun || (fromSystem && _settings.AutoStart != savedAutoStart)))
            _store.Save(_settings);
        Loc.SetLanguage(_settings.Language);
        _knownCompact = _settings.Compact;
        _knownClickThrough = _settings.ClickThrough;

        _openEvent = CreateLocalEvent(OpenEventName);
        _exitEvent = CreateLocalEvent(ExitEventName);
        StartInstanceListener(_openEvent, _exitEvent);

        if (!StartMonitor())
        {
            MessageBox.Show(Loc.T("PulseEye не смог запустить сбор показателей. Подробности — в файле crash.log:") + "\n" + CrashLogPath,
                "PulseEye", MessageBoxButton.OK, MessageBoxImage.Error);
            _exiting = true;
            Shutdown(1);
            return;
        }
        StartServices();

        _main = new MainWindow(_monitor!, _settings, SaveSoon);
        _tray = new TrayService();

        _main.UserMoved += () => _preGamePosition = null;
        _main.HotkeysUnavailable += taken => _tray?.ShowBalloon(Loc.T("Сочетание клавиш занято"),
            Loc.Format("Другая программа уже использует {0}. Выберите другое сочетание: Центр управления → Быстрые.", taken), warning: true);
        _main.SettingsRequested += ShowSettings;
        _main.ControlCenterRequested += ShowControlCenter;
        _main.ToggleClickThroughRequested += ToggleClickThrough;
        _main.ToggleCompactRequested += ToggleCompact;
        _main.BatteryToggleRequested += ToggleHidBattery;
        _main.ZoomStepRequested += ZoomStep;
        _main.GripResizeCompleted += () =>
        {
            _tray?.UpdateState(_settings);
            _settingsWindow?.SyncTogglesFromSettings();
        };
        _main.HiddenStateChanged += () =>
        {
            _tray?.UpdateState(_settings);
            _settingsWindow?.SyncTogglesFromSettings();
        };
        _main.ContextMenuRequested += () => _tray?.ShowMenuAtCursor();
        _main.Closed += (_, _) =>
        {
            if (!_exiting) ExitApplication();
        };

        _tray.SettingsRequested += ShowSettings;
        _tray.ToggleClickThroughRequested += ToggleClickThrough;
        _tray.ToggleAutoStartRequested += ToggleAutoStart;
        _tray.ToggleHideToTongueRequested += ToggleHiddenToTongue;
        _tray.ToggleTaskbarStripRequested += ToggleTaskbarStrip;
        _tray.CreateShortcutRequested += CreateDesktopShortcutFromTray;
        _tray.ControlCenterRequested += ShowControlCenter;
        _tray.ExitRequested += ExitApplication;

        _tray.Install(_settings, firstRun);
        if (!_settings.WidgetDisabled) _main.Show();
        SyncTaskbarStrip();
        if (!_store.LoadProblem.IsEmpty) _tray.ShowBalloon(Loc.T("Настройки PulseEye"), _store.LoadProblem, warning: true);
        if (e.Args.Any(a => string.Equals(a, UpdateService.UpdateFailedArgument, StringComparison.OrdinalIgnoreCase)))
            _tray.ShowBalloon(Loc.T("Обновление не установлено"), Loc.T("Установщик завершился с ошибкой, работает прежняя версия. Скачайте обновление вручную со страницы выпуска."), warning: true);

        // Всё медленное и запрос UAC — после первой отрисовки виджета.
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            // Самопочинка: ярлык, который ведёт на старую копию, перенастраивается. Удалённый пользователем не возвращаем.
            _ = Task.Run(() => { try { ShortcutService.RepairDesktopShortcut(); } catch { } });
            // FPS и температуры ЦП/платы/SSD недоступны без прав администратора.
            // Если такие показатели включены, один раз за запуск сами предлагаем UAC,
            // чтобы пользователю не приходилось вручную искать кнопку в настройках.
            TryAutoStartHelper();
        }));
        if (e.Args.Any(a => string.Equals(a, "--control-center", StringComparison.OrdinalIgnoreCase)))
            Dispatcher.BeginInvoke(new Action(ShowControlCenter));
        _startupCompleted = true;
    }

    private const string EnableAutoStartFlag = "--enable-autostart";

    /// <summary>Сбор показателей — единственное, без чего программа не имеет смысла. Одна повторная попытка после сбоя.</summary>
    private bool StartMonitor()
    {
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            MonitorService? monitor = null;
            try
            {
                monitor = new MonitorService();
                monitor.PotatoMode = _settings.PotatoMode;
                monitor.SetInterval(_settings.PotatoMode ? 1000 : _settings.PollIntervalMs);
                monitor.TopProcessCount = _settings.TopProcessCount;
                monitor.Network.Configure(_settings.PingTargetHost, _settings.PingEnabled);
                monitor.Helper.StateChanged += OnHelperStateChanged;
                monitor.Helper.AllowPawnIoInstall = _settings.PawnIoInstallAllowed;
                monitor.Updated += OnMonitorUpdated;
                // A5: если ручная команда лимита не получила подтверждения, профиль узнаёт о ней,
                // когда следующее чтение NVML покажет фактически применённое значение.
                monitor.ManualPowerLimitConfirmed += () => _profiles?.NotifyManualUiChange(powerLimit: true);
                monitor.Start();
                _monitor = monitor;
                return true;
            }
            catch (Exception ex)
            {
                LogAppError("OnStartup.Monitor #" + attempt, ex);
                try { monitor?.Dispose(); } catch { }
            }
        }
        return false;
    }

    /// <summary>Остальные службы независимы: сбой одной не должен отключать прочие.</summary>
    private void StartServices()
    {
        void Guard(string name, Action start)
        {
            try { start(); } catch (Exception ex) { LogAppError("OnStartup." + name, ex); }
        }
        Guard("History", EnsureHistory);
        Guard("Alerts", () =>
        {
            var alerts = new AlertService();
            alerts.AlertRaised += OnAlertRaised;
            _alerts = alerts;
        });
        Guard("GameProfiles", () => _profiles = new GameProfileService(looksLikeGame: GameWindowProbe.IsFullscreenForeground,
            currentFanMode: () => _monitor?.GpuFanMode ?? "auto", journal: new PowerPlanJournal(_store.DirectoryPath, _store.SaveDirectories)));
        Guard("WebPanel", () =>
        {
            _webPanel = new WebPanelServer();
            SyncWebPanel();
        });
        Guard("Fan", () =>
        {
            if (_settings.FanApplyOnStart && _settings.FanMode != "auto")
                _ = _monitor!.SetGpuFanPolicyAsync(GpuFanPolicy.From(_settings), waitForHelper: true);
        });
        Guard("Batteries", () =>
        {
            _hidBatteries = new WirelessBatteryService();
            _hidBatteries.Updated += OnHidBatteriesUpdated;
            _hidTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _hidTimer.Tick += async (_, _) => await RefreshHidBatteriesAsync();
            _hidTimer.Start();
            _ = RefreshHidBatteriesAsync();
        });
    }

    private void EnsureHistory()
    {
        if (_recorder != null) return;
        _journal ??= new HistoryJournal(TimeSpan.FromMinutes(Math.Clamp(_settings.HistoryMinutes, 1, 720)), TimeSpan.FromSeconds(1));
        _sessions ??= new SessionAnalyzer(20, TimeSpan.FromSeconds(15), _store.SelectedReportDirectory ?? _store.DirectoryPath, Math.Max(0.25, _settings.PollIntervalMs / 1000.0));
        _sessions.SetIgnoredApps(_settings.IgnoredSessionApps);
        _recorder = new SnapshotRecorder(_journal, _sessions);
    }

    private void SyncWebPanel()
    {
        if (_webPanel == null) return;
        if (!_settings.WebPanelEnabled)
        {
            if (_webPanel.IsRunning) _webPanel.Stop();
            return;
        }
        _webPanel.DefaultTheme = _settings.WebPanelTheme;
        if (!_webPanel.IsRunning || _webPanel.Port != _settings.WebPanelPort || _webPanel.LanAccess != _settings.WebPanelLanAccess
            || _webPanel.AccessToken != _settings.WebPanelToken)
        {
            if (_webPanel.Start(_settings.WebPanelPort, _settings.WebPanelLanAccess, _settings.WebPanelTheme, _settings.WebPanelToken)
                && _settings.WebPanelLanAccess)
                EnsureLanFirewallRuleOnce(_webPanel.Port);
        }
    }

    private void EnsureLanFirewallRuleOnce(int port)
    {
        lock (_firewallAttemptedPorts)
        {
            if (!_firewallAttemptedPorts.Add(port)) return;
        }
        _ = Task.Run(() =>
        {
            bool ok = LanFirewallService.EnsureRule(port);
            if (!ok)
                Dispatcher.BeginInvoke(new Action(() => _tray?.ShowBalloon(
                    Loc.T("Веб-панель недоступна с телефона"),
                    Loc.T("Windows Firewall блокирует входящее подключение. Разрешите PulseEye доступ к сети или запустите приложение от имени администратора и включите веб-панель ещё раз."),
                    warning: true)));
        });
    }

    private void StartInstanceListener(EventWaitHandle open, EventWaitHandle exit)
    {
        var thread = new Thread(() =>
        {
            try
            {
                while (WaitHandle.WaitAny(new WaitHandle[] { open, exit }) == 0)
                    Dispatcher.BeginInvoke(new Action(ShowSettings));
                Dispatcher.BeginInvoke(new Action(ExitApplication));
            }
            catch (ObjectDisposedException) { }
            catch { }
        })
        { IsBackground = true, Name = "PulseEye.OpenListener" };
        thread.Start();
    }

    private async Task RefreshHidBatteriesAsync()
    {
        try
        {
            if (_hidBatteries == null) return;
            // Заряд никто не показывает и не проверяет: устройства не опрашиваем и старые значения не держим.
            _hidPaused = !HidBatteriesNeeded();
            if (_hidPaused) _hidBatteries.Clear();
            else await _hidBatteries.RefreshAsync();
        }
        catch { /* беспроводная мышь спит или отсутствует — это не ошибка приложения */ }
    }

    private bool HidBatteriesNeeded() =>
        _settings.ShowHidBattery || _settings.AlertsEnabled || _webPanel?.IsRunning == true || _controlCenter != null;

    private void ResumeHidBatteries()
    {
        if (_hidPaused && HidBatteriesNeeded()) _ = RefreshHidBatteriesAsync();
    }

    private void OnHidBatteriesUpdated(IReadOnlyList<WirelessBatteryInfo> devices)
    {
        try
        {
            _hidSnapshot = devices;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_monitor?.Latest is { } latest) latest.WirelessBatteries = devices;
                _main?.NotifyWirelessBatteries();
                _controlCenter?.OnSnapshot(_monitor?.Latest ?? new SensorSnapshot { WirelessBatteries = devices });
            }));
        }
        catch { }
    }

    private void OnMonitorUpdated(SensorSnapshot s)
    {
        if (_exiting) return;
        s.WirelessBatteries = _hidSnapshot;
        // Каждая служба — сама по себе: ошибка в одной не должна останавливать остальные.
        try { _recorder?.Record(s); } catch (Exception ex) { LogAppErrorOnce("History", ex); }
        try { _alerts?.Evaluate(s, _settings); } catch (Exception ex) { LogAppErrorOnce("Alerts", ex); }
        try
        {
            var action = _profiles?.Evaluate(s, _settings);
            if (action != null) Dispatcher.BeginInvoke(new Action(() => ApplyGameProfileAction(action)));
        }
        catch (Exception ex) { LogAppErrorOnce("GameProfiles", ex); }
        try { _webPanel?.PublishSnapshot(s); } catch (Exception ex) { LogAppErrorOnce("WebPanel", ex); }

        // Если интерфейс занят, снимки не копятся в очереди: показываем только последний.
        if (Interlocked.Exchange(ref _uiUpdatePending, 1) != 0) return;
        try
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                Interlocked.Exchange(ref _uiUpdatePending, 0);
                if (_exiting || _monitor?.Latest is not { } latest) return;
                _tray?.UpdateMetric(latest, _settings);
                _controlCenter?.OnSnapshot(latest);
                _taskbarStrip?.UpdateSnapshot(latest);
            }));
        }
        catch { Interlocked.Exchange(ref _uiUpdatePending, 0); }
    }

    private void OnAlertRaised(AlertEvent ev)
    {
        try
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _tray?.ShowBalloon(ev.Title, ev.Message, warning: ev.Severity != AlertSeverity.Info);
            }));
        }
        catch { }
    }

    private void ApplyGameProfileAction(ProfileAction act)
    {
        if (_exiting) return;
        bool uiChanged = false;
        if (act.SetCompact is bool compact && _settings.Compact != compact)
        {
            // Полоска и полный виджет стоят в разных местах: до выхода из игры в файл пишется прежняя позиция.
            _preGamePosition = act.IsEnteringGame ? _preGamePosition ?? (_settings.WindowLeft, _settings.WindowTop) : _preGamePosition;
            _knownCompact = _settings.Compact = compact;
            uiChanged = true;
        }
        if (act.SetClickThrough is bool clickThrough && _settings.ClickThrough != clickThrough)
        {
            _knownClickThrough = _settings.ClickThrough = clickThrough;
            uiChanged = true;
        }
        if (!string.IsNullOrWhiteSpace(act.SetFanMode))
            _ = _monitor?.SetGpuFanPolicyAsync(GpuFanPolicy.From(_settings, act.SetFanMode), waitForHelper: true);
        if (act.SetGpuPowerLimitPercent.HasValue || act.RestoreStockPowerLimit)
        {
            var powerTask = _monitor?.ApplyProfilePowerAsync(act, waitForHelper: true);
            if (powerTask != null) _ = ReportPowerResultAsync(powerTask, act);
        }
        if (!uiChanged) return;
        // Прежнее место возвращается и при переходе из одной игры сразу в другую, если её профилю полоска не нужна.
        bool compactHeld = _profiles != null && _profiles.TryGetPreGameUiState(out bool? held, out _) && held.HasValue;
        if ((!act.IsEnteringGame || act.SetCompact.HasValue && !compactHeld) && _preGamePosition is { } before)
        {
            _settings.WindowLeft = before.Left;
            _settings.WindowTop = before.Top;
            _preGamePosition = null;
            _main?.RefreshFromSettings(restorePosition: true);
        }
        else _main?.RefreshFromSettings();
        _tray?.UpdateState(_settings);
        _settingsWindow?.SyncTogglesFromSettings();
        SaveSoon();
    }

    private string? _lastPowerWarningKey;

    /// <summary>
    /// Результат фоновой команды лимита мощности из профиля игры: отказ и неподтверждённый возврат показываем
    /// пользователю; одинаковые ошибки ограниченных повторов подряд не показываем повторно.
    /// </summary>
    private async Task ReportPowerResultAsync(Task<FanCommandResult> task, ProfileAction act)
    {
        FanCommandResult result;
        try { result = await task.ConfigureAwait(false); }
        catch (Exception ex) { result = new FanCommandResult(false, LocText.From(ex), null); }
        if (result.Ok)
        {
            if (act.Returning) _lastPowerWarningKey = null;
            return;
        }
        string message = result.Message.IsEmpty
            ? Loc.T(act.Returning ? "Видеокарта не подтвердила возврат лимита мощности." : "Видеокарта не подтвердила новое значение лимита мощности.")
            : result.Message.ToString();
        string key = (act.Returning ? "return|" : "apply|") + (act.Origin?.Milliwatts ?? act.SetGpuPowerLimitPercent ?? 0) + "|" + message;
        if (key == _lastPowerWarningKey) return;
        _lastPowerWarningKey = key;
        string title = Loc.T(act.Returning ? "Лимит мощности GPU не возвращён" : "Лимит мощности GPU не изменён");
        _ = Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_exiting) return;
            _tray?.ShowBalloon(title, message, warning: true);
        }));
    }

    private void ToggleTaskbarStrip()
    {
        // Пока виджет отключён, мини-полоска — единственный видимый элемент PulseEye.
        if (_settings.WidgetDisabled && _settings.TaskbarStripEnabled) return;
        _settings.TaskbarStripEnabled = !_settings.TaskbarStripEnabled;
        ApplySettings();
    }

    private void SyncTaskbarStrip()
    {
        if (_settings.TaskbarStripEnabled)
        {
            if (_taskbarStrip == null)
            {
                _taskbarStrip = new TaskbarStripWindow(_settings);
                _taskbarStrip.Clicked += ShowControlCenter;
            }
            if (!_taskbarStrip.IsVisible) _taskbarStrip.Show();
            _taskbarStrip.ApplySettings();
            if (_monitor?.Latest != null) _taskbarStrip.UpdateSnapshot(_monitor.Latest);
        }
        else if (_taskbarStrip != null)
        {
            try { _taskbarStrip.Close(); } catch { }
            _taskbarStrip = null;
        }
    }

    private void ShowControlCenter() => ShowControlCenter(0);

    private void ShowControlCenter(int tab)
    {
        if (_exiting || _monitor == null) return;
        if (_controlCenter == null)
        {
            EnsureHistory();
            _controlCenter = new ControlCenterWindow(_monitor, _journal!, _sessions!, _settings, ApplySettings, ShowSettings, () => _ = ToggleHelperAsync(), InstallUpdate, _alerts, _webPanel, _profiles, _store, ShowControlCenter);
            UpdateHelperUi();
            _controlCenter.Closed += (_, _) =>
            {
                _controlCenter = null;
            };
            _controlCenter.Show();
            _controlCenter.ShowTab(tab);
            ResumeHidBatteries();
        }
        else
        {
            if (_controlCenter.WindowState == WindowState.Minimized) _controlCenter.WindowState = WindowState.Normal;
            _controlCenter.Activate();
            _controlCenter.Focus();
            _controlCenter.ShowTab(tab);
        }
    }

    private void ShowSettings()
    {
        if (_exiting) return;
        ShowControlCenter(ControlCenterWindow.SettingsTabIndex);
    }

    private void ApplySettings()
    {
        ApplyPotatoProfile();
        _settings.Normalize();
        _sessions?.SetIgnoredApps(_settings.IgnoredSessionApps);
        Loc.SetLanguage(_settings.Language);
        NoticeManualUiChange();
        SaveSoon();
        _tray?.UpdateState(_settings);
        _main?.SyncWidgetVisibility();
        _main?.RefreshFromSettings();
        if (_monitor != null)
        {
            _monitor.PotatoMode = _settings.PotatoMode;
            _monitor.SetInterval(_settings.PotatoMode ? 1000 : _settings.PollIntervalMs);
            _monitor.TopProcessCount = _settings.TopProcessCount;
            _monitor.Network.Configure(_settings.PingTargetHost, _settings.PingEnabled);
        }
        _journal?.Resize(TimeSpan.FromMinutes(Math.Clamp(_settings.HistoryMinutes, 1, 720)));
        SyncWebPanel();
        ResumeHidBatteries();
        SyncTaskbarStrip();
        _tray?.UpdateMetric(_monitor?.Latest ?? new SensorSnapshot(), _settings);
        UpdateHelperUi();
        if (_monitor != null)
        {
            bool pawnIoChanged = _monitor.Helper.AllowPawnIoInstall != _settings.PawnIoInstallAllowed;
            _monitor.Helper.AllowPawnIoInstall = _settings.PawnIoInstallAllowed;
            if (pawnIoChanged && _monitor.Helper.IsActive) _ = RestartHelperAsync();
        }
        TryAutoStartHelper();
    }

    private void ApplyPotatoProfile()
    {
        if (_settings.PotatoMode)
        {
            if (_settings.PotatoSavedDisabledMetrics == null)
            {
                _settings.PotatoSavedDisabledMetrics = _settings.DisabledMetrics.ToList();
                _settings.PotatoSavedMetricOrder = _settings.MetricOrder.ToList();
            }
            // В облегчённом режиме оставляем только живой FPS, загрузки и температуры ЦП/ГП.
            var light = new[] { MetricKind.Fps, MetricKind.CpuLoad, MetricKind.CpuTemp, MetricKind.GpuLoad, MetricKind.GpuTemp };
            _settings.DisabledMetrics = Enum.GetNames<MetricKind>().Where(n => !light.Any(k => k.ToString() == n)).ToList();
            // Сохраняем выбранный пользователем порядок этих пяти метрик, остальные временно убираем.
            _settings.MetricOrder = _settings.MetricOrder.Concat(Enum.GetNames<MetricKind>()).Distinct()
                .Where(n => light.Any(k => k.ToString() == n)).ToList();
        }
        else if (_settings.PotatoSavedDisabledMetrics != null)
        {
            _settings.DisabledMetrics = _settings.PotatoSavedDisabledMetrics;
            if (_settings.PotatoSavedMetricOrder != null) _settings.MetricOrder = _settings.PotatoSavedMetricOrder;
            _settings.PotatoSavedDisabledMetrics = null;
            _settings.PotatoSavedMetricOrder = null;
        }
    }

    /// <summary>Пользователь переключил полоску или клик-сквозь сам (трей, клавиши, любое окно) — профиль игры это больше не откатывает.</summary>
    private void NoticeManualUiChange()
    {
        if (_settings.Compact != _knownCompact)
        {
            _knownCompact = _settings.Compact;
            _preGamePosition = null;
            _profiles?.NotifyManualUiChange(compact: _knownCompact);
        }
        if (_settings.ClickThrough != _knownClickThrough)
        {
            _knownClickThrough = _settings.ClickThrough;
            _profiles?.NotifyManualUiChange(clickThrough: _knownClickThrough);
        }
    }

    private void ToggleClickThrough()
    {
        _settings.ClickThrough = !_settings.ClickThrough;
        ApplySettings();
        _settingsWindow?.SyncTogglesFromSettings();
    }

    private void ToggleCompact()
    {
        _settings.Compact = !_settings.Compact;
        ApplySettings();
        _settingsWindow?.SyncTogglesFromSettings();
    }

    /// <summary>Кнопка батареи в компактной полоске: включает и выключает показ заряда HID-устройств.</summary>
    private void ToggleHidBattery()
    {
        _settings.ShowHidBattery = !_settings.ShowHidBattery;
        if (_settings.Compact)
        {
            // Без батареи полоска может быть уже; при включении возвращаем минимальную ширину,
            // при которой заряд гарантированно помещается и не пропадает при сжатии.
            double cw = _settings.CompactWidth ?? 400;
            if (_settings.ShowHidBattery) _settings.CompactWidth = Math.Max(cw, 400);
            else if (cw <= 400) _settings.CompactWidth = 320;
        }
        ApplySettings();
        _settingsWindow?.SyncTogglesFromSettings();
    }

    /// <summary>Шаг масштаба 5% (Ctrl + колесо или уголок окна).</summary>
    private void ZoomStep(int steps)
    {
        AdjustScale(steps * 5);
    }

    private void AdjustScale(double deltaPercent)
    {
        double next = Math.Round((_settings.Scale * 100.0 + deltaPercent) / 5.0) * 5.0 / 100.0;
        next = Math.Clamp(next, 0.60, 2.00);
        if (Math.Abs(next - _settings.Scale) < 1e-9) return;
        _settings.Scale = next;
        ApplySettings();
        _settingsWindow?.SyncTogglesFromSettings();
    }

    private void ToggleAutoStart()
    {
        bool wanted = !_settings.AutoStart;
        var snapshot = BuildSettingsSnapshot();
        snapshot.AutoStart = wanted;
        // Запись Windows и профиль меняются одной операцией: если профиль сохранить не удалось
        // (каталог недоступен, файл занят), автозапуск возвращается к прежнему состоянию, а
        // пользователь видит причину. Иначе следующий запуск молча отменил бы его выбор.
        var outcome = AutoStartSwitch.Apply(wanted, AutoStartService.IsEnabled, AutoStartService.SetEnabled,
            value => { _settings.AutoStart = value; snapshot.AutoStart = value; },
            () =>
            {
                _saveTimer?.Stop();
                bool ok = _store.Save(snapshot);
                if (ok && snapshot.SavedAtUtc is { } stamp &&
                    (_settings.SavedAtUtc == null || stamp > _settings.SavedAtUtc)) _settings.SavedAtUtc = stamp;
                return ok;
            },
            () => _store.LastError ?? "",
            message => AutoStartService.Log("switch: " + message));
        if (!outcome.Ok)
            _tray?.ShowBalloon(Loc.T("Автозапуск не изменён"), outcome.Error, warning: true);
        ApplySettings();
        _settingsWindow?.SyncTogglesFromSettings();
    }

    private void ToggleHiddenToTongue()
    {
        _main?.ToggleHiddenFromTray();
        _tray?.UpdateState(_settings);
        _settingsWindow?.SyncTogglesFromSettings();
    }

    private void CreateDesktopShortcutFromTray()
    {
        if (ShortcutService.TryCreateDesktopShortcut(out _, out string? error))
            _tray?.ShowBalloon(Loc.T("Ярлык создан"), Loc.T("Ярлык PulseEye создан на рабочем столе."));
        else
            _tray?.ShowBalloon(Loc.T("Не удалось создать ярлык"), error ?? "", warning: true);
    }

    private Task ToggleHelperAsync()
    {
        if (_monitor == null) return Task.CompletedTask;
        _helperAutoStarted = true;
        return ToggleHelperCoreAsync(_monitor.Helper);
    }

    private static bool NeedsHelper(AppSettings s) =>
        s.IsEnabled(MetricKind.Fps) || s.IsEnabled(MetricKind.CpuTemp) ||
        s.IsEnabled(MetricKind.SsdTemp) || s.IsEnabled(MetricKind.MoboTemp);

    private void TryAutoStartHelper()
    {
        if (_helperAutoStarted || _exiting || _monitor == null) return;
        if (!NeedsHelper(_settings)) return;
        _helperAutoStarted = true;
        var helper = _monitor.Helper;
        if (helper.IsActive || helper.IsConnected) return;
        _ = StartHelperQuietlyAsync(helper);
    }

    private async Task StartHelperQuietlyAsync(HelperClient helper)
    {
        try
        {
            await helper.StartAsync();
        }
        catch { }
        UpdateHelperUi();
    }

    private async Task ToggleHelperCoreAsync(HelperClient helper)
    {
        try
        {
            await helper.ToggleAsync();
        }
        catch { }
        UpdateHelperUi();
    }

    private async Task RestartHelperAsync()
    {
        if (_monitor == null) return;
        var helper = _monitor.Helper;
        try
        {
            await helper.StopAsync();
            for (int i = 0; i < 100 && helper.IsActive; i++) await Task.Delay(100);
            await helper.StartAsync();
        }
        catch { }
        UpdateHelperUi();
    }

    private void OnHelperStateChanged()
    {
        if (_exiting) return;
        try { Dispatcher.BeginInvoke(new Action(UpdateHelperUi)); } catch { }
    }

    private void UpdateHelperUi()
    {
        if (_settingsWindow == null || _monitor == null) return;
        var helper = _monitor.Helper;
        _settingsWindow.SetHelperState(helper.StatusText, active: helper.IsConnected, busy: helper.IsBusy);
    }

    /// <summary>Выключение или выход из Windows: успеть сохранить настройки, вернуть схему питания и кулеры.</summary>
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        base.OnSessionEnding(e);
        ExitApplication();
    }

    private void ExitApplication()
    {
        if (_exiting) return;
        _exiting = true;
        if (!_settingsLoaded)
        {
            // 28.12.2026: помощник (--helper) при завершении сеанса Windows попадал сюда со своим заводским
            // AppSettings и перезаписывал им профиль пользователя. Служебный процесс не читает настроек —
            // он не должен их и сохранять.
            try
            {
                SettingsService.Note($"ВЫХОД: служебный процесс pid={Environment.ProcessId}; args=[{string.Join(" ", Environment.GetCommandLineArgs().Skip(1))}] — настройки не сохраняются");
            }
            catch { }
            Shutdown();
            return;
        }
        try
        {
            SettingsService.Note($"ВЫХОД: ExitApplication pid={Environment.ProcessId}; args=[{string.Join(" ", Environment.GetCommandLineArgs().Skip(1))}]; "
                + $"профиль: {_settings.Theme}/{_settings.Format}/{_settings.VerticalTheme}/{_settings.HorizontalTheme} compact={_settings.Compact}({_settings.CompactWidth}x{_settings.CompactHeight}) "
                + $"окно@{_settings.WindowLeft},{_settings.WindowTop} авто={_settings.AutoStart}; стек: {SettingsService.StackSummary()}");
        }
        catch { }
        // Сначала останавливаем замеры: иначе запоздалый снимок снова включил бы профиль игры после отката.
        try { _monitor?.StopPolling(); } catch { }
        try { _sessions?.EndSession(); } catch { }
        try
        {
            if (_profiles?.ForceRestore(_settings) is { } restore)
            {
                if (restore.SetCompact is bool compact) _settings.Compact = compact;
                if (restore.SetClickThrough is bool clickThrough) _settings.ClickThrough = clickThrough;
                if (_preGamePosition is { } before) (_settings.WindowLeft, _settings.WindowTop) = before;
                // Кулер вернёт прошивке сам монитор при закрытии, а лимит мощности пережил бы выход — возвращаем явно.
                if (restore.SetGpuPowerLimitPercent.HasValue || restore.RestoreStockPowerLimit)
                {
                    var profiles = _profiles;
                    // Возврат лимита должен завершиться до освобождения профилей и монитора, иначе команда теряется.
                    // Команда выполняется в фоновой цепочке (TaskScheduler.Default), поэтому ждём здесь безопасно.
                    Task<FanCommandResult>? restoreTask = null;
                    try { restoreTask = _monitor?.ApplyProfilePowerAsync(restore, waitForHelper: false); } catch { }
                    if (restoreTask != null && !restoreTask.IsCompleted)
                    {
                        try { restoreTask.Wait(TimeSpan.FromSeconds(3)); } catch { }
                    }
                    if (restoreTask != null && restoreTask.IsCompletedSuccessfully && restoreTask.Result.Ok && profiles != null)
                    {
                        try { profiles.ConfirmReadback(restore.Origin); } catch { }
                    }
                }
            }
        }
        catch { }
        try { _profiles?.Dispose(); } catch { }
        try { _saveTimer?.Stop(); } catch { }
        try { _store.Save(_settings); } catch { }
        try { _webPanel?.Dispose(); } catch { }
        try { _taskbarStrip?.Close(); } catch { }
        try { _settingsWindow?.Close(); } catch { }
        try { _controlCenter?.Close(); } catch { }
        try { _main?.Close(); } catch { }
        try { _tray?.Dispose(); } catch { }
        try { _hidTimer?.Stop(); } catch { }
        try { _hidBatteries?.Dispose(); } catch { }
        try { _monitor?.Dispose(); } catch { }
        try { _openEvent?.Dispose(); } catch { }
        try { _exitEvent?.Dispose(); } catch { }
        try { _mutex?.ReleaseMutex(); } catch { }
        try { _mutex?.Dispose(); } catch { }
        Shutdown();
    }

    /// <summary>Записать настройки чуть позже: перетаскивание ползунка — это десятки изменений подряд, а файл нужен один.</summary>
    private void SaveSoon()
    {
        if (_exiting) return;
        if (_saveTimer == null)
        {
            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveSettingsPreservingPreGameState(); };
        }
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    /// <summary>Временные значения профиля игры в файл не попадают: после сбоя виджет откроется таким, каким был до игры.</summary>
    private async void SaveSettingsPreservingPreGameState()
    {
        var snapshot = BuildSettingsSnapshot();
        if (await _store.QueueSave(snapshot) && snapshot.SavedAtUtc is { } stamp &&
            (_settings.SavedAtUtc == null || stamp > _settings.SavedAtUtc)) _settings.SavedAtUtc = stamp;
    }

    /// <summary>Копия настроек для записи в файл с «доигровыми» значениями интерфейса.</summary>
    private AppSettings BuildSettingsSnapshot()
    {
        bool? prevCompact = null, prevClick = null;
        _profiles?.TryGetPreGameUiState(out prevCompact, out prevClick);
        // Поток таймера одновременно читает _settings в _profiles.Evaluate: сохраняем копию,
        // чтобы временные «доигровые» значения не попадали в общий объект и чужую логику.
        if (_settings.ProfileId == Guid.Empty) _settings.ProfileId = Guid.NewGuid();
        var snapshot = _settings.Clone();
        if (prevClick is bool click0) snapshot.ClickThrough = click0;
        if (prevCompact is bool compact0)
        {
            snapshot.Compact = compact0;
            if (_preGamePosition is { } before) (snapshot.WindowLeft, snapshot.WindowTop) = before;
        }
        return snapshot;
    }

    /// <summary>true — установщик запущен и программа закрывается; false — показано сообщение об ошибке, можно попробовать снова.</summary>
    private bool InstallUpdate(string installerPath)
    {
        try
        {
            UpdateService.ScheduleInstaller(installerPath);
            Dispatcher.BeginInvoke(new Action(ExitApplication));
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(Loc.T("Не удалось запустить установщик обновления:") + "\n" + ex.Message, "PulseEye", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogAppError("DispatcherUnhandledException", e.Exception);
        if (!_startupCompleted)
        {
            // Сбой при запуске: нельзя оставлять скрытый процесс без окна и трея с занятым мьютексом.
            e.Handled = true;
            try { _monitor?.ReleaseFanOnCrash(); } catch { }
            if (_settingsLoaded && !_exiting)
            {
                try { ExitApplication(); }
                catch { try { Shutdown(1); } catch { } }
                return;
            }
            try { Shutdown(1); } catch { }
            return;
        }
        // Не даём единичному сбою в обработчике UI молча завершить виджет, но всегда фиксируем стек в crash.log.
        e.Handled = true;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> LoggedOnce = new();

    /// <summary>Повторяющаяся раз в секунду ошибка пишется один раз за запуск, чтобы не забить журнал.</summary>
    private static void LogAppErrorOnce(string context, Exception ex)
    {
        if (LoggedOnce.TryAdd(context + "|" + ex.GetType().FullName, 0)) LogAppError(context, ex);
    }

    /// <summary>
    /// Нужно ли включить автозапуск при старте. install — установщик просит включить;
    /// loadProblem — файл настроек не прочитан, состояние системы не меняем;
    /// launchedByWindows — программа запущена Windows с аргументом автозапуска, значит он включён;
    /// firstRun — файла ещё нет, и «false» по умолчанию не выбор пользователя, берём состояние ОС.
    /// </summary>
    internal static bool StartupAutoStart(bool saved, bool firstRun, bool loadProblem, bool osEnabled, bool install, bool launchedByWindows = false)
    {
        if (install) return true;
        if (loadProblem) return osEnabled;
        if (launchedByWindows) return true;
        return firstRun ? osEnabled : saved;
    }

    private static string CrashLogPath
    {
        get
        {
            string? custom = Environment.GetEnvironmentVariable("PULSEEYE_DATA_DIR");
            string dir = string.IsNullOrWhiteSpace(custom)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PulseEye")
                : Path.GetFullPath(custom);
            return Path.Combine(dir, "crash.log");
        }
    }

    private static void LogAppError(string context, Exception ex)
    {
        try
        {
            string logPath = CrashLogPath;
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            if (File.Exists(logPath) && new FileInfo(logPath).Length > 256 * 1024)
                File.Move(logPath, logPath + ".1", overwrite: true);
            File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}: {ex}\r\n");
        }
        catch { }
    }
}
