namespace DiscordAfkMute.Tests;

/// <summary>Тесты метода <see cref="AppSettings.Normalize"/>.</summary>
public sealed class AppSettingsTests
{
    // ── AfkPollingIntervalSeconds ─────────────────────────────────────────────

    [Fact]
    public void Normalize_PollingIntervalBelowMinimum_ClampsToOne()
    {
        var s = new AppSettings { AfkPollingIntervalSeconds = 0 };
        AppSettings.Normalize(s);
        Assert.Equal(1, s.AfkPollingIntervalSeconds);
    }

    [Theory]
    [InlineData(-100)]
    [InlineData(-1)]
    [InlineData(0)]
    public void Normalize_PollingIntervalNegativeOrZero_ClampsToOne(int value)
    {
        var s = new AppSettings { AfkPollingIntervalSeconds = value };
        AppSettings.Normalize(s);
        Assert.Equal(1, s.AfkPollingIntervalSeconds);
    }

    [Fact]
    public void Normalize_PollingIntervalAboveMaximum_ClampsToThirty()
    {
        var s = new AppSettings { AfkPollingIntervalSeconds = 31 };
        AppSettings.Normalize(s);
        Assert.Equal(30, s.AfkPollingIntervalSeconds);
    }

    [Theory]
    [InlineData(31)]
    [InlineData(100)]
    [InlineData(int.MaxValue)]
    public void Normalize_PollingIntervalExceedsMax_ClampsToThirty(int value)
    {
        var s = new AppSettings { AfkPollingIntervalSeconds = value };
        AppSettings.Normalize(s);
        Assert.Equal(30, s.AfkPollingIntervalSeconds);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(30)]
    public void Normalize_PollingIntervalInRange_Unchanged(int value)
    {
        var s = new AppSettings { AfkPollingIntervalSeconds = value };
        AppSettings.Normalize(s);
        Assert.Equal(value, s.AfkPollingIntervalSeconds);
    }

    // ── AfkTimeoutMinutes ─────────────────────────────────────────────────────

    [Fact]
    public void Normalize_AfkTimeoutBelowMinimum_ClampsToOne()
    {
        var s = new AppSettings { AfkTimeoutMinutes = 0 };
        AppSettings.Normalize(s);
        Assert.Equal(1, s.AfkTimeoutMinutes);
    }

    [Fact]
    public void Normalize_AfkTimeoutAboveMaximum_ClampsTo120()
    {
        var s = new AppSettings { AfkTimeoutMinutes = 200 };
        AppSettings.Normalize(s);
        Assert.Equal(120, s.AfkTimeoutMinutes);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(60)]
    [InlineData(120)]
    public void Normalize_AfkTimeoutInRange_Unchanged(int value)
    {
        var s = new AppSettings { AfkTimeoutMinutes = value };
        AppSettings.Normalize(s);
        Assert.Equal(value, s.AfkTimeoutMinutes);
    }

    // ── MuteHotkey ────────────────────────────────────────────────────────────

    [Fact]
    public void DefaultHotkey_IsCtrlShiftM()
    {
        var s = new AppSettings();
        Assert.Equal(0x4D, s.MuteHotkey.VirtualKey); // «M»
        Assert.True(s.MuteHotkey.Ctrl);
        Assert.True(s.MuteHotkey.Shift);
        Assert.False(s.MuteHotkey.Alt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(0xFF)]
    public void Normalize_InvalidVirtualKey_FallsBackToDefault(int virtualKey)
    {
        var s = new AppSettings { MuteHotkey = new MuteHotkey { VirtualKey = virtualKey } };
        AppSettings.Normalize(s);
        Assert.Equal(MuteHotkey.DefaultVirtualKey, s.MuteHotkey.VirtualKey);
    }

    [Fact]
    public void Normalize_HotkeyWithoutModifiers_AddsCtrlShift()
    {
        var s = new AppSettings
        {
            MuteHotkey = new MuteHotkey { VirtualKey = 0x4B, Ctrl = false, Shift = false, Alt = false },
        };

        AppSettings.Normalize(s);

        // Одиночная клавиша попадала бы в активное окно, поэтому модификаторы обязательны.
        Assert.True(s.MuteHotkey.Ctrl);
        Assert.True(s.MuteHotkey.Shift);
        Assert.Equal(0x4B, s.MuteHotkey.VirtualKey);
    }

    [Fact]
    public void Normalize_ValidHotkey_Unchanged()
    {
        var s = new AppSettings
        {
            MuteHotkey = new MuteHotkey { VirtualKey = 0x7B, Ctrl = false, Shift = false, Alt = true },
        };

        AppSettings.Normalize(s);

        Assert.Equal(0x7B, s.MuteHotkey.VirtualKey);
        Assert.True(s.MuteHotkey.Alt);
        Assert.False(s.MuteHotkey.Ctrl);
        Assert.False(s.MuteHotkey.Shift);
    }

    [Fact]
    public void Clone_ReturnsIndependentCopy()
    {
        var original = new MuteHotkey { VirtualKey = 0x4D, Ctrl = true, Shift = true };
        var copy = original.Clone();

        copy.VirtualKey = 0x4B;
        copy.Shift = false;

        Assert.Equal(0x4D, original.VirtualKey);
        Assert.True(original.Shift);
    }

    // ── Значения по умолчанию ─────────────────────────────────────────────────

    [Fact]
    public void DefaultSettings_HaveCorrectValues()
    {
        var s = new AppSettings();
        Assert.Equal(3, s.AfkTimeoutMinutes);
        Assert.Equal(1, s.AfkPollingIntervalSeconds);
        Assert.True(s.AutoUnmuteOnReturn);
        Assert.True(s.MonitoringEnabled);
        Assert.False(s.StartWithWindows);
        Assert.False(s.StartMinimized);
        Assert.False(s.RunAsAdministrator);
    }
}
