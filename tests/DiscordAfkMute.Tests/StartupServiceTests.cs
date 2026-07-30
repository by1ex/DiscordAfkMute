namespace DiscordAfkMute.Tests;

/// <summary>
/// Тесты класса <see cref="StartupService"/>: настройка автозапуска и переключение режимов.
/// </summary>
public sealed class StartupServiceTests
{
    private const string FakeExePath = @"C:\App\DiscordAfkMute.exe";

    private static (StartupService service,
                    Mock<IRegistryService> registry,
                    Mock<ITaskSchedulerService> scheduler,
                    Mock<IElevationService> elevation)
        Build(bool isAdmin = false)
    {
        var registry = new Mock<IRegistryService>();
        var scheduler = new Mock<ITaskSchedulerService>();
        var elevation = new Mock<IElevationService>();
        elevation.Setup(e => e.IsRunningAsAdministrator()).Returns(isAdmin);

        var svc = new StartupService(registry.Object, scheduler.Object, elevation.Object);
        return (svc, registry, scheduler, elevation);
    }

    // ── Тест 5: обычный автозапуск создаёт только запись Run ─────────────────

    [Fact]
    public void Configure_NormalStartup_CreatesOnlyRunRegistryEntry()
    {
        var (svc, registry, scheduler, _) = Build(isAdmin: false);

        var result = svc.Configure(
            startWithWindows: true,
            runAsAdministrator: false,
            exePath: FakeExePath);

        Assert.Equal(StartupConfigResult.Success, result);
        registry.Verify(r => r.SetRunValue(
            It.IsAny<string>(),
            It.Is<string>(v => v.Contains(FakeExePath) && v.Contains("--minimized"))),
            Times.Once);
        scheduler.Verify(s => s.CreateLogonTask(
            It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    // ── Тест 6: автозапуск с правами администратора создаёт только задачу ────

    [Fact]
    public void Configure_ElevatedStartupAsAdmin_CreatesOnlyScheduledTask()
    {
        var (svc, registry, scheduler, _) = Build(isAdmin: true);

        var result = svc.Configure(
            startWithWindows: true,
            runAsAdministrator: true,
            exePath: FakeExePath);

        Assert.Equal(StartupConfigResult.Success, result);
        scheduler.Verify(s => s.CreateLogonTask(
            It.IsAny<string>(),
            It.Is<string>(p => p == FakeExePath),
            It.Is<string>(a => a.Contains("--minimized")),
            It.IsAny<string>()),
            Times.Once);
        registry.Verify(r => r.SetRunValue(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    // ── Тест 7: переключение режима удаляет предыдущий механизм ──────────────

    [Fact]
    public void Configure_SwitchFromNormalToElevated_RemovesRunEntryAndCreatesTask()
    {
        var (svc, registry, scheduler, _) = Build(isAdmin: true);

        // Шаг 1 — обычный автозапуск (запись в Run).
        svc.Configure(startWithWindows: true, runAsAdministrator: false, FakeExePath);

        // Шаг 2 — переключение на повышенный (должен удалить Run и создать задачу).
        var result = svc.Configure(startWithWindows: true, runAsAdministrator: true, FakeExePath);

        Assert.Equal(StartupConfigResult.Success, result);

        // DeleteRunValue должен вызываться при RemoveAll во втором Configure.
        registry.Verify(r => r.DeleteRunValue(It.IsAny<string>()), Times.AtLeast(2));
        // Задача создаётся ровно один раз (только на шаге 2).
        scheduler.Verify(s => s.CreateLogonTask(
            It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string>()),
            Times.Once);
    }

    [Fact]
    public void Configure_SwitchFromElevatedToNormal_RemovesTaskAndCreatesRunEntry()
    {
        var (svc, registry, scheduler, _) = Build(isAdmin: true);

        // Шаг 1 — повышенный автозапуск.
        svc.Configure(startWithWindows: true, runAsAdministrator: true, FakeExePath);

        // Шаг 2 — переключение на обычный.
        var result = svc.Configure(startWithWindows: true, runAsAdministrator: false, FakeExePath);

        Assert.Equal(StartupConfigResult.Success, result);

        // DeleteTask вызывается в RemoveAll на шаге 2.
        scheduler.Verify(s => s.DeleteTask(It.IsAny<string>()), Times.AtLeast(2));
        // Запись Run создаётся только на шаге 2.
        registry.Verify(r => r.SetRunValue(It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    // ── Автозапуск отсутствует, если StartWithWindows = false ────────────────

    [Fact]
    public void Configure_StartWithWindowsFalse_CreatesNoMechanism()
    {
        var (svc, registry, scheduler, _) = Build();

        var result = svc.Configure(
            startWithWindows: false,
            runAsAdministrator: false,
            FakeExePath);

        Assert.Equal(StartupConfigResult.Success, result);
        registry.Verify(r => r.SetRunValue(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        scheduler.Verify(s => s.CreateLogonTask(
            It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    // ── Тест 10: недостаточно прав для создания задачи планировщика ──────────

    [Fact]
    public void Configure_ElevatedStartupWithoutAdminRights_ReturnsNeedsElevation()
    {
        var (svc, registry, scheduler, _) = Build(isAdmin: false);

        var result = svc.Configure(
            startWithWindows: true,
            runAsAdministrator: true,
            FakeExePath);

        Assert.Equal(StartupConfigResult.NeedsElevation, result);
        scheduler.Verify(s => s.CreateLogonTask(
            It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public void Configure_TaskSchedulerThrowsUnauthorized_ReturnsNeedsElevation()
    {
        var (svc, registry, scheduler, _) = Build(isAdmin: true);

        scheduler.Setup(s => s.CreateLogonTask(
                It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>()))
            .Throws(new UnauthorizedAccessException("Доступ запрещён."));

        var result = svc.Configure(
            startWithWindows: true,
            runAsAdministrator: true,
            FakeExePath);

        Assert.Equal(StartupConfigResult.NeedsElevation, result);
    }

    // ── RemoveAll — идемпотентная операция ────────────────────────────────────

    [Fact]
    public void RemoveAll_NothingExists_DoesNotThrow()
    {
        var (svc, registry, scheduler, _) = Build();

        registry.Setup(r => r.DeleteRunValue(It.IsAny<string>()))
                .Throws(new InvalidOperationException("Ключ не найден."));
        scheduler.Setup(s => s.DeleteTask(It.IsAny<string>()))
                 .Throws(new Exception("Задача не найдена."));

        // Исключения не должны пробрасываться.
        var ex = Record.Exception(svc.RemoveAll);
        Assert.Null(ex);
    }
}
