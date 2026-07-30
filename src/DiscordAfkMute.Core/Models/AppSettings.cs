namespace DiscordAfkMute.Core.Models;

/// <summary>
/// Настройки приложения, хранящиеся в %LOCALAPPDATA%\DiscordAfkMute\settings.json.
/// </summary>
public sealed class AppSettings
{
    /// <summary>Время бездействия в минутах до отключения микрофона. Допустимый диапазон: 1–120.</summary>
    public int AfkTimeoutMinutes { get; set; } = 3;

    /// <summary>Период опроса состояния бездействия в секундах. Допустимый диапазон: 1–30.</summary>
    public int AfkPollingIntervalSeconds { get; set; } = 1;

    /// <summary>Автоматически включать микрофон при возвращении пользователя.</summary>
    public bool AutoUnmuteOnReturn { get; set; } = true;

    /// <summary>Включено ли отслеживание AFK.</summary>
    public bool MonitoringEnabled { get; set; } = true;

    /// <summary>Регистрировать приложение в автозапуске Windows.</summary>
    public bool StartWithWindows { get; set; }

    /// <summary>Запускать приложение свёрнутым в системный трей.</summary>
    public bool StartMinimized { get; set; }

    /// <summary>Использовать повышенные права (администратора) при автозапуске через планировщик задач.</summary>
    public bool RunAsAdministrator { get; set; }

    /// <summary>
    /// Сочетание клавиш для переключения микрофона. Такое же сочетание должно быть
    /// задано в Discord как глобальная горячая клавиша.
    /// </summary>
    public MuteHotkey MuteHotkey { get; set; } = new();

    /// <summary>
    /// Ограничивает настройки допустимыми значениями.
    /// Возвращает тот же экземпляр для цепного вызова.
    /// </summary>
    public static AppSettings Normalize(AppSettings settings)
    {
        settings.AfkTimeoutMinutes =
            Math.Clamp(settings.AfkTimeoutMinutes, 1, 120);

        settings.AfkPollingIntervalSeconds =
            Math.Clamp(settings.AfkPollingIntervalSeconds, 1, 30);

        // В файле настроек значение может отсутствовать или быть null.
        settings.MuteHotkey ??= new MuteHotkey();
        MuteHotkey.Normalize(settings.MuteHotkey);

        return settings;
    }
}
