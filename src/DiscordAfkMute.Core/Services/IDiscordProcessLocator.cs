namespace DiscordAfkMute.Core.Services;

/// <summary>Сведения о найденном процессе Discord.</summary>
public sealed class DiscordProcessInfo
{
    public int ProcessId { get; init; }

    public string ProcessName { get; init; } = string.Empty;

    /// <summary>
    /// Запущен ли Discord с правами администратора.
    /// <c>null</c> — определить не удалось.
    /// </summary>
    public bool? IsElevated { get; init; }
}

/// <summary>
/// Ищет запущенный процесс Discord.
/// Наличие видимого окна не требуется, поэтому Discord обнаруживается
/// и когда он свёрнут в трей.
/// </summary>
public interface IDiscordProcessLocator
{
    /// <summary>Возвращает основной процесс Discord или <c>null</c>, если Discord не запущен.</summary>
    DiscordProcessInfo? Find();
}
