namespace DiscordAfkMute.Core.Services;

public enum StartupConfigResult
{
    Success,

    /// <summary>
    /// Для создания задачи планировщика нужны права администратора,
    /// но текущий процесс не имеет повышенных привилегий.
    /// </summary>
    NeedsElevation,

    Error,
}

/// <summary>
/// Управляет автозапуском Windows через HKCU Run (обычный режим)
/// или планировщик задач (режим с повышенными правами).
/// </summary>
public interface IStartupService
{
    /// <summary>
    /// Настраивает механизм автозапуска в соответствии с переданными флагами.
    /// Всегда удаляет альтернативный механизм перед созданием нового (идемпотентная операция).
    /// </summary>
    StartupConfigResult Configure(
        bool startWithWindows,
        bool runAsAdministrator,
        string exePath);

    /// <summary>Удаляет и запись Run из реестра, и задачу планировщика.</summary>
    void RemoveAll();
}
