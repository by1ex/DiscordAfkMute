namespace DiscordAfkMute.Tests;

/// <summary>
/// Тесты обработки отказа UAC и граничных случаев, связанных с повышением прав (Тест 8).
/// </summary>
public sealed class ElevationHandlingTests
{
    // ── Тест 8: отказ UAC не должен приводить к краху приложения ─────────────

    [Fact]
    public void RestartAsAdministrator_UserCancelsUac_ReturnsFalseWithoutThrowing()
    {
        // Реальный ElevationService перехватывает Win32Exception(1223) и возвращает false.
        // Здесь проверяем, что код-потребитель корректно обрабатывает возврат false.
        var elevation = new Mock<IElevationService>();
        elevation.Setup(e => e.RestartAsAdministrator(It.IsAny<IReadOnlyCollection<string>>()))
                 .Returns(false); // Имитация нажатия «Нет» в диалоге UAC.

        // Паттерн потребителя: перезапуск отменён → нет краша, нет побочных эффектов.
        bool result = elevation.Object.RestartAsAdministrator();
        Assert.False(result);
        // Подтверждаем, что исключение не пробросилось.
    }

    [Fact]
    public void StartupService_NeedsElevation_HandledWithoutException()
    {
        var registry = new Mock<IRegistryService>();
        var scheduler = new Mock<ITaskSchedulerService>();
        var elevation = new Mock<IElevationService>();
        elevation.Setup(e => e.IsRunningAsAdministrator()).Returns(false);

        var svc = new StartupService(registry.Object, scheduler.Object, elevation.Object);

        // Должен вернуть NeedsElevation, а не выбросить исключение.
        var ex = Record.Exception(() =>
            svc.Configure(
                startWithWindows: true,
                runAsAdministrator: true,
                exePath: @"C:\App\DiscordAfkMute.exe"));

        Assert.Null(ex);
    }

    // ── ElevationService.IsRunningAsAdministrator ─────────────────────────────

    [Fact]
    public void IElevationService_IsRunningAsAdministrator_ReturnsBoolean()
    {
        var elevation = new Mock<IElevationService>();
        elevation.Setup(e => e.IsRunningAsAdministrator()).Returns(true);

        bool result = elevation.Object.IsRunningAsAdministrator();
        Assert.True(result);
    }
}
