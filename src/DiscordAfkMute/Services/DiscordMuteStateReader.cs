using System.Diagnostics;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;
using DiscordAfkMute.Core.Services;

namespace DiscordAfkMute.Services;

/// <summary>
/// Читает состояние кнопки микрофона Discord через UI Automation (TogglePattern).
///
/// Поиск идёт по всем окнам процессов Discord*/PTB/Canary — без привязки к монитору
/// и без требования, чтобы окно было на переднем плане. Работает и когда Discord
/// свёрнут на панель задач. Если Discord полностью в трее и окна нет — вернёт <c>null</c>.
/// </summary>
public sealed class DiscordMuteStateReader : IDiscordMuteStateReader
{
    private static readonly string[] ProcessNames =
    [
        "Discord",
        "DiscordPTB",
        "DiscordCanary",
        "DiscordDevelopment",
    ];

    /// <summary>
    /// Имена кнопки микрофона в разных локалях Discord.
    /// При отключённом микрофоне имя часто остаётся «Заглушить»/«Mute»,
    /// а состояние читается из TogglePattern.ToggleState.
    /// </summary>
    private static readonly string[] MuteButtonNames =
    [
        "Заглушить",
        "Mute",
        "Unmute",
        "Включить микрофон",
        "Отключить микрофон",
        "Unmute Microphone",
        "Mute Microphone",
    ];

    public bool? TryReadMuted()
    {
        HashSet<int> discordPids = CollectDiscordProcessIds();
        if (discordPids.Count == 0)
            return null;

        try
        {
            using var automation = new UIA3Automation();
            automation.TransactionTimeout = TimeSpan.FromMilliseconds(1500);

            AutomationElement desktop = automation.GetDesktop();
            AutomationElement[] windows = desktop.FindAllChildren(cf => cf.ByControlType(ControlType.Window));

            foreach (AutomationElement window in windows)
            {
                int pid;
                try
                {
                    pid = window.Properties.ProcessId.Value;
                }
                catch
                {
                    continue;
                }

                if (!discordPids.Contains(pid))
                    continue;

                bool? muted = TryReadFromWindow(window);
                if (muted.HasValue)
                    return muted;
            }
        }
        catch
        {
            // Дерево доступности Discord нестабильно (Electron) — считаем, что прочитать не удалось.
            return null;
        }

        return null;
    }

    private static bool? TryReadFromWindow(AutomationElement window)
    {
        var cf = window.ConditionFactory;

        foreach (string name in MuteButtonNames)
        {
            AutomationElement? button;
            try
            {
                button = window.FindFirstDescendant(
                    cf.ByControlType(ControlType.Button).And(cf.ByName(name)));
            }
            catch
            {
                continue;
            }

            if (button is null)
                continue;

            // «Заглушить звук» / Deafen тоже Button — отсекаем по точному имени выше.
            // Дополнительно требуем TogglePattern (у микрофона AriaRole=switch).
            bool? muted = ReadToggleMuted(button);
            if (muted.HasValue)
                return muted;
        }

        return null;
    }

    private static bool? ReadToggleMuted(AutomationElement button)
    {
        try
        {
            if (!button.Patterns.Toggle.IsSupported)
                return null;

            ToggleState state = button.Patterns.Toggle.Pattern.ToggleState;

            // On = микрофон отключён (pressed=true / checked=true в AriaProperties).
            return state switch
            {
                ToggleState.On => true,
                ToggleState.Off => false,
                _ => null,
            };
        }
        catch
        {
            return null;
        }
    }

    private static HashSet<int> CollectDiscordProcessIds()
    {
        var ids = new HashSet<int>();

        foreach (string name in ProcessNames)
        {
            Process[] processes = Process.GetProcessesByName(name);
            try
            {
                foreach (Process process in processes)
                    ids.Add(process.Id);
            }
            finally
            {
                foreach (Process process in processes)
                    process.Dispose();
            }
        }

        return ids;
    }
}
