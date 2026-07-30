namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Дописывает строки лога в <c>%LOCALAPPDATA%\DiscordAfkMute\Logs\app-yyyy-MM-dd.log</c>.
/// Все операции ввода/вывода выполняются в режиме «запустил и забыл»;
/// логирование никогда не пробрасывает исключения вызывающему коду.
/// </summary>
public sealed class LogService : ILogService
{
    private static readonly string LogDirectory =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DiscordAfkMute",
            "Logs");

    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    public void Log(string message) =>
        _ = WriteAsync($"[INF] {Timestamp()} {message}");

    public void LogError(string message, Exception? exception = null)
    {
        var text = exception is not null
            ? $"[ERR] {Timestamp()} {message}: {exception.Message}"
            : $"[ERR] {Timestamp()} {message}";
        _ = WriteAsync(text);
    }

    // ── вспомогательные методы ────────────────────────────────────────────────

    private static string Timestamp() => DateTime.Now.ToString("HH:mm:ss");

    private static string LogFilePath() =>
        Path.Combine(LogDirectory, $"app-{DateTime.Now:yyyy-MM-dd}.log");

    private static async Task WriteAsync(string line)
    {
        await WriteLock.WaitAsync().ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(LogDirectory);
            await File.AppendAllTextAsync(LogFilePath(), line + Environment.NewLine)
                      .ConfigureAwait(false);
        }
        catch
        {
            // Логирование не должно пробрасывать исключения.
        }
        finally
        {
            WriteLock.Release();
        }
    }
}
