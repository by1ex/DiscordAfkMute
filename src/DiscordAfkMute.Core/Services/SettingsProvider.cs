using System.Text.Json;
using DiscordAfkMute.Core.Models;

namespace DiscordAfkMute.Core.Services;

/// <summary>
/// Загружает и сохраняет <see cref="AppSettings"/> из/в
/// <c>%LOCALAPPDATA%\DiscordAfkMute\settings.json</c>.
/// </summary>
public sealed class SettingsProvider : ISettingsProvider
{
    private static readonly string DataDirectory =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DiscordAfkMute");

    private static readonly string SettingsPath =
        Path.Combine(DataDirectory, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    private AppSettings _current = new();

    public AppSettings Current => _current;

    public void Update(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        AppSettings.Normalize(settings);
        _current = settings;
    }

    public async Task SaveAsync()
    {
        Directory.CreateDirectory(DataDirectory);
        var json = JsonSerializer.Serialize(_current, JsonOptions);
        await File.WriteAllTextAsync(SettingsPath, json).ConfigureAwait(false);
    }

    public async Task LoadAsync()
    {
        if (!File.Exists(SettingsPath))
        {
            _current = new AppSettings();
            return;
        }

        try
        {
            var json = await File.ReadAllTextAsync(SettingsPath).ConfigureAwait(false);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            AppSettings.Normalize(loaded);
            _current = loaded;
        }
        catch
        {
            // Файл повреждён или нечитаем — используем настройки по умолчанию.
            _current = new AppSettings();
        }
    }
}
