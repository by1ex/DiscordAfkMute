using DiscordAfkMute.Core.Models;

namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Переключает микрофон Discord отправкой глобального сочетания клавиш.
/// Перед отправкой пытается прочитать реальное состояние кнопки из UI Discord,
/// чтобы не переключать микрофон «вслепую» и не путать «Заглушить» с «Включить».
/// </summary>
public sealed class DiscordService : IDiscordService
{
    private static readonly TimeSpan ProbeCacheTtl = TimeSpan.FromMilliseconds(750);

    private readonly IDiscordProcessLocator _processLocator;
    private readonly IHotkeySender _hotkeySender;
    private readonly IInjectedInputGuard _inputGuard;
    private readonly IDiscordMuteStateReader _muteStateReader;
    private readonly IElevationService _elevationService;
    private readonly ISettingsProvider _settingsProvider;
    private readonly ILogService _logService;

    private readonly object _sync = new();
    private bool _assumedMuted;
    private DiscordVoiceUiSnapshot? _cachedProbe;
    private DateTime _cachedProbeAtUtc;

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

    public DiscordVoiceUiSnapshot ProbeVoiceUi()
    {
        lock (_sync)
        {
            if (_cachedProbe is not null
                && DateTime.UtcNow - _cachedProbeAtUtc < ProbeCacheTtl)
            {
                return _cachedProbe;
            }
        }

        DiscordVoiceUiSnapshot snapshot = _muteStateReader.Probe();

        lock (_sync)
        {
            _cachedProbe = snapshot;
            _cachedProbeAtUtc = DateTime.UtcNow;

            if (snapshot.MicrophoneMuted.HasValue)
                _assumedMuted = snapshot.MicrophoneMuted.Value;
        }

        return snapshot;
    }

    public bool? TryGetActualMicrophoneMuted() => ProbeVoiceUi().MicrophoneMuted;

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

        DiscordVoiceUiSnapshot snapshot = ProbeVoiceUi();

        // Вне голосового канала переключать нечего.
        if (snapshot.Presence == DiscordVoicePresence.NotInVoiceChannel)
            return MuteOperationResult.Success;

        bool? actual = snapshot.MicrophoneMuted;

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
        {
            _assumedMuted = muted;
            // Сбрасываем кэш: после hotkey состояние могло измениться.
            _cachedProbe = null;
        }

        return MuteOperationResult.Success;
    }

    private bool IsBlockedByElevation(DiscordProcessInfo discord) =>
        discord.IsElevated == true && !_elevationService.IsRunningAsAdministrator();
}
