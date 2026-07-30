namespace DiscordAfkMute.Core.Services;

/// <summary>Наличие пользователя в голосовом канале Discord (по UI).</summary>
public enum DiscordVoicePresence
{
    /// <summary>Процесс Discord не найден.</summary>
    DiscordNotFound,

    /// <summary>
    /// Окно Discord есть, но кнопки микрофона нет — пользователь не в голосовом канале.
    /// </summary>
    NotInVoiceChannel,

    /// <summary>Кнопка микрофона найдена — пользователь в голосовом канале.</summary>
    InVoiceChannel,

    /// <summary>
    /// Discord запущен, но окна для UI Automation нет (например, только в трее).
    /// Нельзя надёжно сказать, в голосе ли пользователь.
    /// </summary>
    Unknown,
}

/// <summary>Снимок голосового UI Discord за один проход UI Automation.</summary>
public sealed class DiscordVoiceUiSnapshot
{
    public DiscordVoicePresence Presence { get; init; }

    /// <summary>
    /// Состояние микрофона, если <see cref="Presence"/> = <see cref="DiscordVoicePresence.InVoiceChannel"/>;
    /// иначе <c>null</c>.
    /// </summary>
    public bool? MicrophoneMuted { get; init; }

    public bool IsInVoiceChannel => Presence == DiscordVoicePresence.InVoiceChannel;

    public static DiscordVoiceUiSnapshot DiscordNotFound() =>
        new() { Presence = DiscordVoicePresence.DiscordNotFound };

    public static DiscordVoiceUiSnapshot NotInVoice() =>
        new() { Presence = DiscordVoicePresence.NotInVoiceChannel };

    public static DiscordVoiceUiSnapshot Unknown() =>
        new() { Presence = DiscordVoicePresence.Unknown };

    public static DiscordVoiceUiSnapshot InVoice(bool muted) =>
        new() { Presence = DiscordVoicePresence.InVoiceChannel, MicrophoneMuted = muted };
}
