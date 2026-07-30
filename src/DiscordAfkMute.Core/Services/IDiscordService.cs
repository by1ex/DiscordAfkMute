namespace DiscordAfkMute.Core.Services;

public enum DiscordAccessStatus
{
    /// <summary>Discord найден, приложение может отправлять ему горячие клавиши.</summary>
    Available,

    /// <summary>Запущенный процесс Discord не обнаружен.</summary>
    NotFound,

    /// <summary>
    /// Discord запущен с более высокими правами, чем приложение,
    /// поэтому Windows блокирует передачу ему нажатий клавиш.
    /// </summary>
    AccessDenied,
}

/// <summary>Результат вызова <see cref="IDiscordService.CheckAccess"/>.</summary>
public sealed class DiscordCheckResult
{
    public DiscordAccessStatus Status { get; init; }

    /// <summary>
    /// Признак того, что процесс Discord запущен с повышенными правами.
    /// <c>null</c> — определить не удалось.
    /// </summary>
    public bool? IsDiscordElevated { get; init; }

    /// <summary>Текст ошибки (присутствует, если <see cref="Status"/> не равен Available).</summary>
    public string? ErrorMessage { get; init; }

    public static DiscordCheckResult NotFound() =>
        new() { Status = DiscordAccessStatus.NotFound };

    public static DiscordCheckResult Available(bool? isElevated = null) =>
        new() { Status = DiscordAccessStatus.Available, IsDiscordElevated = isElevated };

    public static DiscordCheckResult Denied(string? message = null, bool? isElevated = null) =>
        new()
        {
            Status = DiscordAccessStatus.AccessDenied,
            ErrorMessage = message,
            IsDiscordElevated = isElevated,
        };
}

public enum MuteOperationResult
{
    Success,
    DiscordNotFound,
    AccessDenied,
    Error,
}

/// <summary>
/// Управляет микрофоном Discord: читает реальное состояние из UI (если доступно)
/// и при необходимости отправляет настроенную горячую клавишу-переключатель.
/// </summary>
public interface IDiscordService
{
    /// <summary>
    /// Состояние микрофона по данным приложения (запасной вариант,
    /// если UI Automation не смогла прочитать кнопку в Discord).
    /// </summary>
    bool AssumedMicrophoneMuted { get; }

    /// <summary>
    /// Один проход UI Automation: голосовой канал и состояние микрофона.
    /// </summary>
    DiscordVoiceUiSnapshot ProbeVoiceUi();

    /// <summary>
    /// Пытается прочитать реальное состояние микрофона из UI Discord.
    /// <c>null</c> — определить не удалось.
    /// </summary>
    bool? TryGetActualMicrophoneMuted();

    /// <summary>Проверяет, запущен ли Discord и достаточно ли прав для отправки ему нажатий клавиш.</summary>
    DiscordCheckResult CheckAccess();

    /// <summary>
    /// Приводит микрофон к состоянию <paramref name="muted"/>.
    /// Горячая клавиша отправляется только если текущее состояние (реальное или предполагаемое)
    /// отличается от требуемого.
    /// </summary>
    MuteOperationResult SetMicrophoneMuted(bool muted);

    /// <summary>
    /// Ручная команда: то же поведение, что <see cref="SetMicrophoneMuted"/> —
    /// без лишнего переключения, если микрофон уже в нужном состоянии.
    /// </summary>
    MuteOperationResult ForceSetMicrophoneMuted(bool muted);
}
