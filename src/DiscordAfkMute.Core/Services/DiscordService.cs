using DiscordAfkMute.Core.Models;

namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Переключает микрофон Discord отправкой глобального сочетания клавиш.
///
/// Такой способ, в отличие от UI Automation, не требует ни видимого окна Discord,
/// ни перемещения курсора мыши, поэтому работает и когда Discord свёрнут в трей,
/// и когда само приложение свёрнуто.
///
/// Отправка нажатия оборачивается в <see cref="IInjectedInputGuard"/>, чтобы собственный
/// ввод приложения не сбрасывал счётчик времени бездействия.
/// </summary>
public sealed class DiscordService : IDiscordService
{
    private readonly IDiscordProcessLocator _processLocator;
    private readonly IHotkeySender _hotkeySender;
    private readonly IInjectedInputGuard _inputGuard;
    private readonly IElevationService _elevationService;
    private readonly ISettingsProvider _settingsProvider;
    private readonly ILogService _logService;

    private readonly object _sync = new();
    private bool _assumedMuted;

    public bool AssumedMicrophoneMuted
    {
        get { lock (_sync) return _assumedMuted; }
    }

    public DiscordService(
        IDiscordProcessLocator processLocator,
        IHotkeySender hotkeySender,
        IInjectedInputGuard inputGuard,
        IElevationService elevationService,
        ISettingsProvider settingsProvider,
        ILogService logService)
    {
        _processLocator = processLocator ?? throw new ArgumentNullException(nameof(processLocator));
        _hotkeySender = hotkeySender ?? throw new ArgumentNullException(nameof(hotkeySender));
        _inputGuard = inputGuard ?? throw new ArgumentNullException(nameof(inputGuard));
        _elevationService = elevationService ?? throw new ArgumentNullException(nameof(elevationService));
        _settingsProvider = settingsProvider ?? throw new ArgumentNullException(nameof(settingsProvider));
        _logService = logService ?? throw new ArgumentNullException(nameof(logService));
    }

    public DiscordCheckResult CheckAccess()
    {
        DiscordProcessInfo? discord = _processLocator.Find();
        if (discord is null)
            return DiscordCheckResult.NotFound();

        if (IsBlockedByElevation(discord))
        {
            return DiscordCheckResult.Denied(
                "Discord запущен с правами администратора, а Discord AFK Mute — без них. "
                + "Windows не передаёт нажатия клавиш процессам с более высокими правами.",
                discord.IsElevated);
        }

        return DiscordCheckResult.Available(discord.IsElevated);
    }

    public MuteOperationResult SetMicrophoneMuted(bool muted) =>
        Apply(muted, alwaysSend: false);

    public MuteOperationResult ForceSetMicrophoneMuted(bool muted) =>
        Apply(muted, alwaysSend: true);

    // ── вспомогательные методы ────────────────────────────────────────────────

    private MuteOperationResult Apply(bool muted, bool alwaysSend)
    {
        DiscordProcessInfo? discord = _processLocator.Find();
        if (discord is null)
            return MuteOperationResult.DiscordNotFound;

        if (IsBlockedByElevation(discord))
            return MuteOperationResult.AccessDenied;

        lock (_sync)
        {
            if (!alwaysSend && _assumedMuted == muted)
                return MuteOperationResult.Success;

            MuteHotkey hotkey = _settingsProvider.Current.MuteHotkey;

            try
            {
                using (_inputGuard.SuppressInjectedInput())
                {
                    _hotkeySender.Send(hotkey);
                }
            }
            catch (Exception ex)
            {
                _logService.LogError("Не удалось отправить сочетание клавиш переключения микрофона", ex);
                return MuteOperationResult.Error;
            }

            _assumedMuted = muted;
            return MuteOperationResult.Success;
        }
    }

    /// <summary>
    /// Более высокие права Discord означают, что ввод до него не дойдёт:
    /// Windows запрещает передачу синтетического ввода «снизу вверх».
    /// </summary>
    private bool IsBlockedByElevation(DiscordProcessInfo discord) =>
        discord.IsElevated == true && !_elevationService.IsRunningAsAdministrator();
}
