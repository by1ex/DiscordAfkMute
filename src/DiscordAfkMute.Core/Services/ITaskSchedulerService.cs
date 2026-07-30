namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Абстракция над планировщиком задач Windows.
/// Позволяет тестировать код без обращения к реальному планировщику.
/// </summary>
public interface ITaskSchedulerService
{
    /// <summary>
    /// Создаёт (или заменяет) задачу с триггером входа в систему, запускающую
    /// указанный исполняемый файл с наивысшим доступным уровнем прав для текущего пользователя.
    /// </summary>
    void CreateLogonTask(
        string taskName,
        string exePath,
        string arguments,
        string workingDirectory);

    /// <summary>Удаляет задачу, если она существует. Молча завершается при её отсутствии.</summary>
    void DeleteTask(string taskName);

    bool TaskExists(string taskName);
}
