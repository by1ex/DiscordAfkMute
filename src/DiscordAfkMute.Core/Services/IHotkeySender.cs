using DiscordAfkMute.Core.Models;

namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Отправляет нажатие сочетания клавиш в системную очередь ввода.
/// Нажатие видно всем приложениям, поэтому Discord реагирует на него,
/// даже если он свёрнут в трей и не имеет фокуса.
/// </summary>
public interface IHotkeySender
{
    /// <summary>
    /// Нажимает и отпускает указанное сочетание клавиш.
    /// </summary>
    /// <exception cref="Exception">Если системе не удалось передать ввод.</exception>
    void Send(MuteHotkey hotkey);
}
