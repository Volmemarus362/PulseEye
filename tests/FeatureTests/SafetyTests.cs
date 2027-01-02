using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;
using PulseEye;
using PulseEye.Controls;
using PulseEye.Services;
using PulseEye.Services.Fans;

/// <summary>Исправления, ошибка в которых дорого стоит: кулер, права администратора, доступ по сети, чужие настройки.</summary>
internal static class SafetyTests
{
    public static void Run()
    {
        T.Run(Defaults);
        T.Run(Settings);
        T.Run(Legacy);
        T.Run(FanSupervisor);
        T.Run(FanReviewFixes);
        T.Run(ElevatedTask);
        T.Run(TrustedChecks);
        T.Run(ZoneMark);
        T.Run(PipeTrust);
        T.Run(Updates);
        T.Run(UpdateHardening);
        T.Run(Profiles);
        T.Run(Texts);
        T.Run(Firewall);
        T.Run(AutoStartSwitchTests);
        T.Run(() => WebPanel().GetAwaiter().GetResult());
    }

    private static void Defaults()
    {
        var s = new AppSettings();
        s.Normalize();
        T.Check(!s.PingEnabled && !s.AlertsEnabled && !s.WebPanelEnabled && !s.WebPanelLanAccess && !s.GameProfilesEnabled, "defaults: network, alerts and profiles are opt-in");
        T.Check(WebPanelServer.IsValidToken(s.WebPanelToken) && s.WebPanelToken.Length == 6, "defaults: a six-digit PIN is generated");
        string pin = s.WebPanelToken;
        s.Normalize();
        T.Check(s.WebPanelToken == pin, "defaults: an existing PIN is kept");
        T.Check(AutoStartService.IsDisabledMark(new byte[] { 3, 0 }) && !AutoStartService.IsDisabledMark(new byte[] { 2, 0 })
            && !AutoStartService.IsDisabledMark(new byte[] { 6 }) && !AutoStartService.IsDisabledMark(null), "autostart: Task Manager mark is read correctly");
    }

    private static void Settings()
    {
        var parsed = SettingsService.Parse("""{"Language":"de","Scale":"broken","PollIntervalMs":500}""", out var dropped);
        T.Check(parsed.Language == "de" && parsed.PollIntervalMs == 500 && dropped.SequenceEqual(new[] { "Scale" }), "settings: one broken value does not lose the others");
        bool thrown = false;
        try { SettingsService.Parse("{ not json", out _); } catch (JsonException) { thrown = true; }
        T.Check(thrown, "settings: an unreadable file is reported, not silently replaced");

        var s = new AppSettings { Scale = double.NaN, Language = "de-AT", WebPanelPort = 1, WebPanelTheme = "\"><script>", FanMode = "hack", FanMaxTempC = 500, WebPanelToken = "1" };
        s.GameProfiles = new() { null!, new() { MatchProcess = "" }, new() { MatchProcess = "cs2", FanMode = "bogus" } };
        s.Normalize();
        T.Check(s.Scale == 1 && s.Language == "de" && s.WebPanelPort == 1024 && s.FanMode == "auto" && s.FanMaxTempC == 95, "settings: out-of-range values are corrected");
        T.Check(!s.WebPanelTheme.Contains('<') && s.WebPanelToken != "1", "settings: unsafe theme and weak PIN are replaced");
        T.Check(s.GameProfiles.Count == 1 && s.GameProfiles[0].FanMode == "", "settings: broken game profiles are dropped");

        var compact = new AppSettings { Compact = true, CompactWidth = 400, CompactHeight = 40, WindowWidth = 500, WindowHeight = 300, Scale = 1.5 };
        compact.ApplyScaleChange(1.0, 1.5);
        T.Check(compact.WindowWidth == null && compact.WindowHeight == null, "settings: a scale change drops the manual window size");
        T.Check(compact.CompactWidth == 600 && compact.CompactHeight == 60, "settings: the manual compact strip scales with the widget scale");
        compact.ApplyScaleChange(1.5, 1.0);
        T.Check(Math.Abs((compact.CompactWidth ?? 0) - 400) < 0.01 && Math.Abs((compact.CompactHeight ?? 0) - 40) < 0.01,
            "settings: the compact strip returns to 400×40 when the scale goes back");
        var autoCompact = new AppSettings { Compact = true, Scale = 2.0 };
        autoCompact.ApplyScaleChange(1.0, 2.0);
        T.Check(autoCompact.CompactWidth == null && autoCompact.CompactHeight == null,
            "settings: an automatic compact layout stays automatic after a scale change");

        // Автозапуск: без файла настроек «выключено» — лишь значение по умолчанию, а не выбор
        // пользователя. Иначе первый запуск (или запуск из Windows после удаления файла) сам
        // удалял запись автозапуска.
        T.Check(App.StartupAutoStart(saved: false, firstRun: true, loadProblem: false, osEnabled: true, install: false),
            "autostart: first run adopts the Windows entry instead of removing it");
        T.Check(!App.StartupAutoStart(false, firstRun: true, loadProblem: false, osEnabled: false, install: false)
            && !App.StartupAutoStart(false, firstRun: false, loadProblem: false, osEnabled: true, install: false)
            && App.StartupAutoStart(true, firstRun: false, loadProblem: false, osEnabled: false, install: false)
            && App.StartupAutoStart(false, firstRun: false, loadProblem: true, osEnabled: true, install: false)
            && App.StartupAutoStart(false, firstRun: false, loadProblem: false, osEnabled: true, install: false, launchedByWindows: true)
            && App.StartupAutoStart(true, firstRun: false, loadProblem: false, osEnabled: false, install: true),
            "autostart: an explicit choice, installer request, Windows launch and unreadable file keep their meaning");

        // Два каталога настроек (Roaming и портативный data рядом с exe): читаем самый свежий,
        // а сохраняем туда же, откуда прочитали, чтобы профили не расходились.
        string root = Path.Combine(Path.GetTempPath(), "pulseeye-settings-" + Guid.NewGuid().ToString("N"));
        try
        {
            string older = Path.Combine(root, "roaming"), newer = Path.Combine(root, "portable");
            Directory.CreateDirectory(older);
            Directory.CreateDirectory(newer);
            File.WriteAllText(Path.Combine(older, "settings.json"), """{"Language":"de","PollIntervalMs":250}""");
            File.WriteAllText(Path.Combine(newer, "settings.json"), """{"Language":"ja","PollIntervalMs":2000}""");
            File.SetLastWriteTimeUtc(Path.Combine(older, "settings.json"), new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc));
            File.SetLastWriteTimeUtc(Path.Combine(newer, "settings.json"), new DateTime(2026, 1, 1, 11, 0, 0, DateTimeKind.Utc));
            var store = new SettingsService(new[] { older, newer });
            var loaded = store.Load();
            T.Check(loaded.Language == "ja" && loaded.PollIntervalMs == 2000 && store.LoadedFromPath == Path.Combine(newer, "settings.json"),
                "settings: the newest readable file wins");
            loaded.Language = "en";
            bool saved = store.Save(loaded);
            string newerText = File.ReadAllText(Path.Combine(newer, "settings.json"));
            string olderText = File.ReadAllText(Path.Combine(older, "settings.json"));
            T.Check(saved && store.LastSavePath == Path.Combine(newer, "settings.json") && newerText.Contains("\"en\"") && olderText.Contains("\"de\""),
                "settings: saving goes back to the profile that was loaded, not to the first candidate");
            var reloaded = new SettingsService(new[] { older, newer }).Load();
            T.Check(reloaded.Language == "en", "settings: the saved change is read back");
        }
        finally { try { Directory.Delete(root, recursive: true); } catch { } }

        // PIN веб-панели не должен попадать в диагностический отпечаток и журнал.
        var secret = new AppSettings { WebPanelEnabled = true, WebPanelPort = 9845, WebPanelToken = "135790" };
        string fingerprint = SettingsService.Fingerprint(secret);
        T.Check(!fingerprint.Contains("135790") && fingerprint.Contains("web=True:9845"),
            "diagnostics: fingerprint reports web panel state without its PIN");

        // Изолированный экземпляр (PULSEEYE_DATA_DIR) пишет диагностику в свой каталог,
        // а не в общий %LOCALAPPDATA%\PulseEye\settings.log.
        string isoRoot = Path.Combine(Path.GetTempPath(), "pulseeye-iso-" + Guid.NewGuid().ToString("N"));
        string? previousDataDir = Environment.GetEnvironmentVariable("PULSEEYE_DATA_DIR");
        string marker = "iso-log-" + Guid.NewGuid().ToString("N");
        try
        {
            Directory.CreateDirectory(isoRoot);
            Environment.SetEnvironmentVariable("PULSEEYE_DATA_DIR", isoRoot);
            SettingsService.Note(marker);
            string isoLog = Path.Combine(isoRoot, "settings.log");
            string mainLog = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PulseEye", "settings.log");
            bool inMain = File.Exists(mainLog) && File.ReadAllText(mainLog).Contains(marker);
            T.Check(File.Exists(isoLog) && File.ReadAllText(isoLog).Contains(marker) && !inMain,
                "diagnostics: isolated PULSEEYE_DATA_DIR receives settings.log records");
        }
        finally
        {
            Environment.SetEnvironmentVariable("PULSEEYE_DATA_DIR", previousDataDir);
            try { Directory.Delete(isoRoot, recursive: true); } catch { }
        }

        // Штамп сохранения важнее времени изменения файла: копирование, синхронизация и
        // переустановка меняют mtime, и старый профиль в Roaming мог «перебить» свежий
        // после перезагрузки Windows.
        string stampRoot = Path.Combine(Path.GetTempPath(), "pulseeye-settings-stamp-" + Guid.NewGuid().ToString("N"));
        try
        {
            string primary = Path.Combine(stampRoot, "roaming"), fallback = Path.Combine(stampRoot, "local");
            Directory.CreateDirectory(primary);
            Directory.CreateDirectory(fallback);
            File.WriteAllText(Path.Combine(primary, "settings.json"), """{"Language":"de","SavedAtUtc":"2026-01-01T10:00:00Z"}""");
            File.WriteAllText(Path.Combine(fallback, "settings.json"), """{"Language":"ja","SavedAtUtc":"2026-01-01T12:00:00Z"}""");
            File.SetLastWriteTimeUtc(Path.Combine(primary, "settings.json"), new DateTime(2026, 1, 1, 13, 0, 0, DateTimeKind.Utc));
            File.SetLastWriteTimeUtc(Path.Combine(fallback, "settings.json"), new DateTime(2026, 1, 1, 11, 0, 0, DateTimeKind.Utc));
            var store = new SettingsService(new[] { primary, fallback });
            var loaded = store.Load();
            T.Check(loaded.Language == "ja" && store.LoadedFromPath == Path.Combine(fallback, "settings.json"),
                "settings: the newer save stamp wins over a newer file time");

            // Профиль из запасного каталога закрепляется в основном, чтобы после перезагрузки
            // снова не выбрался старый файл, а сохранения шли в тот же каталог.
            bool adopted = store.TryUsePrimary(loaded);
            string primaryText = File.ReadAllText(Path.Combine(primary, "settings.json"));
            string fallbackText = File.ReadAllText(Path.Combine(fallback, "settings.json"));
            T.Check(adopted && primaryText.Contains("\"ja\"") && fallbackText.Contains("\"ja\""),
                "settings: the loaded fallback profile is copied to the primary folder");
            loaded.Language = "en";
            T.Check(store.Save(loaded) && store.LastSavePath == Path.Combine(primary, "settings.json")
                && File.ReadAllText(Path.Combine(primary, "settings.json")).Contains("\"en\"")
                && !File.ReadAllText(Path.Combine(fallback, "settings.json")).Contains("\"en\""),
                "settings: after consolidating, saves stay in the primary folder");
            var round = new SettingsService(new[] { primary, fallback }).Load();
            T.Check(round.Language == "en" && round.SavedAtUtc is { Kind: DateTimeKind.Utc },
                "settings: the save stamp is stored and read back");
        }
        finally { try { Directory.Delete(stampRoot, recursive: true); } catch { } }

        // Нечитаемый при запуске файл: предупреждение пользователю, автоматическое сохранение
        // заблокировано до перезапуска или явного решения (кнопка «Сохранить поверх»).
        string blockedRoot = Path.Combine(Path.GetTempPath(), "pulseeye-settings-blocked-" + Guid.NewGuid().ToString("N"));
        try
        {
            string folder = Path.Combine(blockedRoot, "roaming");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "settings.json");
            string original = """{"Language":"de","Scale":1.37,"SavedAtUtc":"2026-07-01T10:00:00Z"}""";
            File.WriteAllText(path, original);
            var store = new SettingsService(new[] { folder });
            AppSettings loaded;
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                loaded = store.Load();
                T.Check(store.SaveBlocked && !store.LoadProblem.IsEmpty, "settings: a file that cannot be read is reported to the user");
                T.Check(!store.Save(loaded), "settings: automatic save is refused after a read failure");
                T.Check(Math.Abs(loaded.Scale - 1) < 1e-9, "settings: fallback values are used while the file is unreadable");
                T.Check(!store.TryUsePrimary(loaded), "settings: the unreadable profile is not overwritten by a fallback profile");
            }
            T.Check(File.ReadAllText(path) == original, "settings: the unreadable file is left untouched");
            T.Check(!store.Save(loaded) && File.ReadAllText(path) == original, "settings: automatic saving stays blocked until restart");
            var explicitProfile = new AppSettings { Language = "ja", Scale = 1.5, Theme = "ember" };
            T.Check(store.ForceSave(explicitProfile), "settings: the user's explicit save over the file succeeds");
            T.Check(store.LastBackupPath is { } copy && File.Exists(copy) && File.ReadAllText(copy) == original,
                "settings: a backup is made before the unreadable file is replaced");
            T.Check(store.LoadProblem.IsEmpty && !store.SaveBlocked, "settings: the warning is cleared after the explicit save");
            var reread = new SettingsService(new[] { folder }).Load();
            T.Check(reread.Language == "ja" && Math.Abs(reread.Scale - 1.5) < 1e-9 && reread.Theme == "ember",
                "settings: the explicit save replaces the profile");
            var after = new SettingsService(new[] { folder });
            var afterSettings = after.Load();
            afterSettings.Scale = 1.75;
            T.Check(after.Save(afterSettings), "settings: automatic saving works again after the explicit save");

            // Повреждённый JSON: резервная .bad-копия делается до любой перезаписи, и без явного
            // решения пользователя файл не заменяется.
            string corruptFolder = Path.Combine(blockedRoot, "corrupt");
            Directory.CreateDirectory(corruptFolder);
            string corruptPath = Path.Combine(corruptFolder, "settings.json");
            File.WriteAllText(corruptPath, "{ это не json");
            var corruptStore = new SettingsService(new[] { corruptFolder });
            var fallback = corruptStore.Load();
            var copies = Directory.GetFiles(corruptFolder, "settings.json.bad-*");
            T.Check(corruptStore.SaveBlocked && copies.Length == 1 && File.ReadAllText(copies[0]) == "{ это не json"
                && corruptStore.LoadProblem.ToString().Contains(copies[0]),
                "settings: a corrupted profile is backed up and the backup is shown in the warning");
            T.Check(!corruptStore.Save(fallback) && File.ReadAllText(corruptPath) == "{ это не json",
                "settings: a corrupted profile is not overwritten automatically");
            T.Check(corruptStore.ForceSave(new AppSettings { Scale = 1.25 }), "settings: explicit save over a corrupted profile succeeds");
            T.Check(Directory.GetFiles(corruptFolder, "settings.json.bad-*").Any(f => File.ReadAllText(f) == "{ это не json")
                && Math.Abs(new SettingsService(new[] { corruptFolder }).Load().Scale - 1.25) < 1e-9,
                "settings: the corrupted file is kept as a backup and the new profile is readable");

            // Не удалось сделать резервную копию — перезапись не выполняется.
            string nobakFolder = Path.Combine(blockedRoot, "nobak");
            Directory.CreateDirectory(nobakFolder);
            string nobakPath = Path.Combine(nobakFolder, "settings.json");
            File.WriteAllText(nobakPath, "{ not json");
            Directory.CreateDirectory(nobakPath + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(nobakPath + ".bad-" + DateTime.Now.AddSeconds(1).ToString("yyyyMMdd-HHmmss"));
            var nobakStore = new SettingsService(new[] { nobakFolder });
            nobakStore.Load();
            T.Check(!nobakStore.ForceSave(new AppSettings { Scale = 1.6 }) && File.ReadAllText(nobakPath) == "{ not json",
                "settings: when the backup cannot be made, the unreadable file is not overwritten");
        }
        finally { try { Directory.Delete(blockedRoot, recursive: true); } catch { } }
    }

    private static void Legacy()
    {
        // Профиль прежнего имени приложения (SysPulse) читается только как запасной, если
        // профиля PulseEye ещё нет, и первым запуском переезжает в основной каталог.
        string root = Path.Combine(Path.GetTempPath(), "pulseeye-legacy-" + Guid.NewGuid().ToString("N"));
        try
        {
            string primary = Path.Combine(root, "PulseEye"), legacy = Path.Combine(root, "SysPulse");
            Directory.CreateDirectory(legacy);
            string legacySettings = Path.Combine(legacy, "settings.json");
            File.WriteAllText(legacySettings, """{"Language":"de","PollIntervalMs":250,"SavedAtUtc":"2026-06-01T10:00:00Z"}""");
            string legacySettingsBefore = File.ReadAllText(legacySettings);
            File.WriteAllText(Path.Combine(legacy, "session-reports.json"), """{"reports":[]}""");
            File.WriteAllText(Path.Combine(legacy, "power-plan.restore"), "balanced");

            var store = new SettingsService(new[] { primary }, new[] { legacy });
            var loaded = store.Load();
            T.Check(loaded.Language == "de" && loaded.PollIntervalMs == 250 && store.LoadedFromPath == legacySettings,
                "settings: legacy profile is read when no PulseEye profile exists");
            T.Check(store.TryUsePrimary(loaded) && File.Exists(Path.Combine(primary, "settings.json")),
                "settings: legacy profile is copied into the primary PulseEye folder");
            store.MigrateLegacyFiles();
            T.Check(File.Exists(Path.Combine(primary, "session-reports.json")) && File.Exists(Path.Combine(primary, "power-plan.restore")),
                "settings: legacy session reports and restore files are copied");
            T.Check(File.ReadAllText(legacySettings) == legacySettingsBefore,
                "settings: legacy profile stays untouched as a backup");
            loaded.Language = "en";
            T.Check(store.Save(loaded) && store.LastSavePath == Path.Combine(primary, "settings.json")
                && File.ReadAllText(legacySettings) == legacySettingsBefore,
                "settings: saves after migration go only to PulseEye, not back into the legacy folder");

            // Действующий профиль важнее старого, даже если файл старого выглядит новее.
            File.WriteAllText(Path.Combine(primary, "settings.json"), """{"Language":"ja","SavedAtUtc":"2026-01-01T00:00:00Z"}""");
            File.SetLastWriteTimeUtc(legacySettings, new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            var reloadedStore = new SettingsService(new[] { primary }, new[] { legacy });
            var reloaded = reloadedStore.Load();
            T.Check(reloaded.Language == "ja" && reloadedStore.LoadedFromPath == Path.Combine(primary, "settings.json"),
                "settings: an existing PulseEye profile always wins over a legacy one");
        }
        finally { try { Directory.Delete(root, recursive: true); } catch { } }

        // Автозапуск прежнего имени убирается, а чужие значения в Run не трогаются.
        string id = Guid.NewGuid().ToString("N");
        string legacyName = "PulseEyeLegacyTest." + id, foreignName = "PulseEyeKeepTest." + id;
        string shortcut = Path.Combine(Path.GetTempPath(), foreignName + ".lnk");
        try
        {
            try
            {
                using var probe = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
            {
                // В ограниченной среде (например, песочница DSH) запись в Run запрещена; на CI и у
                // обычного пользователя проверка отрабатывает по-настоящему.
                T.Skip("autostart: legacy SysPulse Run entry is removed (registry is read-only in this environment)");
                return;
            }
            using (var run = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true))
            {
                run.SetValue(legacyName, "\"D:\\SysPulse\\SysPulse.exe\" --autostart", RegistryValueKind.String);
                run.SetValue(foreignName, "\"C:\\Other\\Other.exe\"", RegistryValueKind.String);
            }
            File.WriteAllText(shortcut, "stub");
            AutoStartService.RemoveLegacyEntry(legacyName, shortcut);
            bool legacyGone, foreignKept;
            using (var run = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: false))
            {
                legacyGone = run?.GetValue(legacyName) == null;
                foreignKept = run?.GetValue(foreignName) != null;
            }
            T.Check(legacyGone && foreignKept && !File.Exists(shortcut),
                "autostart: legacy SysPulse Run entry and startup shortcut are removed, a foreign value is kept");
        }
        finally
        {
            try
            {
                using var run = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
                run?.DeleteValue(legacyName, false);
                run?.DeleteValue(foreignName, false);
            }
            catch { }
            try { if (File.Exists(shortcut)) File.Delete(shortcut); } catch { }
        }
    }

    private sealed class FakeFan : IGpuFanDevice
    {
        public readonly List<string> Calls = new();
        public bool Admin = true, AutoFails;
        public bool? FirmwareOwns;
        public bool? IsFanAuto() => FirmwareOwns;
        private FanCommandResult Reply(string call, bool fail = false)
        {
            Calls.Add(call);
            return !Admin ? new FanCommandResult(false, "нет данных", null) { ErrorCode = NvmlSensor.NoPermission }
                : new FanCommandResult(!fail, fail ? "нет данных" : LocText.Empty, null);
        }
        public FanCommandResult SetFanManual(int percent) => Reply("fan " + percent);
        public FanCommandResult SetFanAuto() => Reply("auto", AutoFails);
        public FanCommandResult SetPowerLimitWatts(double watts) => Reply("watts " + watts);
        public FanCommandResult ResetPowerLimitDefault() => Reply("watts default");
        public void Dispose() { }
    }

    private sealed class TestFanHardware : IFanHardware
    {
        public object SyncRoot { get; } = new();
        public IReadOnlyList<IHardware> Hardware { get; } = Array.Empty<IHardware>();
        public void UpdateAll() { }
    }

    private sealed class TestFanControl : IControl
    {
        public int DefaultCalls, SoftwareWrites;
        public float Last;
        public ControlMode ControlMode { get; private set; }
        public Identifier Identifier => default!;
        public float MaxSoftwareValue => 100;
        public float MinSoftwareValue => 0;
        public ISensor Sensor => null!;
        public float SoftwareValue { get; private set; }
        public void SetDefault() { DefaultCalls++; ControlMode = ControlMode.Default; }
        public void SetSoftware(float value) { SoftwareWrites++; Last = value; SoftwareValue = value; ControlMode = ControlMode.Software; }
    }

    private static void FanSupervisor()
    {
        var now = new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
        var cool = new GpuFanInputs(true, 50, 60, 55);

        // Напрямую через NVML
        var fan = new FakeFan();
        var sv = new GpuFanSupervisor(fan, () => false, _ => default, () => now);
        T.Check(sv.SetPolicy(new GpuFanPolicy("manual", 40), cool).Ok && fan.Calls[^1] == "fan 40" && sv.Mode == "manual", "fan: manual mode is applied");
        sv.Step(cool with { GpuTempC = 81 });
        T.Check(fan.Calls[^1] == "auto" && sv.Mode == "auto", "fan: overheating returns control to the firmware");
        sv.SetPolicy(new GpuFanPolicy("max"), cool);
        sv.Step(cool with { NvmlOk = false });
        T.Check(sv.Mode == "auto" && fan.Calls[^1] == "auto", "fan: a lost GPU sensor returns control to the firmware");

        // Возврат, который не удался, повторяется
        sv.SetPolicy(new GpuFanPolicy("manual", 60), cool);
        fan.AutoFails = true;
        sv.Step(cool with { GpuTempC = 90 });
        int before = fan.Calls.Count(c => c == "auto");
        now = now.AddSeconds(5); sv.Step(cool);
        now = now.AddSeconds(5); fan.AutoFails = false; sv.Step(cool);
        int after = fan.Calls.Count(c => c == "auto");
        now = now.AddSeconds(5); sv.Step(cool);
        T.Check(after == before + 2 && fan.Calls.Count(c => c == "auto") == after, "fan: a failed return to the firmware is retried until it succeeds");
        sv.SetPolicy(new GpuFanPolicy("manual", 45), cool);
        sv.Close();
        T.Check(fan.Calls[^1] == "auto" && !sv.SetPolicy(new GpuFanPolicy("max"), cool).Ok, "fan: closing the app returns the fan and refuses new commands");

        // Через помощника: признак жизни, отключение и возврат режима
        bool connected = true;
        var sent = new List<string>();
        bool owned = true, overheat = false;
        fan = new FakeFan { Admin = false };
        sv = new GpuFanSupervisor(fan, () => connected, r =>
        {
            sent.Add(r.Cmd + (r.Percent is double p ? " " + p : ""));
            return new GpuHelperReply(true, new FanCommandResponse { Ok = true, Cmd = r.Cmd, GpuFanOwned = owned, Overheat = overheat }, LocText.Empty);
        }, () => now);
        T.Check(sv.SetPolicy(new GpuFanPolicy("manual", 55), cool).Ok && sent[^1] == "gpu_fan 55", "fan: without admin rights the helper applies the mode");
        now = now.AddSeconds(1); sv.Step(cool);
        int quiet = sent.Count;
        now = now.AddSeconds(4); sv.Step(cool);
        T.Check(quiet == 1 && sent[^1] == "heartbeat", "fan: heartbeat is sent every few seconds, not on every sample");
        connected = false; now = now.AddSeconds(4); sv.Step(cool);
        connected = true; now = now.AddSeconds(4); sv.Step(cool);
        T.Check(sent[^1] == "gpu_fan 55" && sv.Mode == "manual", "fan: the chosen mode comes back after the helper reconnects");
        owned = false; overheat = true; now = now.AddSeconds(4); sv.Step(cool);
        T.Check(sv.Mode == "auto", "fan: overheating found by the helper keeps the firmware in control");

        // Помощника завершили принудительно: кулер остался на ручных оборотах, и «Авто» не должно выглядеть выполненным
        owned = true; overheat = false; connected = true;
        sv.SetPolicy(new GpuFanPolicy("quiet"), cool);
        connected = false; now = now.AddSeconds(4); sv.Step(cool);
        fan.FirmwareOwns = false;
        T.Check(!sv.SetPolicy(GpuFanPolicy.Auto, cool).Ok, "fan: Auto is not reported as done while a killed helper has left the fan manual");
        connected = true; now = now.AddSeconds(4); sv.Step(cool);
        T.Check(sent[^1] == "gpu_fan" && sv.Status.Key == "Авто: управление возвращено прошивке", "fan: the return is finished as soon as the helper is back");
        sv.SetPolicy(new GpuFanPolicy("quiet"), cool);
        connected = false; now = now.AddSeconds(4); sv.Step(cool);
        fan.FirmwareOwns = true;
        T.Check(sv.SetPolicy(GpuFanPolicy.Auto, cool).Ok, "fan: Auto is confirmed without the helper when the card says the firmware is in control");

        // Лимит мощности из профиля игры ждёт помощника, а выбранный вручную — нет
        var card = new GpuReading { PowerDefaultW = 200, PowerLimitW = 200, PowerMinW = 100, PowerMaxW = 220 };
        int limits() => sent.Count(c => c == "gpu_power_limit");
        sv.SetPowerLimitPercent(80, card, waitForHelper: true);
        connected = true; now = now.AddSeconds(4); sv.Step(cool);
        T.Check(limits() == 1, "power: a game profile limit is applied once the helper connects");
        now = now.AddSeconds(4); sv.Step(cool);
        connected = false; sv.SetPowerLimitPercent(70, card);
        connected = true; now = now.AddSeconds(4); sv.Step(cool);
        T.Check(limits() == 1, "power: it is not repeated, and a manual limit without the helper is not applied later");

        // Кривая по выбранному датчику
        fan = new FakeFan();
        sv = new GpuFanSupervisor(fan, () => false, _ => default, () => now);
        var curve = new[] { new FanCurvePointDto { TempC = 40, Percent = 30 }, new FanCurvePointDto { TempC = 80, Percent = 70 } };
        sv.SetPolicy(new GpuFanPolicy("custom", Curve: curve, TempSource: "cpu", MaxTempC: 90), new GpuFanInputs(true, 40, null, 60));
        T.Check(fan.Calls[^1] == "fan 50", $"fan: the curve follows the chosen CPU sensor ({fan.Calls[^1]})");
        sv.Step(new GpuFanInputs(true, 40, null, 61));
        int calls = fan.Calls.Count;
        sv.Step(new GpuFanInputs(true, 40, null, 70));
        T.Check(calls == 1 && fan.Calls[^1] == "fan 60", "fan: hysteresis ignores small changes and follows large ones");
    }

    /// <summary>Регрессии находок ревью 4.0.4 A1, A2, A3, A8, A10 — против настоящих классов проекта.</summary>
    private static void FanReviewFixes()
    {
        var now = new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
        var cool = new GpuFanInputs(true, 50, 60, 55);

        // A2: первая ручная команда проверяет температуру до любой записи.
        var fan = new FakeFan();
        var sv = new GpuFanSupervisor(fan, () => false, _ => default, () => now);
        T.Check(!sv.SetPolicy(new GpuFanPolicy("manual", 40, MaxTempC: 80), cool with { GpuTempC = 85 }).Ok
            && fan.Calls.Count == 0 && sv.Mode == "auto",
            "A2: the first manual command at 85°C is refused without a write");
        T.Check(!sv.SetPolicy(new GpuFanPolicy("manual", 40, MaxTempC: 80), cool with { GpuTempC = 80 }, waitForHelper: true).Ok
            && fan.Calls.Count == 0,
            "A2: the limit boundary is refused, including profile/autostart entry");
        T.Check(!sv.SetPolicy(new GpuFanPolicy("manual", 40, MaxTempC: 80), cool with { NvmlOk = false }).Ok
            && fan.Calls.Count == 0,
            "A2: a lost GPU sensor refuses manual mode without a write");
        T.Check(sv.SetPolicy(new GpuFanPolicy("manual", 40, MaxTempC: 80), cool).Ok && fan.Calls[^1] == "fan 40",
            "A2: below the limit manual is applied");
        T.Check(!sv.SetPolicy(new GpuFanPolicy("manual", 50, MaxTempC: 80), cool with { GpuTempC = 85 }).Ok
            && fan.Calls[^1] == "auto" && sv.Mode == "auto",
            "A2: an already occupied channel is returned to Auto");

        // A1: облегчённый тик доводит реальные показания NVML до супервизора.
        uint temp = 50;
        using var sensor = FakeNvml(() => temp, out _, 0, 0);
        fan = new FakeFan();
        sv = new GpuFanSupervisor(fan, () => false, _ => default, () => now);
        using var monitor = new MonitorService(sensor, sv);
        T.Check(sv.SetPolicy(new GpuFanPolicy("manual", 40, MaxTempC: 80), new GpuFanInputs(true, 50, null, null)).Ok,
            "A1: setup applies manual mode");
        monitor.PotatoMode = true;
        temp = 85;
        for (int i = 0; i < 12; i++) monitor.Tick();
        T.Check(sv.Mode == "auto" && fan.Calls.Count(c => c == "auto") == 1,
            "A1: Potato ticks feed the real GPU temperature and return control to the firmware");

        // A3: лёгкий снимок сохраняет исходный лимит мощности.
        using var sensor3 = FakeNvml(() => 50, out _, 160000, 200000);
        using var monitor3 = new MonitorService(sensor3, new GpuFanSupervisor(new FakeFan(), () => false, _ => default));
        monitor3.PotatoMode = true;
        monitor3.Tick();
        T.Check(monitor3.Latest.GpuPowerLimitW == 160 && monitor3.Latest.GpuPowerDefaultW == 200
            && MonitorService.CurrentPowerLimitPercent(monitor3.Latest) == 80,
            "A3: the light snapshot keeps the original power limit (160 W of 200 W)");

        // A5: ручная команда без подтверждения проверяется по фактическому лимиту при следующем чтении.
        uint a5LimitMw = 180000, a5DefaultMw = 200000;
        var a5Api = new NvmlSensor.NvmlApi
        {
            Shutdown = () => 0,
            GetTemperature = (IntPtr d, int s, out uint t) => { t = 50; return 0; },
            GetUtilization = (IntPtr d, out NvmlSensor.Utilization u) => { u = default; return 0; },
            GetPowerUsage = (IntPtr d, out uint p) => { p = 0; return 0; },
            GetMemoryInfo = (IntPtr d, out NvmlSensor.MemoryInfo m) => { m = default; return 0; },
            GetPowerLimit = (IntPtr d, out uint lim) => { lim = a5LimitMw; return 0; },
            GetPowerDefaultLimit = (IntPtr d, out uint lim) => { lim = a5DefaultMw; return 0; },
            SetPowerLimit = (IntPtr d, uint mw) => NvmlSensor.NoPermission,
        };
        using var a5Sensor = new NvmlSensor(a5Api, new IntPtr(1));
        var a5DeniedFan = new FakeFan { Admin = false };
        var a5Supervisor = new GpuFanSupervisor(a5DeniedFan, () => true, _ => new GpuHelperReply(true, null, "timeout"));
        using var a5Monitor = new MonitorService(a5Sensor, a5Supervisor);
        int a5Confirmed = 0;
        a5Monitor.ManualPowerLimitConfirmed += () => a5Confirmed++;
        a5Monitor.PotatoMode = true;
        var a5Manual = a5Monitor.SetGpuPowerLimitPercentAsync(100).GetAwaiter().GetResult();
        T.Check(!a5Manual.Ok && a5Manual.Unconfirmed && a5Manual.AppliedPercent == null && a5Manual.AppliedPowerWatts == 200,
            "A5: a manual command sent to the helper without a reply is marked unconfirmed");
        a5Monitor.Tick();
        T.Check(a5Confirmed == 0, "A5: the old limit does not confirm the pending manual change");
        a5LimitMw = 200000;
        a5Monitor.Tick();
        T.Check(a5Confirmed == 1, "A5: the next reading of the applied limit confirms the manual change");
        a5Monitor.Tick();
        T.Check(a5Confirmed == 1, "A5: a confirmed manual change is reported only once");
        a5LimitMw = 140000;
        a5Monitor.Tick();
        var a5Auto = a5Monitor.SetGpuPowerLimitPercentAsync(70, waitForHelper: true).GetAwaiter().GetResult();
        T.Check(!a5Auto.Ok && a5Auto.Unconfirmed, "A5: an unconfirmed profile command is still marked unknown");
        a5LimitMw = 140000;
        a5Monitor.Tick();
        T.Check(a5Confirmed == 1, "A5: an automatic profile command does not count as a manual change");

        // A10: без пути возврата Auto обе команды отказывают до записи.
        int manualWrites = 0;
        var api = new NvmlSensor.NvmlApi
        {
            Shutdown = () => 0,
            GetTemperature = (IntPtr d, int s, out uint t) => { t = 50; return 0; },
            GetUtilization = (IntPtr d, out NvmlSensor.Utilization u) => { u = default; return 0; },
            GetPowerUsage = (IntPtr d, out uint p) => { p = 0; return 0; },
            GetNumFans = (IntPtr d, out uint n) => { n = 1; return 0; },
            GetMinMaxFanSpeed = (IntPtr d, out uint lo, out uint hi) => { lo = 0; hi = 100; return 0; },
            SetFanSpeedV2 = (IntPtr d, uint f, uint s) => { manualWrites++; return 0; },
        };
        using var sensor10 = new NvmlSensor(api, new IntPtr(1));
        var capability = sensor10.GetFanControlCapability();
        T.Check(!capability.Supported, "A10: capability is false when the Auto return API is missing");
        T.Check(!sensor10.SetFanManual(40).Ok && !sensor10.SetFanAuto().Ok && manualWrites == 0,
            "A10: manual and Auto both refuse before any write without a return path");

        // A8: пропавший канал не считается возвращённым; после появления SetDefault подтверждает Auto.
        var control = new TestFanControl();
        var binding = new FanChannelBinding
        {
            Info = new FanDeviceInfo
            {
                Id = "gpu/fan/0", Name = "GPU Fan", Available = true, SupportsSoftwareControl = true,
                MinPercent = 0, MaxPercent = 100,
            },
            Control = control,
        };
        IReadOnlyList<FanChannelBinding> scanned = new List<FanChannelBinding> { binding };
        bool scanFails = false;
        var hardware = new TestFanHardware();
        var controller = new FanHardwareController(hardware, null,
            () => scanFails ? throw new InvalidOperationException("scan failed") : scanned);
        T.Check(controller.ApplyTargets(new[] { new FanTarget { Channel = binding.Info.Id, Percent = 45 } }).Ok
            && control.SoftwareWrites == 1, "A8: setup applies 45% manually");
        scanned = Array.Empty<FanChannelBinding>();
        controller.Refresh();
        T.Check(!controller.SetAuto(null).Ok && controller.IsRestorePending && control.DefaultCalls == 0,
            "A8: a vanished owned channel keeps restore pending and SetAuto fails");
        scanFails = true;
        controller.Refresh();
        T.Check(controller.IsRestorePending && control.DefaultCalls == 0,
            "A8: a scan error does not confirm the return to Auto");
        scanFails = false;
        scanned = new List<FanChannelBinding> { binding };
        System.Threading.Thread.Sleep(1100);
        controller.Refresh();
        T.Check(control.DefaultCalls == 1 && !controller.IsRestorePending,
            "A8: the channel is back and SetDefault confirms the return to Auto");
    }

    private static NvmlSensor FakeNvml(Func<uint> tempC, out Func<int> manualWrites, uint powerLimitMw, uint powerDefaultMw,
        Func<uint, int>? setPowerLimit = null)
    {
        int writes = 0;
        var api = new NvmlSensor.NvmlApi
        {
            Shutdown = () => 0,
            GetTemperature = (IntPtr d, int s, out uint t) => { t = tempC(); return 0; },
            GetUtilization = (IntPtr d, out NvmlSensor.Utilization u) => { u = default; return 0; },
            GetPowerUsage = (IntPtr d, out uint p) => { p = 0; return 0; },
            GetMemoryInfo = (IntPtr d, out NvmlSensor.MemoryInfo m) => { m = default; return 0; },
            GetPowerLimit = (IntPtr d, out uint lim) => { lim = powerLimitMw; return 0; },
            GetPowerDefaultLimit = (IntPtr d, out uint lim) => { lim = powerDefaultMw; return 0; },
            SetFanSpeedV2 = (IntPtr d, uint f, uint s) => { writes++; return 0; },
            SetPowerLimit = setPowerLimit == null ? null : (IntPtr d, uint mw) => setPowerLimit(mw),
        };
        manualWrites = () => writes;
        return new NvmlSensor(api, new IntPtr(1));
    }

    private static void ElevatedTask()
    {
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string good = Path.Combine(pf, "PulseEye", "PulseEye.exe");
        T.Check(ScheduledTaskHelper.IsPathProtectedForElevatedTask(good), "task: Program Files is allowed");
        T.Check(new[] { @"C:\Users\me\PulseEye.exe", pf + @" Fake\PulseEye.exe", Path.Combine(pf, "..", "Temp", "PulseEye.exe"), "", null }
            .All(p => !ScheduledTaskHelper.IsPathProtectedForElevatedTask(p)), "task: user folders, look-alike names and '..' are refused");
        string xml = ScheduledTaskHelper.BuildTaskXml(good, "S-1-5-21-1");
        T.Check(ScheduledTaskHelper.ParseAndVerifyTaskXml(xml, good), "task: our own task passes the check");
        T.Check(xml.Contains("PT0S") && xml.Contains("<StopIfGoingOnBatteries>false"), "task: the helper is not stopped by time or battery");
        T.Check(!ScheduledTaskHelper.ParseAndVerifyTaskXml(xml.Replace("--helper", "--other"), good)
            && !ScheduledTaskHelper.ParseAndVerifyTaskXml(xml.Replace(good, @"C:\Temp\evil.exe"), good)
            && !ScheduledTaskHelper.ParseAndVerifyTaskXml(xml.Replace("</Exec>", "</Exec><Exec><Command>cmd.exe</Command></Exec>"), good)
            && !ScheduledTaskHelper.ParseAndVerifyTaskXml("<broken", good), "task: changed target, arguments or extra action are refused");
    }

    private static void TrustedChecks()
    {
        // Переносимая/пользовательская копия (в профиле или в DSH) не может запускать повышенный помощник.
        string temp = Path.Combine(Path.GetTempPath(), "pulseeye-trusted-" + Guid.NewGuid().ToString("N"), "PulseEye.exe");
        T.Check(!TrustedPath.IsProtectedInstallation(null) && !TrustedPath.IsProtectedInstallation("") && !TrustedPath.IsProtectedInstallation(temp),
            "trusted path: a portable copy under the user profile is not a protected installation");
        string fakePf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PulseEyeDoesNotExist_" + Guid.NewGuid().ToString("N"), "PulseEye.exe");
        T.Check(!TrustedPath.IsProtectedInstallation(fakePf), "trusted path: the path alone is not enough, the files must be protected");

        string tempDir = Path.Combine(Path.GetTempPath(), "pulseeye-trusted-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string tempFile = Path.Combine(tempDir, "x.dll");
        File.WriteAllText(tempFile, "x");
        T.Check(!TrustedPath.IsAdminOnlyWritable(tempFile) && !TrustedPath.IsAdminOnlyWritable(tempDir),
            "trusted path: a file the user can change is not admin-only writable");
        try { File.Delete(tempFile); Directory.Delete(tempDir, true); } catch { }

        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string dotnet = Path.Combine(pf, "dotnet", "dotnet.exe");
        if (File.Exists(dotnet) && TrustedPath.IsProgramTamperProof(dotnet))
            T.Check(TrustedPath.IsProtectedInstallation(dotnet), "trusted path: a tamper-proof Program Files installation is protected");

        // NVML: кандидаты — только полные пути в System32, голое имя «nvml.dll» больше не принимается.
        var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        var nvml = typeof(NvmlSensor);
        var build = nvml.GetMethod("BuildLibraryCandidates", flags, null, Type.EmptyTypes, null);
        var candidates = build?.Invoke(null, null) as string[] ?? Array.Empty<string>();
        string sys = Path.GetFullPath(Environment.SystemDirectory);
        string prefix = sys.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        T.Check(build != null
            && candidates.All(c => Path.IsPathRooted(c) && Path.GetFullPath(c).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)),
            "nvml: library candidates are full paths inside System32");
        // На машине без драйвера NVIDIA список кандидатов пуст — это нормально, поэтому саму сборку
        // проверяем на временной папке, похожей на System32 (CI-раннеры NVIDIA-драйвера не имеют).
        string fakeSys = Path.Combine(Path.GetTempPath(), "pulseeye-nvml-" + Guid.NewGuid().ToString("N"));
        try
        {
            string fakeRepo = Path.Combine(fakeSys, "DriverStore", "FileRepository", "nvtest.inf_amd64");
            Directory.CreateDirectory(fakeRepo);
            File.WriteAllBytes(Path.Combine(fakeSys, "nvml.dll"), new byte[1]);
            File.WriteAllBytes(Path.Combine(fakeRepo, "nvml.dll"), new byte[1]);
            string fakePrefix = Path.GetFullPath(fakeSys).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var buildFor = nvml.GetMethod("BuildLibraryCandidates", flags, null, new[] { typeof(string) }, null);
            var synthetic = buildFor?.Invoke(null, new object[] { fakeSys }) as string[] ?? Array.Empty<string>();
            T.Check(buildFor != null && synthetic.Length == 2
                && synthetic.All(c => Path.IsPathRooted(c) && Path.GetFullPath(c).StartsWith(fakePrefix, StringComparison.OrdinalIgnoreCase)),
                "nvml: library candidates are built from a System32-like folder");
        }
        finally { try { Directory.Delete(fakeSys, true); } catch { } }
        var trusted = nvml.GetMethod("IsTrustedLibraryPath", flags);
        T.Check(trusted != null && trusted.Invoke(null, new object[] { temp }) is false
            && trusted.Invoke(null, new object[] { "nvml.dll" }) is false,
            "nvml: a bare name or a file outside System32 is not a trusted library");
        string kernel = Path.Combine(Environment.SystemDirectory, "kernel32.dll");
        if (trusted != null && TrustedPath.IsAdminOnlyWritable(kernel))
            T.Check(trusted.Invoke(null, new object[] { kernel }) is true, "nvml: an admin-protected System32 library is accepted");
        if (candidates.Length > 0 && trusted != null)
            T.Check(trusted.Invoke(null, new object[] { candidates[0] }) is true, "nvml: the first candidate is a trusted library");
        if (trusted != null)
        {
            // С CWD = System32 относительный путь «nvml.dll» иначе указывал бы прямо на системную библиотеку.
            string oldCwd = Directory.GetCurrentDirectory();
            try
            {
                Directory.SetCurrentDirectory(Environment.SystemDirectory);
                T.Check(trusted.Invoke(null, new object[] { "nvml.dll" }) is false && trusted.Invoke(null, new object[] { "kernel32.dll" }) is false,
                    "nvml: a relative library name stays untrusted even from System32");
                if (TrustedPath.IsAdminOnlyWritable(kernel))
                    T.Check(trusted.Invoke(null, new object[] { kernel }) is true,
                        "nvml: the full System32 path is still trusted from inside System32");
            }
            finally { Directory.SetCurrentDirectory(oldCwd); }
        }

        // Сам запуск повышенного помощника из незащищённой копии отказывает до Process.Start (без окна UAC).
        if (!TrustedPath.IsProtectedInstallation(Environment.ProcessPath))
        {
            string? saved = Environment.GetEnvironmentVariable("PULSEEYE_HELPER_NOELEVATE");
            string? refused = null;
            try
            {
                Environment.SetEnvironmentVariable("PULSEEYE_HELPER_NOELEVATE", null);
                var start = typeof(HelperClient).GetMethod("StartProcess", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var client = new HelperClient();
                try { start?.Invoke(client, null); }
                catch (System.Reflection.TargetInvocationException ex) { refused = ex.InnerException?.Message; }
            }
            finally { Environment.SetEnvironmentVariable("PULSEEYE_HELPER_NOELEVATE", saved); }
            T.Check(refused != null && refused.Contains("Program Files"),
                $"helper: an unprotected copy cannot start the elevated helper [{refused}]");
            bool removed = ScheduledTaskHelper.Uninstall(out LocText message);
            T.Check(!removed && message.ToString().Contains("Program Files"),
                $"task: an unprotected copy cannot elevate even to remove the scheduled task [{message}]");
        }

        // PawnIO: официальный установщик из репозитория проходит проверку SHA-256 и подписи, подменённый — нет.
        string pawnIo = Path.Combine(AppContext.BaseDirectory, "Resources", "PawnIO_setup.exe");
        T.Check(File.Exists(pawnIo) && PawnIoTrust.IsExpectedInstaller(pawnIo),
            "pawnio: the bundled official installer matches the pinned SHA-256 and signature");
        string missing = Path.Combine(Path.GetTempPath(), "pulseeye-missing-" + Guid.NewGuid().ToString("N") + ".exe");
        T.Check(!PawnIoTrust.IsExpectedInstaller(null) && !PawnIoTrust.IsExpectedInstaller("")
            && !PawnIoTrust.IsExpectedInstaller(missing), "pawnio: a missing or empty file is refused");
        string tampered = Path.Combine(Path.GetTempPath(), "PawnIO_setup_tampered_" + Guid.NewGuid().ToString("N") + ".exe");
        try
        {
            if (File.Exists(pawnIo))
            {
                byte[] bytes = File.ReadAllBytes(pawnIo);
                bytes[bytes.Length / 2] ^= 0xFF;
                File.WriteAllBytes(tampered, bytes);
                T.Check(!PawnIoTrust.IsExpectedInstaller(tampered), "pawnio: a modified installer is refused");
            }
        }
        finally { try { if (File.Exists(tampered)) File.Delete(tampered); } catch { } }

        // Аргумент установки драйвера добавляется только при согласии и только если драйвера ещё нет.
        T.Check(HelperClient.HelperArguments(allowPawnIoInstall: false, driverInstalled: false) == "--helper"
            && HelperClient.HelperArguments(allowPawnIoInstall: true, driverInstalled: true) == "--helper"
            && HelperClient.HelperArguments(allowPawnIoInstall: true, driverInstalled: false) == "--helper --install-pawnio",
            "helper: PawnIO installation argument is passed only with explicit consent and when the driver is missing");
    }

    private static void Updates()
    {
        T.Check(UpdateService.IsTrustedDownloadUrl("https://github.com/Volmemarus362/PulseEye/releases/download/v3.0.0/PulseEye-Setup-3.0.0.exe")
            && UpdateService.IsTrustedDownloadUrl("https://objects.githubusercontent.com/x"), "update: our releases are trusted");
        T.Check(new[] { "http://github.com/Volmemarus362/PulseEye/x", "https://github.com/other/PulseEye/x", "https://github.com.evil.test/Volmemarus362/PulseEye/x",
            "https://evil.test/github.com", "https://objects.githubusercontent.com.evil.test/x", "file:///c:/x.exe", "", null }.All(u => !UpdateService.IsTrustedDownloadUrl(u)), "update: other addresses are refused");

        // AppId в коде и в установщике должен совпадать: по нему копия в Program Files узнаётся и без unins*.exe.
        string iss = Path.Combine(SourceRoot(), "installer", "PulseEye.iss");
        T.Check(File.Exists(iss) && File.ReadAllText(iss).Contains("AppId={" + UpdateService.InstallerAppId),
            "update: installer AppId matches UpdateService.InstallerAppId");

        // Копия без unins*.exe и без записи в реестре — не установленная; unins000.exe рядом с exe делает её установленной.
        string plain = Path.Combine(Path.GetTempPath(), "PulseEye-installed-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(plain);
            T.Check(!UpdateService.IsInstalledCopy(plain), "update: a folder without an uninstaller and registry entry is not an installed copy");
            File.WriteAllText(Path.Combine(plain, "unins001.exe"), "");
            T.Check(UpdateService.IsInstalledCopy(plain), "update: an uninstaller next to the exe marks the copy as installed");
        }
        finally { try { Directory.Delete(plain, true); } catch { } }

        // Пункт 05: сохранение области и каталога тихого обновления. Запись реестра имитируется подменой
        // поиска InstallLocation; реальная установка в этих проверках не выполняется.
        string pf = Path.Combine("C:\\", "Program Files");
        string allUsersDir = Path.Combine(pf, "PulseEye");
        string currentUserDir = Path.Combine("C:\\Users", "Иван Петров", "AppData", "Local", "Programs", "PulseEye");
        string scoopDir = Path.Combine("C:\\Users", "Иван Петров", "scoop", "apps", "pulseeye", "current");
        T.Check(File.ReadAllText(iss).Contains("PrivilegesRequiredOverridesAllowed=dialog commandline"),
            "update 05: installer accepts /CURRENTUSER and /ALLUSERS from the command line");
        string? allUsersScope = UpdateService.InstallScope(allUsersDir + "\\",
            (hive, view) => hive == RegistryHive.LocalMachine && view == RegistryView.Registry64 ? allUsersDir.ToUpperInvariant() + "\\" : null);
        T.Check(allUsersScope == "/ALLUSERS" && UpdateService.ResolveInstallDestination(allUsersScope, allUsersDir + "\\") == allUsersDir,
            "update 05: all-users install keeps /ALLUSERS and its own directory");
        string? currentUserScope = UpdateService.InstallScope(currentUserDir,
            (hive, view) => hive == RegistryHive.CurrentUser && view == RegistryView.Registry64 ? currentUserDir + "\\" : null);
        T.Check(currentUserScope == "/CURRENTUSER" && UpdateService.ResolveInstallDestination(currentUserScope, currentUserDir) == currentUserDir
            && currentUserDir.Contains(' ') && currentUserDir.Any(c => c > 127),
            "update 05: per-user install with spaces and Cyrillic keeps /CURRENTUSER and its directory");
        T.Check(UpdateService.InstallScope(currentUserDir,
                (hive, view) => hive == RegistryHive.CurrentUser && view == RegistryView.Registry32 ? currentUserDir : null) == "/CURRENTUSER",
            "update 05: a per-user entry in the 32-bit registry view is recognized too");
        T.Check(UpdateService.InstallScope(allUsersDir, (hive, _) => hive == RegistryHive.LocalMachine ? Path.Combine("C:\\", "Games", "PulseEye") : null) == null
            && UpdateService.InstallScope(allUsersDir, (hive, _) => hive == RegistryHive.LocalMachine ? allUsersDir + "-old" : null) == null,
            "update 05: a registry entry for another directory (including a prefix) does not claim the copy");
        T.Check(UpdateService.InstallScope(allUsersDir, (_, _) => null) == null
            && UpdateService.ResolveInstallScope(null) == "/ALLUSERS"
            && UpdateService.ResolveInstallDestination(null, scoopDir, pf) == allUsersDir
            && UpdateService.ResolveInstallScope(currentUserScope) == "/CURRENTUSER",
            "update 05: ZIP/Scoop copy goes to /ALLUSERS Program Files\\PulseEye, not over its own folder");
        T.Check(UpdateService.TrimDirectory("D:\\") == "D:\\" && UpdateService.TrimDirectory(allUsersDir + "\\") == allUsersDir,
            "update 05: trimming a directory keeps the drive root intact");
        T.Check(UpdateService.InstallScope(allUsersDir,
                (hive, view) => hive == RegistryHive.LocalMachine && view == RegistryView.Registry64 ? allUsersDir
                    : hive == RegistryHive.CurrentUser ? allUsersDir : null) == "/ALLUSERS",
            "update 05: an all-users entry wins over a stray current-user entry for the same directory");
    }

    private static string SourceRoot([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));

    private static void UpdateHardening()
    {
        // Непроверенный в этой сессии файл нельзя передать установщику даже под видом обновления.
        string temp = Path.Combine(Path.GetTempPath(), "PulseEye-update-" + Guid.NewGuid().ToString("N") + ".exe");
        try
        {
            File.WriteAllText(temp, "not a verified installer");
            bool refused = false;
            try { UpdateService.ScheduleInstaller(temp); }
            catch (LocException ex) { refused = ex.Message.Contains("SHA-256"); }
            T.Check(refused, "update: an installer without a verified hash in this session is refused");
            T.Check(!File.Exists(temp + ".log"), "update: a refused installer is never launched");
        }
        finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }

        var field = typeof(UpdateService).GetField("InstallScript", BindingFlags.NonPublic | BindingFlags.Static);
        string script = field?.GetValue(null) as string ?? "";
        int open = script.IndexOf("::Open($env:PULSEEYE_UPDATE_SETUP,'Open','Read','Read')", StringComparison.Ordinal);
        int start = script.IndexOf("Start-Process -FilePath $env:PULSEEYE_UPDATE_SETUP", StringComparison.Ordinal);
        T.Check(open > 0 && start > open && script.Contains("PULSEEYE_UPDATE_SHA256") && script.Contains("SHA256]::Create()")
            && script.Contains("if ($actual -eq $env:PULSEEYE_UPDATE_SHA256)"),
            "update: the script hashes the file while holding it open and only then starts it");
        T.Check(script.Contains("$lock.Dispose(); $lock = $null") && script.Contains("if ($lock) { $lock.Dispose() }"),
            "update: the file is unlocked after the process starts and on any failure");
        T.Check(script.Contains("'/DIR=\"' + $env:PULSEEYE_UPDATE_DIR + '\"'") && script.Contains("$env:PULSEEYE_UPDATE_SCOPE")
            && script.Contains("'--update-failed'") && script.Contains("$ok = $p.ExitCode -eq 0"),
            "update 05: the script passes the quoted /DIR and the install scope, and relaunches with --update-failed after a failed setup");
    }

    private sealed class FakeFanHardware : IFanHardware
    {
        public object SyncRoot { get; } = new();
        public IReadOnlyList<IHardware> Hardware { get; } = Array.Empty<IHardware>();
        public void UpdateAll() { }
    }

    private static void ZoneMark()
    {
        // A9: снимаем метку Интернета только с собственных PulseEye.exe/PulseEye.dll в корне
        // приложения; чужие файлы и вложенные подпапки не трогаем.
        string root = Path.Combine(Path.GetTempPath(), "pulseeye-zone-" + Guid.NewGuid().ToString("N"));
        bool HasZone(string path)
        {
            try { return File.Exists(path + ":Zone.Identifier") && File.ReadAllText(path + ":Zone.Identifier").Length > 0; }
            catch { return false; }
        }
        void Mark(string path)
        {
            File.WriteAllText(path, "x");
            File.WriteAllText(path + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
        }
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "nested"));
            string ownExe = Path.Combine(root, "PulseEye.exe");
            string ownDll = Path.Combine(root, "PulseEye.dll");
            string foreign = Path.Combine(root, "foreign.dll");
            string nestedExe = Path.Combine(root, "nested", "PulseEye.exe");
            Mark(ownExe);
            Mark(ownDll);
            Mark(foreign);
            Mark(nestedExe);
            int removed = ZoneUnblocker.TryClearOwnFiles(root, new[] { "PulseEye.exe", "PulseEye.dll" });
            T.Check(removed == 2 && !HasZone(ownExe) && !HasZone(ownDll),
                "zone: own top-level binaries lose the internet mark");
            T.Check(HasZone(foreign) && HasZone(nestedExe),
                "zone: foreign files and nested subfolders keep their Zone.Identifier");
        }
        finally { try { Directory.Delete(root, recursive: true); } catch { } }
    }

    private static void PipeTrust()
    {
        uint self = (uint)Environment.ProcessId;
        string image = PipePeer.GetImagePath(self);
        T.Check(Environment.ProcessPath is { Length: > 0 } own &&
                string.Equals(Path.GetFullPath(image), Path.GetFullPath(own), StringComparison.OrdinalIgnoreCase),
            "pipe: the image path of the client process is resolved");
        T.Check(PipePeer.IsExpectedPulseEyeProcess(self, requireElevated: false) && PipePeer.IsCurrentUserOrInteractive(self),
            "pipe: our own process is a valid PulseEye peer");
        T.Check(!PipePeer.IsExpectedPulseEyeProcess(0, requireElevated: false) && !PipePeer.IsCurrentUserOrInteractive(0),
            "pipe: an empty process id is not trusted");

        T.Check(FanCommandParser.TryParse("""{"cmd":"hello","auth":"deadbeef"}""", out var withAuth, out _) && withAuth?.Auth == "deadbeef",
            "fan: the session secret is parsed");
        T.Check(!FanCommandParser.TryParse("""{"cmd":"hello","auth":123}""", out _, out _)
            && !FanCommandParser.TryParse("{\"cmd\":\"hello\",\"auth\":\"" + new string('a', 129) + "\"}", out _, out _),
            "fan: a non-string or oversized secret is refused");
        T.Check(FanCommandParser.TryParse("""{"cmd":"hello"}""", out var noAuth, out _) && noAuth?.Auth == null,
            "fan: an old request without the secret parses and then fails the check");

        // DACL канала датчиков: без «Все пользователи» (AU) и «Authenticated Users», с текущим пользователем и запретом сети.
        var securityMethod = typeof(SensorsHost).GetMethod("CreatePipeSecurity", BindingFlags.NonPublic | BindingFlags.Static);
        string sddl = (securityMethod?.Invoke(null, null) as ObjectSecurity)?.GetSecurityDescriptorSddlForm(AccessControlSections.Access) ?? "";
        string me = WindowsIdentity.GetCurrent().User?.Value ?? "";
        // В SDDL встроенная учётная запись локального администратора сокращается до LA (например, на CI-раннерах GitHub).
        bool meAllowed = me.Length == 0 || sddl.Contains(";;;" + me + ")")
            || (me.EndsWith("-500", StringComparison.Ordinal) && sddl.Contains(";;;LA)"));
        T.Check(sddl.Length > 0 && !sddl.Contains(";;;AU)") && !sddl.Contains(";;;WD)") && !sddl.Contains(";;;AC)")
            && sddl.Contains(";;;SY)") && sddl.Contains(";;;BA)") && sddl.Contains(";;;NU)")
            && meAllowed,
            $"pipe: the sensor DACL denies Network and has no Everyone/Authenticated Users allow-aces [{sddl}]");

        // Проверка секрета на реальном канале вентиляторов.
        string control = "PulseEye.Fans.Test." + Guid.NewGuid().ToString("N");
        string gpu = "PulseEye.Gpu.Test." + Guid.NewGuid().ToString("N");
        string? saved = Environment.GetEnvironmentVariable("PULSEEYE_HELPER_NOELEVATE");
        Environment.SetEnvironmentVariable("PULSEEYE_HELPER_NOELEVATE", "1");
        FanHelperHost? host = null;
        try
        {
            host = new FanHelperHost(new FakeFanHardware(), _ => { }, () => new FakeFan(), control, gpu, auth: "s3cret");
            host.Start();
            string Ask(string? secret)
            {
                using var client = new FanControlClient(control, secret == null ? null : () => secret);
                client.ConnectAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                var reply = client.SendAsync(new FanCommandRequest { Cmd = "hello" }, TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                return reply.Ok ? "ok" : (reply.Error.ToString().Length > 0 ? reply.Error.ToString() : "error");
            }
            string wrong = Ask("wrong");
            T.Check(wrong.Contains("authentication required"), $"fan: a command with a wrong secret is rejected [{wrong}]");
            string missing = Ask(null);
            T.Check(missing.Contains("authentication required"), $"fan: a command without a secret is rejected [{missing}]");
            T.Check(Ask("s3cret") == "ok", "fan: a command with the right secret is accepted");
        }
        finally
        {
            host?.Dispose();
            Environment.SetEnvironmentVariable("PULSEEYE_HELPER_NOELEVATE", saved);
        }
    }

    private sealed class NoPowerPlans : IPowerPlanSwitcher
    {
        public Guid? GetActiveScheme() => null;
        public bool SetActiveScheme(Guid scheme) => false;
    }

    private sealed class FakePowerPlans : IPowerPlanSwitcher
    {
        public Guid? Active { get; set; }
        public bool Succeed { get; set; } = true;
        public Guid? GetActiveScheme() => Active;
        public bool SetActiveScheme(Guid scheme)
        {
            if (!Succeed) return false;
            Active = scheme;
            return true;
        }
    }

    private static void Profiles()
    {
        var none = Array.Empty<GameProfileConfig>();
        GameProfileConfig P(string process, string fan = "game") { var p = new GameProfileConfig { MatchProcess = process, FanMode = fan }; p.Normalize(); return p; }
        T.Check(GameProfilesEditor.Validate(P("cs2"), none).IsEmpty, "profiles: a complete profile is accepted");
        T.Check(!GameProfilesEditor.Validate(P(""), none).IsEmpty && !GameProfilesEditor.Validate(P("cs2", ""), none).IsEmpty
            && !GameProfilesEditor.Validate(P("a|b"), none).IsEmpty, "profiles: no process, no action or a bad name is refused");
        T.Check(!GameProfilesEditor.Validate(P("CS2"), new[] { P("cs2") }).IsEmpty, "profiles: a duplicate process is refused");
        var cfg = new AppSettings { GameProfilesEnabled = true, GameProfiles = new() { P("cs2"), P("witcher3") } };
        cfg.GameProfiles[1].Enabled = false;
        T.Check(GameProfileService.MatchProfile("cs2", cfg) == cfg.GameProfiles[0] && GameProfileService.MatchProfile("witcher3", cfg) != cfg.GameProfiles[1], "profiles: matched by process, switched-off ones are ignored");

        // Лимит мощности GPU после игры, после сбоя и после перезагрузки
        string dir = Path.Combine(Path.GetTempPath(), "PulseEye-limit-" + Guid.NewGuid().ToString("N"));
        try
        {
            var now = new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
            var limited = new GameProfileConfig { MatchProcess = "cs2", GpuPowerLimitPercent = 70 };
            cfg = new AppSettings { GameProfilesEnabled = true, GameProfiles = new() { limited } };
            GameProfileService New() => new(new NoPowerPlans(), TimeSpan.FromSeconds(5), () => now, journal: new PowerPlanJournal(dir));
            SensorSnapshot Card(double watts, string game = "") => new() { FpsOk = game.Length > 0, Fps = 100, FpsLabel = game, GpuPowerDefaultW = 200, GpuPowerLimitW = watts };
            var gp = New();
            T.Check(gp.Evaluate(Card(180, "cs2"), cfg)?.SetGpuPowerLimitPercent == 70, "power: the profile limit is applied in the game");
            now = now.AddSeconds(10);
            T.Check(gp.Evaluate(Card(140), cfg)?.SetGpuPowerLimitPercent == 90, "power: the previous limit is returned after the game");
            gp.Evaluate(Card(140, "cs2"), cfg);
            now = now.AddSeconds(10);
            T.Check(gp.Evaluate(Card(140), cfg)?.SetGpuPowerLimitPercent == 90, "power: a return that has not reached the card is not mistaken for the user's limit");
            gp = New();
            T.Check(gp.Evaluate(Card(140), cfg)?.SetGpuPowerLimitPercent == 90 && gp.Evaluate(Card(180), cfg) == null, "power: the limit is returned after a crash");
            T.Check(new PowerPlanJournal(dir).GpuPowerLimit == null, "power: once the card confirms the limit, it is forgotten");
            gp.Evaluate(Card(180, "cs2"), cfg);
            T.Check(New().Evaluate(Card(200), cfg) == null && new PowerPlanJournal(dir).GpuPowerLimit == null, "power: after a reboot the card's own limit is left alone");

            // A5: ручная команда сообщает профилю об изменении только при успехе.
            // Отказ оставляет журнал и возврат лимита после игры; успех снимает журнал.
            gp = New();
            T.Check(gp.Evaluate(Card(180, "cs2"), cfg)?.SetGpuPowerLimitPercent == 70, "A5: the profile limit is applied before a manual attempt");
            var reading = new GpuReading { PowerDefaultW = 200, PowerLimitW = 180 };
            var refused = new GpuFanSupervisor(FakeNvml(() => 50, out _, 180000, 200000), () => false, _ => new GpuHelperReply());
            var refusedResult = refused.SetPowerLimitPercent(100, reading);
            if (refusedResult.Ok) gp.NotifyManualUiChange(powerLimit: true);
            T.Check(!refusedResult.Ok && new PowerPlanJournal(dir).GpuPowerLimit != null, "A5: a refused manual command keeps the restore journal");
            now = now.AddSeconds(10);
            T.Check(gp.Evaluate(Card(140), cfg)?.SetGpuPowerLimitPercent == 90, "A5: after a refusal the profile still restores the card's limit");

            gp = New();
            gp.Evaluate(Card(180, "cs2"), cfg);
            uint written = 0;
            using var acceptedSensor = FakeNvml(() => 50, out _, 180000, 200000, mw => { written = mw; return 0; });
            var accepted = new GpuFanSupervisor(acceptedSensor, () => false, _ => new GpuHelperReply());
            var acceptedResult = accepted.SetPowerLimitPercent(100, reading);
            if (acceptedResult.Ok) gp.NotifyManualUiChange(powerLimit: true);
            T.Check(acceptedResult.Ok && written == 200000 && new PowerPlanJournal(dir).GpuPowerLimit == null,
                "A5: a successful manual command clears the restore journal");
            now = now.AddSeconds(10);
            var exitAfterManual = gp.Evaluate(Card(200), cfg);
            T.Check(exitAfterManual?.SetGpuPowerLimitPercent == null && exitAfterManual?.RestoreStockPowerLimit != true,
                "A5: after a successful manual change the game exit does not restore the old limit");
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }

        // Журнал схемы питания: удаляется только после подтверждённого восстановления,
        // а при сбое остаётся для повтора на следующем запуске.
        string planDir = Path.Combine(Path.GetTempPath(), "PulseEye-plan-" + Guid.NewGuid().ToString("N"));
        try
        {
            Guid balanced = WindowsPowerPlanSwitcher.Balanced, high = WindowsPowerPlanSwitcher.HighPerformance;
            string journalPath = Path.Combine(planDir, "power-plan.restore");
            var planCfg = new AppSettings { GameProfilesEnabled = true, GameProfiles = new() { new GameProfileConfig { MatchProcess = "cs2", WindowsPowerPlan = "high_performance" } } };
            var game = new SensorSnapshot { FpsOk = true, Fps = 100, FpsLabel = "cs2" };
            var idle = new SensorSnapshot { FpsOk = false };
            DateTime clock = new(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);

            var power = new FakePowerPlans { Active = balanced };
            var svc = new GameProfileService(power, TimeSpan.FromSeconds(5), () => clock, journal: new PowerPlanJournal(planDir));
            T.Check(svc.Evaluate(game, planCfg)?.SetPowerPlan == "high_performance" && power.Active == high && File.Exists(journalPath),
                "plan: the game scheme is applied and journaled");
            power.Succeed = false;
            clock = clock.AddSeconds(10);
            var exit = svc.Evaluate(idle, planCfg);
            T.Check(exit != null && exit.SetPowerPlan == null && power.Active == high && File.Exists(journalPath),
                "plan: a failed restore keeps the journal");

            // Перезапуск при недоступной схеме: журнал не теряется.
            var retry = new GameProfileService(power, TimeSpan.FromSeconds(5), () => clock, journal: new PowerPlanJournal(planDir));
            T.Check(power.Active == high && File.Exists(journalPath), "plan: a failed recovery keeps the journal for the next start");

            // Следующий запуск: восстановление удалось — журнал удаляется.
            power.Succeed = true;
            var recovered = new GameProfileService(power, TimeSpan.FromSeconds(5), () => clock, journal: new PowerPlanJournal(planDir));
            T.Check(power.Active == balanced && !File.Exists(journalPath), "plan: a confirmed recovery forgets the journal");

            // Схему сменил сам пользователь — их выбор важнее, журнал устарел.
            new PowerPlanJournal(planDir).Remember(balanced, high);
            power.Active = WindowsPowerPlanSwitcher.UltimatePerformance;
            var userChoice = new GameProfileService(power, TimeSpan.FromSeconds(5), () => clock, journal: new PowerPlanJournal(planDir));
            T.Check(power.Active == WindowsPowerPlanSwitcher.UltimatePerformance && !File.Exists(journalPath),
                "plan: a scheme changed by the user is left alone and the journal is forgotten");

            // Windows не сообщила активную схему — журнал остаётся.
            new PowerPlanJournal(planDir).Remember(balanced, high);
            power.Active = null;
            var unknown = new GameProfileService(power, TimeSpan.FromSeconds(5), () => clock, journal: new PowerPlanJournal(planDir));
            T.Check(File.Exists(journalPath), "plan: an unknown active scheme keeps the journal");

            // Битый журнал — удаляется с диагностикой.
            File.WriteAllText(journalPath, "not-a-journal");
            var broken = new GameProfileService(power, TimeSpan.FromSeconds(5), () => clock, journal: new PowerPlanJournal(planDir));
            T.Check(!File.Exists(journalPath), "plan: a corrupted journal is dropped");
        }
        finally { if (Directory.Exists(planDir)) Directory.Delete(planDir, recursive: true); }

        // A6: сбой записи журнала останавливает изменение, старая запись не портится,
        // а незавершённое восстановление находится в запасном каталоге после переезда настроек.
        string a6Dir = Path.Combine(Path.GetTempPath(), "PulseEye-a6-" + Guid.NewGuid().ToString("N"));
        string a6Root = Path.Combine(Path.GetTempPath(), "PulseEye-a6-settings-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(a6Dir);
            Guid a6Balanced = WindowsPowerPlanSwitcher.Balanced, a6High = WindowsPowerPlanSwitcher.HighPerformance;
            var a6PlanCfg = new AppSettings { GameProfilesEnabled = true, GameProfiles = new() { new GameProfileConfig { MatchProcess = "cs2", WindowsPowerPlan = "high_performance" } } };
            var a6Game = new SensorSnapshot { FpsOk = true, Fps = 100, FpsLabel = "cs2" };
            DateTime a6Now = new(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
            string a6PlanPath = Path.Combine(a6Dir, "power-plan.restore");
            string a6LimitPath = Path.Combine(a6Dir, "gpu-power-limit.restore");
            var a6Power = new FakePowerPlans { Active = a6Balanced };
            using (new FileStream(a6PlanPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                var a6Svc = new GameProfileService(a6Power, TimeSpan.FromSeconds(5), () => a6Now, journal: new PowerPlanJournal(a6Dir));
                var a6Act = a6Svc.Evaluate(a6Game, a6PlanCfg);
                T.Check(a6Act?.SetPowerPlan == null && a6Power.Active == a6Balanced && !a6Svc.Warning.IsEmpty,
                    "A6: a journal write failure stops the power plan change");
            }
            var a6LimitCfg = new AppSettings { GameProfilesEnabled = true, GameProfiles = new() { new GameProfileConfig { MatchProcess = "cs2", GpuPowerLimitPercent = 70 } } };
            using (new FileStream(a6LimitPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                var a6LimitSvc = new GameProfileService(new NoPowerPlans(), TimeSpan.FromSeconds(5), () => a6Now, journal: new PowerPlanJournal(a6Dir));
                var a6LimitAct = a6LimitSvc.Evaluate(new SensorSnapshot { FpsOk = true, Fps = 100, FpsLabel = "cs2", GpuPowerDefaultW = 200, GpuPowerLimitW = 180 }, a6LimitCfg);
                T.Check(a6LimitAct?.SetGpuPowerLimitPercent == null && !a6LimitSvc.Warning.IsEmpty,
                    "A6: a journal write failure stops the GPU power limit change");
            }
            string a6Old = a6Balanced.ToString("D") + "|" + a6High.ToString("D");
            File.WriteAllText(a6PlanPath, a6Old);
            using (new FileStream(a6PlanPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                T.Check(!new PowerPlanJournal(a6Dir).Remember(a6Balanced, WindowsPowerPlanSwitcher.UltimatePerformance),
                    "A6: a failed journal write is reported");
            }
            T.Check(File.ReadAllText(a6PlanPath) == a6Old, "A6: a failed write leaves the previous journal intact");
            File.WriteAllText(a6PlanPath + ".999.tmp", "garbage");
            File.WriteAllText(a6LimitPath, "not-a-percent");
            a6Power.Active = a6High;
            T.Check(new PowerPlanJournal(a6Dir).RecoverAfterCrash(a6Power) && a6Power.Active == a6Balanced,
                "A6: a complete journal is recovered and temp files are ignored");
            T.Check(new PowerPlanJournal(a6Dir).GpuPowerLimit == null, "A6: an incomplete limit journal does not trigger a false restore");

            string a6Primary = Path.Combine(a6Root, "roaming"), a6Fallback = Path.Combine(a6Root, "portable");
            Directory.CreateDirectory(a6Primary);
            Directory.CreateDirectory(a6Fallback);
            File.WriteAllText(Path.Combine(a6Primary, "settings.json"), """{"Language":"de","SavedAtUtc":"2026-01-01T10:00:00Z"}""");
            File.WriteAllText(Path.Combine(a6Fallback, "settings.json"), """{"Language":"ja","SavedAtUtc":"2026-01-01T12:00:00Z"}""");
            var a6Store = new SettingsService(new[] { a6Primary, a6Fallback });
            var a6LoadedSettings = a6Store.Load();
            T.Check(a6Store.DirectoryPath == a6Fallback, "A6: the settings directory is the folder actually used");
            string a6FallbackPlan = Path.Combine(a6Fallback, "power-plan.restore");
            File.WriteAllText(a6FallbackPlan, a6Old);
            File.WriteAllText(Path.Combine(a6Fallback, "gpu-power-limit.restore"), "90");
            T.Check(a6Store.TryUsePrimary(a6LoadedSettings) && a6Store.DirectoryPath == a6Primary,
                "A6: after consolidation the settings folder changes");
            a6Power.Active = a6High;
            var a6Recover = new GameProfileService(a6Power, TimeSpan.FromSeconds(5), () => a6Now,
                journal: new PowerPlanJournal(a6Store.DirectoryPath, a6Store.SaveDirectories));
            T.Check(a6Power.Active == a6Balanced, "A6: a plan journal in the previous settings folder is found after a folder change");
            T.Check(!File.Exists(a6FallbackPlan), "A6: the recovered journal is removed from the previous folder");
            T.Check(a6Recover.Evaluate(new SensorSnapshot { GpuPowerDefaultW = 200, GpuPowerLimitW = 160 }, a6LimitCfg)?.SetGpuPowerLimitPercent == 90,
                "A6: a GPU limit journal in the previous settings folder is found after a folder change");
        }
        finally
        {
            try { Directory.Delete(a6Dir, recursive: true); } catch { }
            try { Directory.Delete(a6Root, recursive: true); } catch { }
        }

        // A7: кандидат общей игры ждёт непрерывного наблюдения; разрыв или смена игры начинают отсчёт заново.
        string a7Dir = Path.Combine(Path.GetTempPath(), "PulseEye-a7-" + Guid.NewGuid().ToString("N"));
        try
        {
            var a7Cfg = new AppSettings { GameProfilesEnabled = true, GameProfiles = new() { new GameProfileConfig { MatchProcess = "*", FanMode = "game" } } };
            SensorSnapshot A7Game(string name = "cs2") => new() { FpsOk = true, Fps = 100, FpsLabel = name };
            DateTime a7Clock = new(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
            GameProfileService A7Svc() => new(new NoPowerPlans(), TimeSpan.FromSeconds(5), () => a7Clock, looksLikeGame: _ => true,
                journal: new PowerPlanJournal(a7Dir));
            var a7Svc = A7Svc();
            T.Check(a7Svc.Evaluate(A7Game(), a7Cfg) == null, "A7: a generic profile waits for continuous observation");
            a7Clock = a7Clock.AddSeconds(3);
            T.Check(a7Svc.Evaluate(A7Game(), a7Cfg) == null, "A7: three seconds are not enough");
            a7Clock = a7Clock.AddSeconds(1);
            T.Check(a7Svc.Evaluate(A7Game(), a7Cfg)?.SetFanMode == "game", "A7: four continuous seconds admit the generic profile");

            a7Clock = a7Clock.AddSeconds(10);
            var a7Break = A7Svc();
            T.Check(a7Break.Evaluate(A7Game(), a7Cfg) == null, "A7: a new game wait starts from zero");
            a7Clock = a7Clock.AddSeconds(3);
            T.Check(a7Break.Evaluate(A7Game(), a7Cfg) == null, "A7: the candidate is still waiting");
            T.Check(a7Break.Evaluate(new SensorSnapshot { FpsOk = false }, a7Cfg) == null, "A7: an observation gap does not admit the profile");
            a7Clock = a7Clock.AddSeconds(1);
            T.Check(a7Break.Evaluate(A7Game(), a7Cfg) == null, "A7: the wait restarts after an observation gap");
            a7Clock = a7Clock.AddSeconds(4);
            T.Check(a7Break.Evaluate(A7Game(), a7Cfg)?.SetFanMode == "game", "A7: the generic profile is admitted after a full new wait");

            a7Clock = a7Clock.AddSeconds(10);
            var a7Switch = A7Svc();
            T.Check(a7Switch.Evaluate(A7Game(), a7Cfg) == null, "A7: switching test starts from zero");
            a7Clock = a7Clock.AddSeconds(3);
            T.Check(a7Switch.Evaluate(A7Game("witcher3"), a7Cfg) == null, "A7: changing the game never inherits the previous wait");
            a7Clock = a7Clock.AddSeconds(4);
            T.Check(a7Switch.Evaluate(A7Game("witcher3"), a7Cfg)?.SetFanMode == "game", "A7: the new game gets its own full wait");
        }
        finally { try { Directory.Delete(a7Dir, recursive: true); } catch { } }
    }

    private static void Texts()
    {
        var text = new LocText("Лимит мощности: {0} Вт ({1}%)", 200, 90);
        var back = JsonSerializer.Deserialize<LocText>(JsonSerializer.Serialize(text));
        T.Check(back.Key == text.Key && back.ToString() == text.ToString(), "text: a message survives the helper pipe and is translated by the reader");
        try
        {
            Loc.SetLanguage("en"); string en = back.ToString();
            Loc.SetLanguage("de"); string de = back.ToString();
            T.Check(en != de && en.Contains("200") && de.Contains("200") && !LocalizationCoverage.HasCyrillic(en), $"text: one message, two languages ({en} / {de})");
        }
        finally { Loc.SetLanguage("ru"); }
    }

    private static async Task WebPanel()
    {
        var now = new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
        const int port = 19846;
        string url = $"http://127.0.0.1:{port}";
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        async Task<HttpStatusCode> Get(string path, string? host = null, string? token = null)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url + path);
            if (host != null) req.Headers.Host = host;
            if (token != null) req.Headers.Add("X-PulseEye-Token", token);
            using var res = await http.SendAsync(req);
            return res.StatusCode;
        }

        T.Check(new[] { "'><script>alert(1)</script>", "x\" onload=\"y", null }.All(t => WebPanelServer.SanitizeTheme(t) == "horizon"), "web: unknown themes fall back to a safe one");

        // Только этот компьютер: PIN не нужен, чужой Host (DNS rebinding) отклоняется
        using (var local = new WebPanelServer(() => now))
        {
            T.Check(local.Start(port, lanAccess: false, "horizon", "123456"), "web: local server starts");
            T.Check(await Get("/api/snapshot") == HttpStatusCode.OK, "web: this computer needs no PIN");
            T.Check(await Get("/api/snapshot", host: "evil.test") == HttpStatusCode.Forbidden, "web: a foreign Host header is refused");
            string page = await http.GetStringAsync(url + "/?theme=%22%3E%3Cscript%3Ealert(1)%3C/script%3E");
            T.Check(!page.Contains("alert(1)"), "web: theme parameter cannot inject a script");

            using var ws = new ClientWebSocket();
            await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/ws"), CancellationToken.None);
            var buffer = new byte[65536];
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var first = await ws.ReceiveAsync(buffer, limit.Token);
            T.Check(first.MessageType == WebSocketMessageType.Text, "web: the first snapshot arrives right after connecting");
            local.PublishSnapshot(new SensorSnapshot { GpuOk = true, GpuName = "<img src=x>", GpuLoad = 71 });
            var live = await ws.ReceiveAsync(buffer, limit.Token);
            using (var json = JsonDocument.Parse(Encoding.UTF8.GetString(buffer, 0, live.Count)))
                T.Check(json.RootElement.GetProperty("gpu").GetProperty("load").GetDouble() == 71, "web: live data is pushed over WebSocket");
            using var foreign = new ClientWebSocket();
            foreign.Options.SetRequestHeader("Origin", "http://evil.test");
            bool refused = false;
            try { await foreign.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/ws"), limit.Token); } catch (WebSocketException) { refused = true; }
            T.Check(refused, "web: a page from another site cannot open the WebSocket");
        }

        // Доступ по сети: без PIN ничего не отдаётся, подбор блокируется
        using (var lan = new WebPanelServer(() => now))
        {
            T.Check(lan.Start(port, lanAccess: true, "horizon", "123456"), "web: LAN server starts");
            T.Check(await Get("/api/snapshot") == HttpStatusCode.Unauthorized && await Get("/") == HttpStatusCode.Unauthorized
                && await Get("/obs") == HttpStatusCode.Unauthorized, "web: LAN access requires the PIN on every page");
            T.Check(await Get("/api/snapshot?token=123456") == HttpStatusCode.OK && await Get("/api/snapshot", token: "123456") == HttpStatusCode.OK, "web: PIN works in the address and in the header");
            T.Check(lan.PhoneAccessUrl.Contains("token=123456") && lan.ObsUrl.Contains("token=123456"), "web: phone and OBS links already contain the PIN");
            // Адресная строка очищается от PIN: страница получает HttpOnly-cookie и работает без token в URL.
            var jar = new System.Net.CookieContainer();
            using (var browserHandler = new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = jar })
            using (var browser = new HttpClient(browserHandler) { Timeout = TimeSpan.FromSeconds(5) })
            {
                using (var res = await browser.GetAsync(url + "/?token=123456&theme=horizon"))
                {
                    string setCookie = res.Headers.TryGetValues("Set-Cookie", out var values) ? string.Join(";", values) : "";
                    T.Check(res.StatusCode == HttpStatusCode.Found && res.Headers.Location?.OriginalString == "/?theme=horizon",
                        "web: a page link with PIN redirects to the address without it");
                    T.Check(setCookie.Contains("pe_token=123456") && setCookie.Contains("HttpOnly") && setCookie.Contains("SameSite=Strict"),
                        "web: the PIN becomes an HttpOnly SameSite cookie");
                }
                using (var page = await browser.GetAsync(url + "/?theme=horizon"))
                {
                    string html = await page.Content.ReadAsStringAsync();
                    T.Check(page.StatusCode == HttpStatusCode.OK && html.Contains("new WebSocket") && !html.Contains("location.search"),
                        "web: the page works by cookie and does not read the PIN from the address");
                }
                using (var api = await browser.GetAsync(url + "/api/snapshot"))
                    T.Check(api.StatusCode == HttpStatusCode.OK, "web: API accepts the cookie");
            }
            using (var ws = new ClientWebSocket())
            {
                ws.Options.Cookies = new System.Net.CookieContainer();
                ws.Options.Cookies.Add(new Uri($"http://127.0.0.1:{port}/"), new System.Net.Cookie("pe_token", "123456"));
                await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/ws"), CancellationToken.None);
                T.Check(ws.State == WebSocketState.Open, "web: WebSocket accepts the cookie");
            }
            for (int i = 0; i < 10; i++) await Get("/api/snapshot?token=" + (200000 + i));
            T.Check(await Get("/api/snapshot?token=123456") == HttpStatusCode.TooManyRequests, "web: ten wrong PINs lock the address out");
            now = now.AddMinutes(6);
            T.Check(await Get("/api/snapshot?token=123456") == HttpStatusCode.OK, "web: the lockout ends after 5 minutes");
            for (int i = 0; i < 15; i++) await Get("/api/snapshot?token=654321");
            T.Check(await Get("/api/snapshot?token=123456") == HttpStatusCode.OK, "web: an old tab repeating the previous PIN does not lock the address out");
        }
    }

    private static void AutoStartSwitchTests()
    {
        // Успешное включение и выключение: запись Windows и профиль меняются вместе.
        bool os = false, desired = false, saved = false;
        var log = new List<string>();
        bool Ok(bool v, out LocText err) { err = LocText.Empty; os = v; return true; }
        var on = AutoStartSwitch.Apply(true, () => os, Ok, v => desired = v, () => { saved = true; return true; }, () => "", log.Add);
        T.Check(on.Ok && os && desired && saved && log.Count == 1, "autostart: enabling writes Windows and the profile together");
        var off = AutoStartSwitch.Apply(false, () => os, Ok, v => desired = v, () => true, () => "", log.Add);
        T.Check(off.Ok && !os && !desired && log.Count == 2, "autostart: disabling is the same single operation");

        // Запись Windows не удалась после частичного изменения — прежнее состояние возвращается,
        // профиль не меняется, причина отказа доступна пользователю.
        os = false; desired = false;
        int setCalls = 0;
        bool WriteThenFail(bool v, out LocText err)
        {
            err = new LocText("Ошибка записи автозапуска");
            os = v;
            setCalls++;
            return setCalls != 1;
        }
        var failed = AutoStartSwitch.Apply(true, () => os, WriteThenFail, v => desired = v, () => true, () => "", _ => { });
        T.Check(!failed.Ok && failed.ExitCode == 1 && !failed.Applied && failed.RolledBack && !os && !desired
            && failed.Error.Key == "Ошибка записи автозапуска",
            "autostart: a failed Windows write rolls back a partial change and keeps the profile unchanged");

        // Откат тоже не удался — состояние не скрывается: профиль отражает то, что реально в Windows.
        os = false; desired = false;
        bool StuckOn(bool v, out LocText err)
        {
            err = new LocText("Ошибка записи автозапуска");
            os = true;
            return false;
        }
        var stuck = AutoStartSwitch.Apply(true, () => os, StuckOn, v => desired = v, () => true, () => "", _ => { });
        T.Check(!stuck.Ok && !stuck.Applied && !stuck.RolledBack && os && desired,
            "autostart: a failed rollback is reported and the in-memory state matches the real Windows entry");
        os = false;

        // Профиль не сохранился (каталог недоступен, файл занят) — запись Windows возвращается,
        // иначе следующий запуск молча отменил бы выбор пользователя.
        var saveFail = AutoStartSwitch.Apply(true, () => os, Ok, v => desired = v, () => false, () => "Каталог недоступен", _ => { });
        T.Check(saveFail.ExitCode == 1 && saveFail.Applied && saveFail.RolledBack && !os && !desired
            && saveFail.Error.Key == "Не удалось сохранить настройки: {0}"
            && saveFail.Error.Args.Any(a => Equals(a, "Каталог недоступен")),
            "autostart: a profile save failure rolls back the Windows entry and reports the reason");

        // И откат записи не удался — честный код возврата и фактическое состояние в памяти.
        os = false; desired = false;
        int rollbackCalls = 0;
        bool FailsOnRollback(bool v, out LocText err)
        {
            err = LocText.Empty;
            rollbackCalls++;
            if (!v) return false;
            os = true;
            return true;
        }
        var worst = AutoStartSwitch.Apply(true, () => os, FailsOnRollback, v => desired = v, () => false, () => "Занято", _ => { });
        T.Check(worst.ExitCode == 1 && !worst.RolledBack && os && desired && rollbackCalls == 2,
            "autostart: when both the profile save and the rollback fail the result says so");

        string iss = File.ReadAllText(Path.Combine(SourceRoot(), "installer", "PulseEye.iss"));
        T.Check(iss.Contains("function SyncAutostart") && iss.Contains("CurStepChanged") && iss.Contains("AutostartSyncFailed")
            && !iss.Contains("Parameters: \"--installer-startup-on\""),
            "autostart: the installer applies the task through code and reports a failure");
    }

    private static void Firewall()
    {
        const string exe = @"C:\Apps\PulseEye\PulseEye.exe";
        static string Rule(string profile, string program, string port, string remote) =>
            "{\"Enabled\":\"True\",\"Direction\":\"Inbound\",\"Action\":\"Allow\",\"Profile\":\"" + profile +
            "\",\"Program\":\"" + program.Replace("\\", "\\\\") + "\",\"LocalPort\":\"" + port +
            "\",\"RemoteAddress\":" + remote + "}";
        static bool Match(string json)
        {
            using var doc = JsonDocument.Parse(json);
            return LanFirewallService.RuleMatches(doc.RootElement, exe, 9845);
        }
        T.Check(Match(Rule("Domain, Private, Public", exe, "9845", "[\"LocalSubnet\"]")),
            "firewall: a rule for all three profiles also covers a Public (home Wi-Fi default) network");
        T.Check(!Match(Rule("Domain, Private", exe, "9845", "[\"LocalSubnet\"]")),
            "firewall: a legacy Domain/Private rule is not enough on a Public network");
        T.Check(!Match(Rule("Public", exe, "9845", "[\"LocalSubnet\"]")),
            "firewall: a rule without Private/Domain is rejected");
        T.Check(!Match(Rule("Domain, Private, Public", @"C:\Other\App.exe", "9845", "[\"LocalSubnet\"]")),
            "firewall: a rule for another program is rejected");
        T.Check(!Match(Rule("Domain, Private, Public", exe, "9846", "[\"LocalSubnet\"]")),
            "firewall: a rule for another port is rejected");
        T.Check(!Match(Rule("Domain, Private, Public", exe, "9845", "[\"192.168.0.0/24\"]")),
            "firewall: a subnet-wide rule outside LocalSubnet is rejected");
    }
}
