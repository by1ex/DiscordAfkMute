using DiscordAfkMute.Core.Models;

namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Опрашивает <see cref="IAfkDetector"/> с настраиваемым интервалом и управляет
/// состоянием микрофона Discord через <see cref="IDiscordService"/>.
///
/// Интервал опроса перечитывается из <see cref="ISettingsProvider.Current"/>
/// перед каждым вызовом <c>Task.Delay</c>, поэтому изменения настроек
/// применяются без перезапуска сервиса.
///
/// Проверки строго последовательны: следующая проверка не начинается до завершения предыдущей
/// (цикл ожидает завершения <see cref="CheckStateAsync"/> перед вызовом задержки).
/// </summary>
public sealed class AfkMonitorService : IAfkMonitorService
{
    private readonly IAfkDetector _afkDetector;
    private readonly IDiscordService _discordService;
    private readonly ISettingsProvider _settingsProvider;
    private readonly ILogService _logService;

    private bool _wasAfk;

    public event EventHandler<AfkStateChangedEventArgs>? AfkStateChanged;

    public bool IsRunning { get; private set; }
    public bool IsAfk { get; private set; }

    public AfkMonitorService(
        IAfkDetector afkDetector,
        IDiscordService discordService,
        ISettingsProvider settingsProvider,
        ILogService logService)
    {
        _afkDetector = afkDetector ?? throw new ArgumentNullException(nameof(afkDetector));
        _discordService = discordService ?? throw new ArgumentNullException(nameof(discordService));
        _settingsProvider = settingsProvider ?? throw new ArgumentNullException(nameof(settingsProvider));
        _logService = logService ?? throw new ArgumentNullException(nameof(logService));
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        IsRunning = true;
        _wasAfk = false;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                // Строго последовательно: сначала ждём завершения проверки, затем делаем паузу.
                await CheckStateAsync(cancellationToken).ConfigureAwait(false);

                // Перечитываем интервал, чтобы изменения настроек вступали в силу немедленно.
                var interval = TimeSpan.FromSeconds(
                    _settingsProvider.Current.AfkPollingIntervalSeconds);

                await Task.Delay(interval, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Штатное завершение — не является ошибкой.
        }
        finally
        {
            IsRunning = false;
            IsAfk = false;
        }
    }

    // Доступен из тестового проекта через InternalsVisibleTo.
    internal async Task CheckStateAsync(CancellationToken cancellationToken)
    {
        try
        {
            AppSettings settings = _settingsProvider.Current;

            if (!settings.MonitoringEnabled)
                return;

            TimeSpan idleTime = _afkDetector.GetIdleTime();
            TimeSpan threshold = TimeSpan.FromMinutes(settings.AfkTimeoutMinutes);
            bool isAfkNow = idleTime >= threshold;

            IsAfk = isAfkNow;

            if (isAfkNow && !_wasAfk)
            {
                _wasAfk = true;
                _logService.Log($"AFK обнаружен — простой {idleTime:mm\\:ss}. Отключаем микрофон.");
                AfkStateChanged?.Invoke(this, new AfkStateChangedEventArgs
                {
                    IsAfk = true,
                    IdleTime = idleTime,
                });

                await Task.Run(
                    () => _discordService.SetMicrophoneMuted(true),
                    cancellationToken).ConfigureAwait(false);
            }
            else if (!isAfkNow && _wasAfk)
            {
                _wasAfk = false;
                _logService.Log($"Возвращение из AFK — простой {idleTime:mm\\:ss}.");
                AfkStateChanged?.Invoke(this, new AfkStateChangedEventArgs
                {
                    IsAfk = false,
                    IdleTime = idleTime,
                });

                if (settings.AutoUnmuteOnReturn)
                {
                    _logService.Log("Автоматически включаем микрофон.");
                    await Task.Run(
                        () => _discordService.SetMicrophoneMuted(false),
                        cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logService.LogError("Ошибка при проверке состояния AFK", ex);
        }
    }
}
