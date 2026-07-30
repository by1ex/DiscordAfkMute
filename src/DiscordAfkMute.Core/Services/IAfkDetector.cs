namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Возвращает время, прошедшее с момента последнего пользовательского ввода.
/// На Windows реализуется через WinAPI GetLastInputInfo.
/// </summary>
public interface IAfkDetector
{
    TimeSpan GetIdleTime();
}
