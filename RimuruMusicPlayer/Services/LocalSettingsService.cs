using System.Text.Json;
using RimuruMusicPlayer.Contracts.Services;
using RimuruMusicPlayer.Helpers;

namespace RimuruMusicPlayer.Services;

public sealed class LocalSettingsService : ILocalSettingsService
{
    private readonly string _path = Path.Combine(AppStorage.LocalFolder.Path, "LocalSettings.json");
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Dictionary<string, string>? _settings;

    private async Task<Dictionary<string, string>> LoadAsync()
    {
        if (_settings is null && File.Exists(_path))
        {
            var json = await File.ReadAllTextAsync(_path);
            _settings = JsonSerializer.Deserialize(json, JsonContext.Default.DictionaryStringString);
        }
        return _settings ??= [];
    }

    public async Task<bool> ContainsSettingAsync(string key)
    {
        await _gate.WaitAsync();
        try { return (await LoadAsync()).ContainsKey(key); }
        finally { _gate.Release(); }
    }

    public async Task<T?> ReadSettingAsync<T>(string key)
    {
        string? value;
        await _gate.WaitAsync();
        try
        {
            (await LoadAsync()).TryGetValue(key, out value);
        }
        finally
        {
            _gate.Release();
        }
        return value is null ? default : await Json.ToObjectAsync<T>(value);
    }

    public async Task SaveSettingAsync<T>(string key, T? value)
    {
        if (value is null)
        {
            return;
        }

        // Several view models save concurrently, particularly during shutdown.
        await _gate.WaitAsync();
        try
        {
            var settings = await LoadAsync();
            var serialized = await Json.StringifyAsync(value);
            if (settings.TryGetValue(key, out var previous) && previous == serialized)
            {
                return;
            }
            settings[key] = serialized;
            var json = JsonSerializer.Serialize(settings, JsonContext.Default.DictionaryStringString);
            var temp = _path + "." + Environment.ProcessId + ".tmp";
            await File.WriteAllTextAsync(temp, json);
            File.Move(temp, _path, overwrite: true);
        }
        finally
        {
            _gate.Release();
        }
    }
}
