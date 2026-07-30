namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Записывает строки лога в %LOCALAPPDATA%\DiscordAfkMute\Logs\app-yyyy-MM-dd.log.
/// </summary>
public interface ILogService
{
    void Log(string message);
    void LogError(string message, Exception? exception = null);
}
