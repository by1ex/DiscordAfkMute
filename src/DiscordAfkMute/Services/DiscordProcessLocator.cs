using System.Diagnostics;
using System.Runtime.InteropServices;
using DiscordAfkMute.Core.Services;

namespace DiscordAfkMute.Services;

/// <summary>
/// Ищет процесс Discord по имени.
/// Видимое окно не требуется, поэтому Discord обнаруживается и когда он свёрнут в трей
/// (раньше поиск шёл по <c>MainWindowHandle</c>, который в этом случае равен нулю).
/// </summary>
public sealed class DiscordProcessLocator : IDiscordProcessLocator
{
    private static readonly string[] ProcessNames =
    [
        "Discord",
        "DiscordPTB",
        "DiscordCanary",
        "DiscordDevelopment",
    ];

    public DiscordProcessInfo? Find()
    {
        foreach (var name in ProcessNames)
        {
            Process[] processes = Process.GetProcessesByName(name);
            try
            {
                Process? main = SelectMainProcess(processes);
                if (main is null)
                    continue;

                return new DiscordProcessInfo
                {
                    ProcessId = main.Id,
                    ProcessName = main.ProcessName,
                    IsElevated = TryGetIsElevated(main.Id),
                };
            }
            finally
            {
                foreach (var process in processes)
                    process.Dispose();
            }
        }

        return null;
    }

    /// <summary>
    /// Discord состоит из нескольких процессов Chromium с одинаковым именем.
    /// Основной запускается раньше дочерних, поэтому выбираем самый ранний по времени старта.
    /// </summary>
    private static Process? SelectMainProcess(Process[] processes)
    {
        Process? earliest = null;
        DateTime earliestStart = DateTime.MaxValue;

        foreach (var process in processes)
        {
            DateTime startTime;
            try
            {
                startTime = process.StartTime;
            }
            catch
            {
                // Время запуска недоступно — считаем такой процесс наименее подходящим.
                startTime = DateTime.MaxValue;
            }

            if (earliest is null || startTime < earliestStart)
            {
                earliest = process;
                earliestStart = startTime;
            }
        }

        return earliest;
    }

    /// <summary>
    /// Определяет, запущен ли процесс с повышенными правами.
    /// Возвращает <c>null</c>, если однозначного ответа получить не удалось.
    /// </summary>
    private static bool? TryGetIsElevated(int processId)
    {
        IntPtr process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (process == IntPtr.Zero)
            return null;

        try
        {
            if (!OpenProcessToken(process, TOKEN_QUERY, out IntPtr token))
            {
                // Отказ в доступе к токену возможен только у процесса с более высокими правами.
                return Marshal.GetLastWin32Error() == ERROR_ACCESS_DENIED ? true : null;
            }

            try
            {
                if (!GetTokenInformation(token, TokenElevation, out uint isElevated, sizeof(uint), out _))
                    return null;

                return isElevated != 0;
            }
            finally
            {
                CloseHandle(token);
            }
        }
        finally
        {
            CloseHandle(process);
        }
    }

    // ── WinAPI ────────────────────────────────────────────────────────────────

    private const int PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const int TOKEN_QUERY = 0x0008;
    private const int TokenElevation = 20;
    private const int ERROR_ACCESS_DENIED = 5;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(int processAccess, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr processHandle, int desiredAccess, out IntPtr tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(
        IntPtr tokenHandle,
        int tokenInformationClass,
        out uint tokenInformation,
        int tokenInformationLength,
        out int returnLength);
}
