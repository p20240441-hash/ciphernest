using System.IO;
using System.Text.Json;

namespace FileEncryptor.Wpf.Services;

public sealed class AppSettingsService
{
    private readonly string _path;

    public AppSettingsService(string? settingsPath = null)
    {
        _path = settingsPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "file-encryptor",
            "settings.json");
    }

    public string? LoadLastDirectory()
    {
        try
        {
            if (!File.Exists(_path))
                return null;
            var json = File.ReadAllText(_path);
            var s = JsonSerializer.Deserialize<SettingsDto>(json);
            var dir = s?.LastDirectory?.Trim();
            if (string.IsNullOrEmpty(dir))
                return null;
            return Directory.Exists(dir) ? dir : null;
        }
        catch
        {
            return null;
        }
    }

    public void SaveLastDirectory(string directory)
    {
        try
        {
            var dir = Path.GetFullPath(directory);
            if (!Directory.Exists(dir))
                return;

            var parent = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(parent))
                Directory.CreateDirectory(parent);

            var dto = new SettingsDto { LastDirectory = dir };

            var opts = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(_path, JsonSerializer.Serialize(dto, opts));
        }
        catch
        {
            // ignore persistence failures
        }
    }

    private sealed class SettingsDto
    {
        public string? LastDirectory { get; set; }
    }
}
