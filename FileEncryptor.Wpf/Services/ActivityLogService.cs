using System.IO;
using System.Text;
using System.Text.Json;

namespace FileEncryptor.Wpf.Services;

public sealed class ActivityEntry
{
    public DateTime Utc { get; set; }
    public string Kind { get; set; } = "";
    public bool Success { get; set; }
    public string? InputFile { get; set; }
    public string? OutputFile { get; set; }
    public string? ErrorHint { get; set; }
}

public sealed class ActivityLogService
{
    private readonly string _path;
    private const int MaxEntries = 500;
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = false };

    public ActivityLogService(string? logPath = null)
    {
        _path = logPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "file-encryptor",
            "activity.jsonl");
    }

    public string LogFilePath => _path;

    public void Append(ActivityEntry entry)
    {
        entry.Utc = entry.Utc.Kind == DateTimeKind.Utc ? entry.Utc : entry.Utc.ToUniversalTime();
        var dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var line = JsonSerializer.Serialize(entry, JsonOpts);
        File.AppendAllText(_path, line + Environment.NewLine, Encoding.UTF8);
        TrimIfNeeded();
    }

    private void TrimIfNeeded()
    {
        try
        {
            if (!File.Exists(_path))
                return;
            var lines = File.ReadAllLines(_path, Encoding.UTF8);
            if (lines.Length <= MaxEntries)
                return;
            var tail = lines[^MaxEntries..];
            File.WriteAllLines(_path, tail, Encoding.UTF8);
        }
        catch
        {
            // ignore
        }
    }

    /// <summary>Newest entries first, for display.</summary>
    public IReadOnlyList<string> GetRecentDisplayLines(int maxLines = 80)
    {
        var list = new List<string>();
        if (!File.Exists(_path))
            return list;

        string[] lines;
        try
        {
            lines = File.ReadAllLines(_path, Encoding.UTF8);
        }
        catch
        {
            return list;
        }

        var entries = new List<ActivityEntry>();
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            try
            {
                var e = JsonSerializer.Deserialize<ActivityEntry>(line);
                if (e is not null)
                    entries.Add(e);
            }
            catch
            {
                // skip bad lines
            }
        }

        for (var i = entries.Count - 1; i >= 0 && list.Count < maxLines; i--)
            list.Add(FormatLine(entries[i]));

        return list;
    }

    private static string FormatLine(ActivityEntry e)
    {
        var t = e.Utc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss") + " UTC";
        var status = e.Success ? "OK" : "Failed";
        var sb = new StringBuilder();
        sb.Append(t).Append(" · ").Append(e.Kind).Append(" · ").Append(status);
        if (!string.IsNullOrEmpty(e.InputFile))
            sb.Append(" · ").Append(e.InputFile);
        if (!string.IsNullOrEmpty(e.OutputFile))
            sb.Append(" → ").Append(e.OutputFile);
        if (!e.Success && !string.IsNullOrEmpty(e.ErrorHint))
            sb.Append(" — ").Append(e.ErrorHint);
        return sb.ToString();
    }

    public void Clear()
    {
        try
        {
            if (File.Exists(_path))
                File.Delete(_path);
        }
        catch
        {
            // ignore
        }
    }

    public void ExportTo(string destinationPath)
    {
        if (!File.Exists(_path))
        {
            File.WriteAllText(destinationPath, "", Encoding.UTF8);
            return;
        }

        File.Copy(_path, destinationPath, overwrite: true);
    }
}
