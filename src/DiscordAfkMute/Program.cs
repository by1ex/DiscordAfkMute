using DiscordAfkMute.Core.Services;
using DiscordAfkMute.Services;
using DiscordAfkMute.UI;
using CoreDiscordService = DiscordAfkMute.Core.Services.DiscordService;

namespace DiscordAfkMute;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        bool startMinimized = args.Contains("--minimized", StringComparer.OrdinalIgnoreCase);

        // Инициализация сервисов.
        ILogService logService = new LogService();
        ISettingsProvider settingsProvider = new SettingsProvider();
        settingsProvider.LoadAsync().GetAwaiter().GetResult();

        if (settingsProvider.Current.StartMinimized)
            startMinimized = true;

        IElevationService elevationService = new ElevationService();

        // Один и тот же экземпляр AfkDetector измеряет простой и помечает собственный ввод
        // приложения, поэтому отправка горячей клавиши не выглядит как активность пользователя.
        var afkDetector = new AfkDetector();

        IDiscordService discordService = new CoreDiscordService(
            new DiscordProcessLocator(),
            new HotkeySender(),
            afkDetector,
            new DiscordMuteStateReader(),
            elevationService,
            settingsProvider,
            logService);

        IAfkMonitorService monitorService = new AfkMonitorService(
            afkDetector, discordService, settingsProvider, logService);

        IRegistryService registryService = new RegistryService();
        ITaskSchedulerService taskSchedulerService = new TaskSchedulerService();
        IStartupService startupService = new StartupService(
            registryService, taskSchedulerService, elevationService);

        var form = new MainForm(
            settingsProvider,
            monitorService,
            discordService,
            startupService,
            elevationService,
            logService,
            startMinimized);

        Application.Run(form);
    }
}
