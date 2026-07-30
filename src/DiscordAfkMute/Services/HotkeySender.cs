using System.ComponentModel;
using System.Runtime.InteropServices;
using DiscordAfkMute.Core.Models;
using DiscordAfkMute.Core.Services;

namespace DiscordAfkMute.Services;

/// <summary>
/// Отправляет сочетание клавиш через WinAPI <c>SendInput</c>.
/// Нажатие попадает в системную очередь ввода, поэтому его видит и Discord,
/// свёрнутый в трей: курсор мыши при этом не двигается.
/// </summary>
public sealed class HotkeySender : IHotkeySender
{
    private const int VK_SHIFT = 0x10;
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12; // Alt

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint MAPVK_VK_TO_VSC = 0;

    public void Send(MuteHotkey hotkey)
    {
        ArgumentNullException.ThrowIfNull(hotkey);

        var events = new List<INPUT>(8);

        // Модификаторы зажимаются перед основной клавишей и отпускаются в обратном порядке.
        if (hotkey.Ctrl) events.Add(KeyEvent(VK_CONTROL, keyUp: false));
        if (hotkey.Shift) events.Add(KeyEvent(VK_SHIFT, keyUp: false));
        if (hotkey.Alt) events.Add(KeyEvent(VK_MENU, keyUp: false));

        events.Add(KeyEvent(hotkey.VirtualKey, keyUp: false));
        events.Add(KeyEvent(hotkey.VirtualKey, keyUp: true));

        if (hotkey.Alt) events.Add(KeyEvent(VK_MENU, keyUp: true));
        if (hotkey.Shift) events.Add(KeyEvent(VK_SHIFT, keyUp: true));
        if (hotkey.Ctrl) events.Add(KeyEvent(VK_CONTROL, keyUp: true));

        INPUT[] batch = events.ToArray();

        // Одним вызовом — чтобы реальный ввод пользователя не вклинился внутрь сочетания.
        uint sent = SendInput((uint)batch.Length, batch, Marshal.SizeOf<INPUT>());
        if (sent != batch.Length)
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    private static INPUT KeyEvent(int virtualKey, bool keyUp) => new()
    {
        type = INPUT_KEYBOARD,
        u = new InputUnion
        {
            ki = new KEYBDINPUT
            {
                wVk = (ushort)virtualKey,
                // Скан-код обязателен для программ, читающих ввод на низком уровне, — Discord из их числа.
                wScan = (ushort)MapVirtualKey((uint)virtualKey, MAPVK_VK_TO_VSC),
                dwFlags = keyUp ? KEYEVENTF_KEYUP : 0,
                time = 0,
                dwExtraInfo = IntPtr.Zero,
            },
        },
    };

    // ── WinAPI ────────────────────────────────────────────────────────────────

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    /// <remarks>
    /// Размер объединения задан по самому крупному его варианту (MOUSEINPUT, 32 байта на x64):
    /// <c>SendInput</c> отклоняет вызов, если <c>cbSize</c> не совпадает с ожидаемым.
    /// Проект собирается только под win-x64, поэтому размер фиксирован.
    /// </remarks>
    [StructLayout(LayoutKind.Explicit, Size = 32)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);
}
