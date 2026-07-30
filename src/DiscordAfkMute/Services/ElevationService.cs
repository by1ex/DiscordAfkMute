using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using DiscordAfkMute.Core.Services;

namespace DiscordAfkMute.Services;

/// <summary>
/// Проверяет уровень привилегий текущего процесса и при необходимости
/// перезапускает приложение с правами администратора.
/// </summary>
public sealed class ElevationService : IElevationService
{
    public bool IsRunningAsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Перехватывает ошибку Win32 с кодом 1223 (пользователь отклонил запрос UAC)
    /// и возвращает <c>false</c> без выброса исключения.
    /// </remarks>
    public bool RestartAsAdministrator(IReadOnlyCollection<string>? additionalArguments = null)
    {
        try
        {
            var processPath = Environment.ProcessPath
                ?? throw new InvalidOperationException(
                       "Не удалось определить путь к исполняемому файлу приложения.");

            // Формируем аргументы: переданные аргументы + --minimized.
            var parts = new List<string>(additionalArguments ?? []) { "--minimized" };
            var arguments = string.Join(" ", parts);

            var psi = new ProcessStartInfo
            {
                FileName = processPath,
                Arguments = arguments,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppContext.BaseDirectory,
            };

            Process.Start(psi);
            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // Пользователь нажал «Нет» в запросе UAC — не критическая ошибка.
            return false;
        }
    }
}
