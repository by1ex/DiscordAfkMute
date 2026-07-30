namespace DiscordAfkMute.Core.Services;

public sealed class AfkStateChangedEventArgs : EventArgs
{
    public bool IsAfk { get; init; }
    public TimeSpan IdleTime { get; init; }
}

/// <summary>
/// Отслеживает время бездействия пользователя и управляет состоянием микрофона в Discord.
/// </summary>
public interface IAfkMonitorService
{
    /// <summary>Вызывается при изменении состояния AFK (активный → AFK или AFK → активный).</summary>
    event EventHandler<AfkStateChangedEventArgs>? AfkStateChanged;

    bool IsRunning { get; }
    bool IsAfk { get; }

    /// <summary>
    /// Запускает цикл опроса. Завершается при отмене <paramref name="cancellationToken"/>.
    /// Интервал опроса считывается из настроек перед каждой задержкой, поэтому изменения
    /// вступают в силу без перезапуска сервиса.
    /// </summary>
    Task StartAsync(CancellationToken cancellationToken);
}
