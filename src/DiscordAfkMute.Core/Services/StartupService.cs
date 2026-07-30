namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Управляет двумя механизмами автозапуска:
/// <list type="bullet">
///   <item>HKCU Run — обычный (без повышения прав) автозапуск.</item>
///   <item>Планировщик задач — автозапуск с повышенными правами.</item>
/// </list>
/// Единовременно активен только один механизм; при переключении второй удаляется.
/// </summary>
public sealed class StartupService : IStartupService
{
    private const string AppName = "DiscordAfkMute";
    private const string TaskName = "DiscordAfkMute";

    private readonly IRegistryService _registry;
    private readonly ITaskSchedulerService _scheduler;
    private readonly IElevationService _elevation;

    public StartupService(
        IRegistryService registry,
        ITaskSchedulerService scheduler,
        IElevationService elevation)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _elevation = elevation ?? throw new ArgumentNullException(nameof(elevation));
    }

    public StartupConfigResult Configure(
        bool startWithWindows,
        bool runAsAdministrator,
        string exePath)
    {
        // Всегда начинаем с чистого состояния, чтобы оба механизма не были активны одновременно.
        RemoveAll();

        if (!startWithWindows)
            return StartupConfigResult.Success;

        if (!runAsAdministrator)
        {
            return ConfigureRunKey(exePath);
        }

        return ConfigureScheduledTask(exePath);
    }

    public void RemoveAll()
    {
        try { _registry.DeleteRunValue(AppName); }
        catch { /* Отсутствие записи — не ошибка. */ }

        try { _scheduler.DeleteTask(TaskName); }
        catch { /* Отсутствие задачи — не ошибка. */ }
    }

    // ── вспомогательные методы ────────────────────────────────────────────────

    private StartupConfigResult ConfigureRunKey(string exePath)
    {
        try
        {
            _registry.SetRunValue(AppName, $"\"{exePath}\" --minimized");
            return StartupConfigResult.Success;
        }
        catch (Exception)
        {
            return StartupConfigResult.Error;
        }
    }

    private StartupConfigResult ConfigureScheduledTask(string exePath)
    {
        if (!_elevation.IsRunningAsAdministrator())
            return StartupConfigResult.NeedsElevation;

        try
        {
            var workDir = Path.GetDirectoryName(exePath) ?? string.Empty;
            _scheduler.CreateLogonTask(TaskName, exePath, "--minimized", workDir);
            return StartupConfigResult.Success;
        }
        catch (UnauthorizedAccessException)
        {
            return StartupConfigResult.NeedsElevation;
        }
        catch (Exception)
        {
            return StartupConfigResult.Error;
        }
    }
}
