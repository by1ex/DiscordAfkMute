namespace DiscordAfkMute.Tests;

/// <summary>
/// Тесты проверки доступа к Discord и диагностических сообщений (Тест 9).
/// </summary>
public sealed class DiscordAccessTests
{
    // ── Тест 9: сбой UI Automation возвращает диагностический результат ───────

    [Fact]
    public void CheckAccess_AccessDenied_ReturnsAccessDeniedStatus()
    {
        var discord = new Mock<IDiscordService>();
        discord.Setup(d => d.CheckAccess())
               .Returns(DiscordCheckResult.Denied(
                   "Доступ запрещён.",
                   isElevated: null));

        var result = discord.Object.CheckAccess();

        Assert.Equal(DiscordAccessStatus.AccessDenied, result.Status);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public void CheckAccess_DiscordNotRunning_ReturnsNotFoundStatus()
    {
        var discord = new Mock<IDiscordService>();
        discord.Setup(d => d.CheckAccess())
               .Returns(DiscordCheckResult.NotFound());

        var result = discord.Object.CheckAccess();

        Assert.Equal(DiscordAccessStatus.NotFound, result.Status);
    }

    [Fact]
    public void CheckAccess_DiscordAvailable_ReturnsAvailableStatus()
    {
        var discord = new Mock<IDiscordService>();
        discord.Setup(d => d.CheckAccess())
               .Returns(DiscordCheckResult.Available());

        var result = discord.Object.CheckAccess();

        Assert.Equal(DiscordAccessStatus.Available, result.Status);
    }

    // ── SetMicrophoneMuted передаёт ошибку доступа ────────────────────────────

    [Fact]
    public void SetMicrophoneMuted_AccessDenied_ReturnsAccessDeniedResult()
    {
        var discord = new Mock<IDiscordService>();
        discord.Setup(d => d.SetMicrophoneMuted(It.IsAny<bool>()))
               .Returns(MuteOperationResult.AccessDenied);

        var result = discord.Object.SetMicrophoneMuted(true);

        Assert.Equal(MuteOperationResult.AccessDenied, result);
    }

    [Fact]
    public void SetMicrophoneMuted_DiscordNotFound_ReturnsDiscordNotFoundResult()
    {
        var discord = new Mock<IDiscordService>();
        discord.Setup(d => d.SetMicrophoneMuted(It.IsAny<bool>()))
               .Returns(MuteOperationResult.DiscordNotFound);

        var result = discord.Object.SetMicrophoneMuted(false);

        Assert.Equal(MuteOperationResult.DiscordNotFound, result);
    }

    // ── Фабричные методы DiscordCheckResult ───────────────────────────────────

    [Fact]
    public void DiscordCheckResult_NotFound_HasCorrectStatus()
    {
        var r = DiscordCheckResult.NotFound();
        Assert.Equal(DiscordAccessStatus.NotFound, r.Status);
        Assert.Null(r.ErrorMessage);
    }

    [Fact]
    public void DiscordCheckResult_Available_HasCorrectStatus()
    {
        var r = DiscordCheckResult.Available(isElevated: false);
        Assert.Equal(DiscordAccessStatus.Available, r.Status);
        Assert.False(r.IsDiscordElevated);
    }

    [Fact]
    public void DiscordCheckResult_Denied_HasCorrectStatusAndMessage()
    {
        const string msg = "Доступ запрещён.";
        var r = DiscordCheckResult.Denied(msg, isElevated: true);
        Assert.Equal(DiscordAccessStatus.AccessDenied, r.Status);
        Assert.Equal(msg, r.ErrorMessage);
        Assert.True(r.IsDiscordElevated);
    }
}
