namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Проверяет и управляет уровнем привилегий текущего процесса.
/// </summary>
public interface IElevationService
{
    /// <summary>Возвращает <c>true</c>, если текущий процесс запущен с правами администратора.</summary>
    bool IsRunningAsAdministrator();

    /// <summary>
    /// Перезапускает приложение с повышенными привилегиями через UAC.
    /// </summary>
    /// <param name="additionalArguments">Дополнительные аргументы командной строки для передачи новому процессу.</param>
    /// <returns>
    /// <c>true</c> — новый процесс с повышенными правами успешно запущен;
    /// <c>false</c> — пользователь отклонил запрос UAC (ошибка Win32 с кодом 1223).
    /// </returns>
    bool RestartAsAdministrator(IReadOnlyCollection<string>? additionalArguments = null);
}
