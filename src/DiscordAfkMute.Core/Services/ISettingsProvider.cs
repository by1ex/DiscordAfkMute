using DiscordAfkMute.Core.Models;

namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Загружает и сохраняет <see cref="AppSettings"/> в
/// %LOCALAPPDATA%\DiscordAfkMute\settings.json.
/// </summary>
public interface ISettingsProvider
{
    /// <summary>Текущий (нормализованный) снимок настроек.</summary>
    AppSettings Current { get; }

    /// <summary>Заменяет текущие настройки (нормализует значения перед сохранением).</summary>
    void Update(AppSettings settings);

    Task SaveAsync();
    Task LoadAsync();
}
