namespace DiscordAfkMute.Core.Models;

/// <summary>
/// Сочетание клавиш, которое приложение отправляет системе для переключения микрофона.
/// Должно совпадать с <b>глобальной</b> горячей клавишей Discord
/// (Настройки → Горячие клавиши → «Отключить микрофон»), иначе Discord не отреагирует.
/// </summary>
public sealed class MuteHotkey
{
    /// <summary>Код клавиши «M» — значение по умолчанию.</summary>
    public const int DefaultVirtualKey = 0x4D;

    /// <summary>Виртуальный код клавиши (VK_*), например 0x4D для «M».</summary>
    public int VirtualKey { get; set; } = DefaultVirtualKey;

    public bool Ctrl { get; set; } = true;
    public bool Shift { get; set; } = true;
    public bool Alt { get; set; }

    /// <summary>
    /// Приводит сочетание к корректному виду: проверяет код клавиши и требует
    /// хотя бы один модификатор, чтобы одиночная клавиша не попадала в активное окно.
    /// </summary>
    public static MuteHotkey Normalize(MuteHotkey hotkey)
    {
        if (hotkey.VirtualKey is < 0x01 or > 0xFE)
            hotkey.VirtualKey = DefaultVirtualKey;

        if (!hotkey.Ctrl && !hotkey.Shift && !hotkey.Alt)
        {
            hotkey.Ctrl = true;
            hotkey.Shift = true;
        }

        return hotkey;
    }

    /// <summary>Создаёт независимую копию, чтобы настройки и UI не изменяли один и тот же экземпляр.</summary>
    public MuteHotkey Clone() => new()
    {
        VirtualKey = VirtualKey,
        Ctrl = Ctrl,
        Shift = Shift,
        Alt = Alt,
    };
}
