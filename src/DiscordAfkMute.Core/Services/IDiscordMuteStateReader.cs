namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Читает реальное состояние микрофона и факт подключения к голосовому каналу из UI Discord.
/// </summary>
public interface IDiscordMuteStateReader
{
    /// <summary>
    /// Один проход UI Automation: есть ли Discord, голосовой канал и состояние микрофона.
    /// </summary>
    DiscordVoiceUiSnapshot Probe();

    /// <summary>
    /// Возвращает <c>true</c>, если микрофон отключён; <c>false</c>, если включён;
    /// <c>null</c>, если определить не удалось.
    /// </summary>
    bool? TryReadMuted() => Probe().MicrophoneMuted;
}
