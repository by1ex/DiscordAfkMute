namespace DiscordAfkMute.Tests;

/// <summary>
/// Тесты класса <see cref="DiscordService"/>: переключение микрофона горячей клавишей
/// с учётом реального состояния из UI Discord.
/// </summary>
public sealed class DiscordServiceTests
{
    // ── вспомогательная обвязка ───────────────────────────────────────────────

    private sealed class Fixture
    {
        public Mock<IDiscordProcessLocator> Locator { get; } = new();
        public Mock<IHotkeySender> HotkeySender { get; } = new();
        public Mock<IInjectedInputGuard> InputGuard { get; } = new();
        public Mock<IDiscordMuteStateReader> MuteStateReader { get; } = new();
        public Mock<IElevationService> Elevation { get; } = new();
        public Mock<ISettingsProvider> SettingsProvider { get; } = new();
        public Mock<ILogService> Log { get; } = new();
        public AppSettings Settings { get; } = new();

        public Fixture(
            bool discordRunning = true,
            bool? discordElevated = false,
            bool appElevated = false,
            bool? actualMuted = null,
            DiscordVoicePresence? presence = null)
        {
            Locator.Setup(l => l.Find()).Returns(discordRunning
                ? new DiscordProcessInfo
                {
                    ProcessId = 1234,
                    ProcessName = "Discord",
                    IsElevated = discordElevated,
                }
                : null);

            InputGuard.Setup(g => g.SuppressInjectedInput()).Returns(() => new NoopScope());
            Elevation.Setup(e => e.IsRunningAsAdministrator()).Returns(appElevated);
            SettingsProvider.Setup(s => s.Current).Returns(Settings);

            DiscordVoiceUiSnapshot snapshot = presence switch
            {
                DiscordVoicePresence.NotInVoiceChannel => DiscordVoiceUiSnapshot.NotInVoice(),
                DiscordVoicePresence.DiscordNotFound => DiscordVoiceUiSnapshot.DiscordNotFound(),
                DiscordVoicePresence.Unknown => DiscordVoiceUiSnapshot.Unknown(),
                DiscordVoicePresence.InVoiceChannel when actualMuted.HasValue =>
                    DiscordVoiceUiSnapshot.InVoice(actualMuted.Value),
                DiscordVoicePresence.InVoiceChannel => DiscordVoiceUiSnapshot.InVoice(false),
                null when actualMuted.HasValue => DiscordVoiceUiSnapshot.InVoice(actualMuted.Value),
                // Нет реального состояния — Unknown (как Discord в трее).
                _ => DiscordVoiceUiSnapshot.Unknown(),
            };

            MuteStateReader.Setup(r => r.Probe()).Returns(snapshot);
        }

        public DiscordService Build() => new(
            Locator.Object,
            HotkeySender.Object,
            InputGuard.Object,
            MuteStateReader.Object,
            Elevation.Object,
            SettingsProvider.Object,
            Log.Object);

        public void VerifySentTimes(Times times) =>
            HotkeySender.Verify(s => s.Send(It.IsAny<MuteHotkey>()), times);
    }

    private sealed class NoopScope : IDisposable
    {
        public void Dispose() { }
    }

    // ── Discord свёрнут в трей: обнаружение не зависит от наличия окна ────────

    [Fact]
    public void CheckAccess_DiscordRunningWithoutVisibleWindow_ReturnsAvailable()
    {
        var f = new Fixture(discordRunning: true);

        var result = f.Build().CheckAccess();

        Assert.Equal(DiscordAccessStatus.Available, result.Status);
    }

    [Fact]
    public void CheckAccess_DiscordNotRunning_ReturnsNotFound()
    {
        var f = new Fixture(discordRunning: false);

        var result = f.Build().CheckAccess();

        Assert.Equal(DiscordAccessStatus.NotFound, result.Status);
    }

    [Fact]
    public void CheckAccess_DiscordElevatedAndAppNot_ReturnsAccessDeniedWithExplanation()
    {
        var f = new Fixture(discordElevated: true, appElevated: false);

        var result = f.Build().CheckAccess();

        Assert.Equal(DiscordAccessStatus.AccessDenied, result.Status);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public void CheckAccess_BothElevated_ReturnsAvailable()
    {
        var f = new Fixture(discordElevated: true, appElevated: true);

        var result = f.Build().CheckAccess();

        Assert.Equal(DiscordAccessStatus.Available, result.Status);
    }

    // ── Отправка сочетания клавиш ─────────────────────────────────────────────

    [Fact]
    public void SetMicrophoneMuted_Mute_SendsHotkeyOnce()
    {
        var f = new Fixture();
        var svc = f.Build();

        var result = svc.SetMicrophoneMuted(true);

        Assert.Equal(MuteOperationResult.Success, result);
        Assert.True(svc.AssumedMicrophoneMuted);
        f.VerifySentTimes(Times.Once());
    }

    [Fact]
    public void SetMicrophoneMuted_AlreadyInTargetState_DoesNotSendHotkey()
    {
        var f = new Fixture();
        var svc = f.Build();

        svc.SetMicrophoneMuted(true);
        svc.SetMicrophoneMuted(true);

        f.VerifySentTimes(Times.Once());
    }

    [Fact]
    public void SetMicrophoneMuted_UnmuteWhenNotMuted_DoesNotSendHotkey()
    {
        var f = new Fixture();

        var result = f.Build().SetMicrophoneMuted(false);

        Assert.Equal(MuteOperationResult.Success, result);
        f.VerifySentTimes(Times.Never());
    }

    [Fact]
    public void SetMicrophoneMuted_MuteThenUnmute_SendsHotkeyTwice()
    {
        var f = new Fixture();
        var svc = f.Build();

        svc.SetMicrophoneMuted(true);
        svc.SetMicrophoneMuted(false);

        Assert.False(svc.AssumedMicrophoneMuted);
        f.VerifySentTimes(Times.Exactly(2));
    }

    [Fact]
    public void SetMicrophoneMuted_UsesHotkeyFromSettings()
    {
        var f = new Fixture();
        f.Settings.MuteHotkey = new MuteHotkey
        {
            VirtualKey = 0x7C,
            Ctrl = false,
            Shift = false,
            Alt = true,
        };

        f.Build().SetMicrophoneMuted(true);

        f.HotkeySender.Verify(
            s => s.Send(It.Is<MuteHotkey>(h => h.VirtualKey == 0x7C && h.Alt && !h.Ctrl)),
            Times.Once);
    }

    [Fact]
    public void SetMicrophoneMuted_WrapsHotkeyIntoInjectedInputGuard()
    {
        var f = new Fixture();

        f.Build().SetMicrophoneMuted(true);

        f.InputGuard.Verify(g => g.SuppressInjectedInput(), Times.Once);
    }

    [Fact]
    public void SetMicrophoneMuted_DiscordNotRunning_ReturnsDiscordNotFoundAndSendsNothing()
    {
        var f = new Fixture(discordRunning: false);

        var result = f.Build().SetMicrophoneMuted(true);

        Assert.Equal(MuteOperationResult.DiscordNotFound, result);
        f.VerifySentTimes(Times.Never());
    }

    [Fact]
    public void SetMicrophoneMuted_DiscordElevatedAndAppNot_ReturnsAccessDenied()
    {
        var f = new Fixture(discordElevated: true, appElevated: false);

        var result = f.Build().SetMicrophoneMuted(true);

        Assert.Equal(MuteOperationResult.AccessDenied, result);
        f.VerifySentTimes(Times.Never());
    }

    [Fact]
    public void SetMicrophoneMuted_SenderThrows_ReturnsErrorAndKeepsPreviousState()
    {
        var f = new Fixture();
        f.HotkeySender.Setup(s => s.Send(It.IsAny<MuteHotkey>()))
                      .Throws(new InvalidOperationException("SendInput failed."));

        var svc = f.Build();
        var result = svc.SetMicrophoneMuted(true);

        Assert.Equal(MuteOperationResult.Error, result);
        Assert.False(svc.AssumedMicrophoneMuted);
    }

    [Fact]
    public void SetMicrophoneMuted_NotInVoiceChannel_DoesNotSendHotkey()
    {
        var f = new Fixture(presence: DiscordVoicePresence.NotInVoiceChannel);

        var result = f.Build().SetMicrophoneMuted(true);

        Assert.Equal(MuteOperationResult.Success, result);
        f.VerifySentTimes(Times.Never());
    }

    // ── Реальное состояние из UI ──────────────────────────────────────────────

    [Fact]
    public void TryGetActualMicrophoneMuted_UpdatesAssumedOnSameInstance()
    {
        var f = new Fixture(actualMuted: true);
        var svc = f.Build();

        Assert.True(svc.TryGetActualMicrophoneMuted());
        Assert.True(svc.AssumedMicrophoneMuted);
    }

    [Fact]
    public void ProbeVoiceUi_NotInVoice_ReportsPresence()
    {
        var f = new Fixture(presence: DiscordVoicePresence.NotInVoiceChannel);

        DiscordVoiceUiSnapshot snap = f.Build().ProbeVoiceUi();

        Assert.Equal(DiscordVoicePresence.NotInVoiceChannel, snap.Presence);
        Assert.Null(snap.MicrophoneMuted);
    }

    [Fact]
    public void SetMicrophoneMuted_ActualAlreadyMuted_DoesNotSendHotkey()
    {
        var f = new Fixture(actualMuted: true);

        var result = f.Build().SetMicrophoneMuted(true);

        Assert.Equal(MuteOperationResult.Success, result);
        f.VerifySentTimes(Times.Never());
    }

    [Fact]
    public void SetMicrophoneMuted_ActualUnmuted_MuteSendsHotkey()
    {
        var f = new Fixture(actualMuted: false);

        var result = f.Build().SetMicrophoneMuted(true);

        Assert.Equal(MuteOperationResult.Success, result);
        f.VerifySentTimes(Times.Once());
    }

    [Fact]
    public void SetMicrophoneMuted_ActualMuted_UnmuteSendsHotkey()
    {
        var f = new Fixture(actualMuted: true);

        var result = f.Build().SetMicrophoneMuted(false);

        Assert.Equal(MuteOperationResult.Success, result);
        f.VerifySentTimes(Times.Once());
    }

    // ── Ручные команды ────────────────────────────────────────────────────────

    [Fact]
    public void ForceSetMicrophoneMuted_StateAlreadyMatches_DoesNotSendHotkey()
    {
        var f = new Fixture();
        var svc = f.Build();

        svc.ForceSetMicrophoneMuted(false);
        svc.ForceSetMicrophoneMuted(false);

        f.VerifySentTimes(Times.Never());
    }

    [Fact]
    public void ForceSetMicrophoneMuted_ActualAlreadyMatches_DoesNotSendHotkey()
    {
        var f = new Fixture(actualMuted: true);

        f.Build().ForceSetMicrophoneMuted(true);

        f.VerifySentTimes(Times.Never());
    }

    [Fact]
    public void ForceSetMicrophoneMuted_DiscordNotRunning_ReturnsDiscordNotFound()
    {
        var f = new Fixture(discordRunning: false);

        var result = f.Build().ForceSetMicrophoneMuted(true);

        Assert.Equal(MuteOperationResult.DiscordNotFound, result);
    }

    // ── Цикл AFK целиком ──────────────────────────────────────────────────────

    [Fact]
    public async Task AfkCycle_LeaveAndReturn_MutesThenUnmutes()
    {
        // Unknown = Discord в трее: AFK идёт по предполагаемому состоянию без UI-кнопки.
        var f = new Fixture();
        f.Settings.AfkTimeoutMinutes = 1;
        f.Settings.AutoUnmuteOnReturn = true;
        var discord = f.Build();

        var detector = new Mock<IAfkDetector>();
        var monitor = new AfkMonitorService(
            detector.Object, discord, f.SettingsProvider.Object, f.Log.Object);

        using var cts = new CancellationTokenSource();

        detector.Setup(d => d.GetIdleTime()).Returns(TimeSpan.FromMinutes(5));
        await monitor.CheckStateAsync(cts.Token);
        Assert.True(discord.AssumedMicrophoneMuted);

        detector.Setup(d => d.GetIdleTime()).Returns(TimeSpan.FromSeconds(1));
        await monitor.CheckStateAsync(cts.Token);
        Assert.False(discord.AssumedMicrophoneMuted);

        f.VerifySentTimes(Times.Exactly(2));
    }
}
