using DiscordAfkMute.Core.Models;

namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Опрашивает <see cref="IAfkDetector"/> с настраиваемым интервалом и управляет
/// состоянием микрофона Discord через <see cref="IDiscordService"/>.
///
/// Пока пользователь не в голосовом канале, AFK и переключение микрофона не выполняются:
/// цикл только ждёт появления голосового UI.
/// </summary>
public sealed class AfkMonitorService : IAfkMonitorService
{
    /// <summary>Интервал ожидания подключения к голосовому каналу.</summary>
    private static readonly TimeSpan VoiceWaitInterval = TimeSpan.FromSeconds(5);

    private readonly IAfkDetector _afkDetector;
    private readonly IDiscordService _discordService;
    private readonly ISettingsProvider _settingsProvider;
    private readonly ILogService _logService;

    private bool _wasAfk;
    private bool _wasInVoice;
    private bool _awaitingVoice = true;

    public event EventHandler<AfkStateChangedEventArgs>? AfkStateChanged;

    public bool IsRunning { get; private set; }
    public bool IsAfk { get; private set; }

    /// <summary>Последний известный факт: пользователь в голосовом канале.</summary>
    public bool IsInVoiceChannel { get; private set; }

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
        _wasInVoice = false;
        _awaitingVoice = true;
        IsInVoiceChannel = false;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await CheckStateAsync(cancellationToken).ConfigureAwait(false);

                TimeSpan interval = _awaitingVoice
                    ? VoiceWaitInterval
                    : TimeSpan.FromSeconds(_settingsProvider.Current.AfkPollingIntervalSeconds);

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
            IsInVoiceChannel = false;
        }
    }

    // Доступен из тестового проекта через InternalsVisibleTo.
    internal async Task CheckStateAsync(CancellationToken cancellationToken)
    {
        try
        {
            AppSettings settings = _settingsProvider.Current;

            if (!settings.MonitoringEnabled)
            {
                _awaitingVoice = true;
                return;
            }

            DiscordVoiceUiSnapshot voice = await Task.Run(
                () => _discordService.ProbeVoiceUi(),
                cancellationToken).ConfigureAwait(false);

            // Явно не в голосе — только ждём подключения, без AFK.
            if (voice.Presence == DiscordVoicePresence.NotInVoiceChannel
                || voice.Presence == DiscordVoicePresence.DiscordNotFound)
            {
                ClearVoiceSession(voice.Presence);
                return;
            }

            // InVoiceChannel или Unknown (трей): мониторим AFK.
            bool inVoice = voice.IsInVoiceChannel;
            IsInVoiceChannel = inVoice;
            _awaitingVoice = false;

            if (inVoice && !_wasInVoice)
            {
                _wasInVoice = true;
                _logService.Log("Подключение к голосовому каналу обнаружено — мониторинг AFK активен.");
            }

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

    private void ClearVoiceSession(DiscordVoicePresence presence)
    {
        if (_wasInVoice || IsInVoiceChannel)
        {
            _logService.Log(presence == DiscordVoicePresence.DiscordNotFound
                ? "Discord не найден — мониторинг AFK приостановлен."
                : "Голосовой канал не активен — мониторинг AFK приостановлен, ожидание подключения.");
        }

        if (_wasAfk)
        {
            _wasAfk = false;
            IsAfk = false;
            AfkStateChanged?.Invoke(this, new AfkStateChangedEventArgs
            {
                IsAfk = false,
                IdleTime = TimeSpan.Zero,
            });
        }

        _wasInVoice = false;
        IsInVoiceChannel = false;
        _awaitingVoice = true;
        IsAfk = false;
    }
}
