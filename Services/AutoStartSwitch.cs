namespace PulseEye.Services;

/// <summary>
/// Переключение автозапуска как одна операция: запись Windows и профиль меняются вместе.
/// Если после изменения записи Windows профиль сохранить не удалось, запись возвращается
/// к прежнему состоянию: иначе файл настроек и система разошлись бы, а следующий запуск
/// молча отменил бы выбор пользователя (или повторно включил автозапуск вопреки выбору).
/// </summary>
public static class AutoStartSwitch
{
    public const string EnableArgument = "--installer-startup-on";
    public const string DisableArgument = "--installer-startup-off";

    public delegate bool SetHandler(bool enabled, out LocText error);

    public sealed record Outcome(int ExitCode, bool Applied, bool RolledBack, LocText Error)
    {
        public bool Ok => ExitCode == 0;
    }

    /// <summary>
    /// Включает или выключает автозапуск. setDesired записывает значение в профиль в памяти;
    /// save сохраняет профиль (возвращает true при успехе), saveError — причина отказа;
    /// log — необязательный журнал. При успехе ExitCode = 0.
    /// </summary>
    public static Outcome Apply(bool enabled, Func<bool> isEnabled, SetHandler setEnabled,
        Action<bool> setDesired, Func<bool> save, Func<string> saveError, Action<string>? log = null)
    {
        bool before = isEnabled();
        bool applied = setEnabled(enabled, out LocText error);
        if (!applied)
        {
            bool restored = Restore(before, isEnabled, setEnabled);
            setDesired(isEnabled());
            log?.Invoke($"autostart switch to {enabled} failed; previous={before}; restored={restored}; error={error}");
            return new Outcome(1, false, restored, error);
        }
        setDesired(enabled);
        if (!save())
        {
            string reason = saveError();
            bool restored = Restore(before, isEnabled, setEnabled);
            setDesired(isEnabled());
            log?.Invoke($"autostart switch to {enabled} applied, but profile save failed; previous={before}; restored={restored}; reason={reason}");
            return new Outcome(1, true, restored, new LocText("Не удалось сохранить настройки: {0}", reason));
        }
        log?.Invoke($"autostart switched to {enabled}; previous={before}");
        return new Outcome(0, true, true, LocText.Empty);
    }

    /// <summary>Возвращает запись Windows к прежнему состоянию; true — состояние совпало с прежним.</summary>
    private static bool Restore(bool before, Func<bool> isEnabled, SetHandler setEnabled)
    {
        try
        {
            if (isEnabled() == before) return true;
            setEnabled(before, out _);
            return isEnabled() == before;
        }
        catch
        {
            return false;
        }
    }
}
