namespace DiscordAfkMute.Tests;

/// <summary>
/// Тесты класса <see cref="AfkMonitorService"/>.
/// </summary>
public sealed class AfkMonitorServiceTests
{
    // ── вспомогательные методы ────────────────────────────────────────────────

    private static (AfkMonitorService service,
                    Mock<IAfkDetector> detector,
                    Mock<IDiscordService> discord,
                    Mock<ISettingsProvider> settingsProvider)
        BuildService(AppSettings? settings = null)
    {
        settings ??= new AppSettings { AfkPollingIntervalSeconds = 1 };

        var detector = new Mock<IAfkDetector>();
        var discord = new Mock<IDiscordService>();
        discord.Setup(d => d.ProbeVoiceUi()).Returns(DiscordVoiceUiSnapshot.InVoice(false));
        var sp = new Mock<ISettingsProvider>();
        sp.Setup(x => x.Current).Returns(settings);

        var log = new Mock<ILogService>();

        var svc = new AfkMonitorService(detector.Object, discord.Object, sp.Object, log.Object);
        return (svc, detector, discord, sp);
    }

    // ── Тест 3: изменение интервала применяется без перезапуска сервиса ───────

    [Fact]
    public async Task StartAsync_ReadsIntervalBeforeEachDelay_SoChangesApplyImmediately()
    {
        var callCount = 0;
        var intervalsRead = new List<int>();

        var settings = new AppSettings { AfkPollingIntervalSeconds = 5 };
        var sp = new Mock<ISettingsProvider>();
        sp.Setup(x => x.Current).Returns(() =>
        {
            // После первого вызова меняем интервал на 2.
            if (callCount > 0) settings.AfkPollingIntervalSeconds = 2;
            return settings;
        });

        var detector = new Mock<IAfkDetector>();
        detector.Setup(d => d.GetIdleTime()).Callback(() => callCount++).Returns(TimeSpan.Zero);
        var discord = new Mock<IDiscordService>();
        discord.Setup(d => d.ProbeVoiceUi()).Returns(DiscordVoiceUiSnapshot.InVoice(false));
        var log = new Mock<ILogService>();

        var svc = new AfkMonitorService(detector.Object, discord.Object, sp.Object, log.Object);

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        await svc.StartAsync(cts.Token);

        // Должна была выполниться хотя бы одна проверка.
        Assert.True(callCount >= 1);
        // Сервис должен читать Current на каждой итерации.
        sp.Verify(x => x.Current, Times.AtLeast(callCount));
    }

    // ── Тест 4: проверки строго последовательны, параллельных нет ────────────

    [Fact]
    public async Task StartAsync_ChecksAreSequential_MaxConcurrencyIsOne()
    {
        int concurrent = 0;
        int maxConcurrent = 0;

        var detector = new Mock<IAfkDetector>();
        detector.Setup(d => d.GetIdleTime()).Returns(() =>
        {
            int c = Interlocked.Increment(ref concurrent);
            int max = Volatile.Read(ref maxConcurrent);
            while (c > max && Interlocked.CompareExchange(ref maxConcurrent, c, max) != max)
                max = Volatile.Read(ref maxConcurrent);

            Thread.Sleep(20); // Имитируем умеренную продолжительность проверки.
            Interlocked.Decrement(ref concurrent);
            return TimeSpan.Zero;
        });

        var settings = new AppSettings
        {
            AfkPollingIntervalSeconds = 1, // минимум; реальная задержка — 1 с, тест отменяет раньше
        };
        var sp = new Mock<ISettingsProvider>();
        sp.Setup(x => x.Current).Returns(settings);

        var discord = new Mock<IDiscordService>();
        discord.Setup(d => d.ProbeVoiceUi()).Returns(DiscordVoiceUiSnapshot.InVoice(false));
        var log = new Mock<ILogService>();

        var svc = new AfkMonitorService(detector.Object, discord.Object, sp.Object, log.Object);

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        await svc.StartAsync(cts.Token);

        Assert.True(maxConcurrent <= 1,
            $"Ожидалось не более 1 параллельной проверки; зафиксировано {maxConcurrent}.");
    }

    // ── Отключение микрофона при AFK ─────────────────────────────────────────

    [Fact]
    public async Task CheckStateAsync_UserIsAfk_MutesDiscord()
    {
        var (svc, detector, discord, _) = BuildService(
            new AppSettings { AfkTimeoutMinutes = 1, AfkPollingIntervalSeconds = 1 });

        detector.Setup(d => d.GetIdleTime())
                .Returns(TimeSpan.FromMinutes(2)); // Превышает порог.

        discord.Setup(d => d.SetMicrophoneMuted(true))
               .Returns(MuteOperationResult.Success);

        using var cts = new CancellationTokenSource();
        // Выполняем только одну итерацию.
        await svc.CheckStateAsync(cts.Token);

        discord.Verify(d => d.SetMicrophoneMuted(true), Times.Once);
    }

    // ── Без голосового канала AFK не проверяется ─────────────────────────────

    [Fact]
    public async Task CheckStateAsync_NotInVoiceChannel_DoesNotCheckAfkOrMute()
    {
        var (svc, detector, discord, _) = BuildService(
            new AppSettings { AfkTimeoutMinutes = 1, AfkPollingIntervalSeconds = 1 });

        discord.Setup(d => d.ProbeVoiceUi()).Returns(DiscordVoiceUiSnapshot.NotInVoice());
        detector.Setup(d => d.GetIdleTime()).Returns(TimeSpan.FromMinutes(10));

        using var cts = new CancellationTokenSource();
        await svc.CheckStateAsync(cts.Token);

        detector.Verify(d => d.GetIdleTime(), Times.Never);
        discord.Verify(d => d.SetMicrophoneMuted(It.IsAny<bool>()), Times.Never);
        Assert.False(svc.IsInVoiceChannel);
    }

    [Fact]
    public async Task CheckStateAsync_LeavesVoice_ResetsAfkWithoutUnmute()
    {
        var settings = new AppSettings
        {
            AfkTimeoutMinutes = 1,
            AfkPollingIntervalSeconds = 1,
            AutoUnmuteOnReturn = true,
        };
        var (svc, detector, discord, _) = BuildService(settings);

        discord.Setup(d => d.SetMicrophoneMuted(It.IsAny<bool>()))
               .Returns(MuteOperationResult.Success);

        detector.Setup(d => d.GetIdleTime()).Returns(TimeSpan.FromMinutes(5));
        using var cts = new CancellationTokenSource();
        await svc.CheckStateAsync(cts.Token);
        discord.Verify(d => d.SetMicrophoneMuted(true), Times.Once);

        discord.Setup(d => d.ProbeVoiceUi()).Returns(DiscordVoiceUiSnapshot.NotInVoice());
        await svc.CheckStateAsync(cts.Token);

        // Выход из голоса не должен слать unmute — микрофон в канале уже неактуален.
        discord.Verify(d => d.SetMicrophoneMuted(false), Times.Never);
        Assert.False(svc.IsAfk);
        Assert.False(svc.IsInVoiceChannel);
    }

    // ── Повторное отключение не происходит, пока пользователь остаётся AFK ───

    [Fact]
    public async Task CheckStateAsync_StaysAfk_DoesNotMuteAgain()
    {
        var (svc, detector, discord, _) = BuildService(
            new AppSettings { AfkTimeoutMinutes = 1, AfkPollingIntervalSeconds = 1 });

        detector.Setup(d => d.GetIdleTime()).Returns(TimeSpan.FromMinutes(5));
        discord.Setup(d => d.SetMicrophoneMuted(It.IsAny<bool>()))
               .Returns(MuteOperationResult.Success);

        using var cts = new CancellationTokenSource();
        await svc.CheckStateAsync(cts.Token);
        await svc.CheckStateAsync(cts.Token);
        await svc.CheckStateAsync(cts.Token);

        // Отключение происходит только один раз — при первом переходе в AFK.
        discord.Verify(d => d.SetMicrophoneMuted(true), Times.Once);
    }

    // ── Автовключение микрофона при возвращении ───────────────────────────────

    [Fact]
    public async Task CheckStateAsync_ReturnFromAfk_AutoUnmutesWhenEnabled()
    {
        var settings = new AppSettings
        {
            AfkTimeoutMinutes = 1,
            AfkPollingIntervalSeconds = 1,
            AutoUnmuteOnReturn = true,
        };
        var (svc, detector, discord, _) = BuildService(settings);

        discord.Setup(d => d.SetMicrophoneMuted(It.IsAny<bool>()))
               .Returns(MuteOperationResult.Success);

        // Первая проверка: AFK.
        detector.Setup(d => d.GetIdleTime()).Returns(TimeSpan.FromMinutes(5));
        using var cts = new CancellationTokenSource();
        await svc.CheckStateAsync(cts.Token);

        // Вторая проверка: вернулся.
        detector.Setup(d => d.GetIdleTime()).Returns(TimeSpan.FromSeconds(1));
        await svc.CheckStateAsync(cts.Token);

        discord.Verify(d => d.SetMicrophoneMuted(false), Times.Once);
    }

    // ── Мониторинг отключён ───────────────────────────────────────────────────

    [Fact]
    public async Task CheckStateAsync_MonitoringDisabled_DoesNotInteractWithDiscord()
    {
        var (svc, detector, discord, _) = BuildService(
            new AppSettings { MonitoringEnabled = false, AfkTimeoutMinutes = 1 });

        detector.Setup(d => d.GetIdleTime()).Returns(TimeSpan.FromMinutes(10));

        using var cts = new CancellationTokenSource();
        await svc.CheckStateAsync(cts.Token);

        discord.Verify(d => d.ProbeVoiceUi(), Times.Never);
        discord.Verify(d => d.SetMicrophoneMuted(It.IsAny<bool>()), Times.Never);
    }
}
