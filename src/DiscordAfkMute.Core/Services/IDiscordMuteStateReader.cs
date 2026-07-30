namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Читает реальное состояние микрофона из UI Discord (UI Automation).
/// </summary>
public interface IDiscordMuteStateReader
{
    /// <summary>
    /// Возвращает <c>true</c>, если микрофон отключён; <c>false</c>, если включён;
    /// <c>null</c>, если определить не удалось (Discord в трее, нет голосового канала,
    /// кнопка не найдена и т.п.).
    /// </summary>
    bool? TryReadMuted();
}
