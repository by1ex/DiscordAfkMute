using DiscordAfkMute.Core.Models;

namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Переключает микрофон Discord отправкой глобального сочетания клавиш.
/// Перед отправкой пытается прочитать реальное состояние кнопки из UI Discord,
/// чтобы не переключать микрофон «вслепую» и не путать «Заглушить» с «Включить».
/// </summary>
public sealed class DiscordService : IDiscordService
{
    private readonly IDiscordProcessLocator _processLocator;
    private readonly IHotkeySender _hotkeySender;
    private readonly IInjectedInputGuard _inputGuard;
    private readonly IDiscordMuteStateReader _muteStateReader;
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
        IDiscordMuteStateReader muteStateReader,
        IElevationService elevationService,
        ISettingsProvider settingsProvider,
        ILogService logService)
    {
        _processLocator = processLocator ?? throw new ArgumentNullException(nameof(processLocator));
        _hotkeySender = hotkeySender ?? throw new ArgumentNullException(nameof(hotkeySender));
        _inputGuard = inputGuard ?? throw new ArgumentNullException(nameof(inputGuard));
        _muteStateReader = muteStateReader ?? throw new ArgumentNullException(nameof(muteStateReader));
        _elevationService = elevationService ?? throw new ArgumentNullException(nameof(elevationService));
        _settingsProvider = settingsProvider ?? throw new ArgumentNullException(nameof(settingsProvider));
        _logService = logService ?? throw new ArgumentNullException(nameof(logService));
    }

    public bool? TryGetActualMicrophoneMuted()
    {
        bool? actual = _muteStateReader.TryReadMuted();
        if (actual.HasValue)
        {
            lock (_sync)
                _assumedMuted = actual.Value;
        }

        return actual;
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

    public MuteOperationResult SetMicrophoneMuted(bool muted) => Apply(muted);

    public MuteOperationResult ForceSetMicrophoneMuted(bool muted) => Apply(muted);

    // ── вспомогательные методы ────────────────────────────────────────────────

    private MuteOperationResult Apply(bool muted)
    {
        DiscordProcessInfo? discord = _processLocator.Find();
        if (discord is null)
            return MuteOperationResult.DiscordNotFound;

        if (IsBlockedByElevation(discord))
            return MuteOperationResult.AccessDenied;

        // UI Automation может быть медленной — не держим lock на время чтения.
        bool? actual = _muteStateReader.TryReadMuted();

        lock (_sync)
        {
            if (actual.HasValue)
                _assumedMuted = actual.Value;

            bool current = actual ?? _assumedMuted;
            if (current == muted)
                return MuteOperationResult.Success;
        }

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

        lock (_sync)
            _assumedMuted = muted;

        return MuteOperationResult.Success;
    }

    /// <summary>
    /// Более высокие права Discord означают, что ввод до него не дойдёт:
    /// Windows запрещает передачу синтетического ввода «снизу вверх».
    /// </summary>
    private bool IsBlockedByElevation(DiscordProcessInfo discord) =>
        discord.IsElevated == true && !_elevationService.IsRunningAsAdministrator();
}
