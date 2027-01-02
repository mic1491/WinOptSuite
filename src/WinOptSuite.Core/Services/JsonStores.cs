using System.Text.Json;
using System.Text.Json.Serialization;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Services;

internal static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static void WriteAtomic<T>(string path, T data)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tempPath = path + ".tmp";
        string json = JsonSerializer.Serialize(data, Options);
        File.WriteAllText(tempPath, json);
        if (File.Exists(path)) File.Delete(path);
        File.Move(tempPath, path);
    }
}

public sealed class JsonBackupStore : IBackupStore
{
    private readonly string _filePath;
    private readonly object _lock = new();

    public JsonBackupStore(string filePath)
    {
        _filePath = filePath;
    }

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinOptSuite", "backup_history.json");

    public BackupHistoryFile Load()
    {
        lock (_lock)
        {
            if (!File.Exists(_filePath))
            {
                return new BackupHistoryFile();
            }

            try
            {
                string json = File.ReadAllText(_filePath);
                return JsonSerializer.Deserialize<BackupHistoryFile>(json, JsonDefaults.Options) ?? new BackupHistoryFile();
            }
            catch
            {
                return new BackupHistoryFile();
            }
        }
    }

    public void Save(BackupHistoryFile history)
    {
        lock (_lock)
        {
            JsonDefaults.WriteAtomic(_filePath, history);
        }
    }

    public void AppendRecord(TweakChangeRecord record)
    {
        lock (_lock)
        {
            var history = Load();
            history.Records.Add(record);
            Save(history);
        }
    }
}

public sealed class JsonSettingsStore : ISettingsStore
{
    private readonly string _filePath;
    private readonly object _lock = new();

    public JsonSettingsStore(string filePath)
    {
        _filePath = filePath;
    }

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinOptSuite", "settings.json");

    public AppSettings Load()
    {
        lock (_lock)
        {
            if (!File.Exists(_filePath))
            {
                return new AppSettings();
            }

            try
            {
                string json = File.ReadAllText(_filePath);
                return JsonSerializer.Deserialize<AppSettings>(json, JsonDefaults.Options) ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }
    }

    public void Save(AppSettings settings)
    {
        lock (_lock)
        {
            JsonDefaults.WriteAtomic(_filePath, settings);
        }
    }
}
