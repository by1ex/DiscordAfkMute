namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Абстракция над HKCU\Software\Microsoft\Windows\CurrentVersion\Run.
/// Позволяет тестировать код без обращения к реальному реестру.
/// </summary>
public interface IRegistryService
{
    void SetRunValue(string name, string value);
    void DeleteRunValue(string name);
    bool RunValueExists(string name);
}
