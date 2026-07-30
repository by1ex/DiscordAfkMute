using DiscordAfkMute.Core.Services;
using Microsoft.Win32;

namespace DiscordAfkMute.Services;

/// <summary>
/// Управляет записью автозапуска в HKCU\…\Run.
/// </summary>
public sealed class RegistryService : IRegistryService
{
    private const string RunKeyPath =
        @"Software\Microsoft\Windows\CurrentVersion\Run";

    public void SetRunValue(string name, string value)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? throw new InvalidOperationException(
                   $"Не удалось открыть раздел реестра HKCU\\{RunKeyPath}.");
        key.SetValue(name, value);
    }

    public void DeleteRunValue(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }

    public bool RunValueExists(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        return key?.GetValue(name) is not null;
    }
}
