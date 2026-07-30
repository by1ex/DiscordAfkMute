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
/// Управляет микрофоном Discord, отправляя настроенное сочетание клавиш.
///
/// Discord обрабатывает горячую клавишу как <i>переключатель</i> и не сообщает наружу
/// текущее состояние микрофона, поэтому приложение хранит собственное представление
/// о нём (<see cref="AssumedMicrophoneMuted"/>) и отправляет нажатие только тогда,
/// когда нужно изменить состояние.
/// </summary>
public interface IDiscordService
{
    /// <summary>
    /// Состояние микрофона по данным приложения. Может разойтись с реальным,
    /// если пользователь переключил микрофон в Discord вручную.
    /// </summary>
    bool AssumedMicrophoneMuted { get; }

    /// <summary>Проверяет, запущен ли Discord и достаточно ли прав для отправки ему нажатий клавиш.</summary>
    DiscordCheckResult CheckAccess();

    /// <summary>
    /// Приводит микрофон к состоянию <paramref name="muted"/>.
    /// Горячая клавиша отправляется только если сохранённое состояние отличается от требуемого.
    /// Используется автоматическим отслеживанием AFK.
    /// </summary>
    MuteOperationResult SetMicrophoneMuted(bool muted);

    /// <summary>
    /// Ручная команда: отправляет горячую клавишу всегда, даже если сохранённое состояние
    /// уже совпадает с <paramref name="muted"/>, и запоминает <paramref name="muted"/> как новое состояние.
    /// Благодаря этому кнопки в интерфейсе дают видимый результат и позволяют
    /// восстановить синхронизацию, если она была потеряна.
    /// </summary>
    MuteOperationResult ForceSetMicrophoneMuted(bool muted);
}
