using System.IO;
using System.Text.Json;

using TextRefine.Core.Models;

namespace TextRefine.Core.Services;

/// <summary>以 JSON 檔案（預設 %APPDATA%\TextRefine\settings.json）承載的設定服務。</summary>
public sealed class SettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private readonly string _filePath;

    /// <summary>以預設路徑（%APPDATA%\TextRefine\settings.json）建立服務。</summary>
    public SettingsService() : this(GetDefaultFilePath())
    {
    }

    /// <summary>以指定路徑建立服務（供測試或特殊部署使用）。</summary>
    /// <param name="filePath">設定檔完整路徑。</param>
    public SettingsService(string filePath)
    {
        _filePath = filePath;
    }

    /// <summary>取得預設設定檔路徑：%APPDATA%\TextRefine\settings.json。</summary>
    /// <returns>預設設定檔完整路徑。</returns>
    public static string GetDefaultFilePath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "TextRefine", "settings.json");
    }

    /// <summary>載入設定；檔案不存在或損壞時回傳預設值，不丟例外。</summary>
    /// <returns>應用設定。</returns>
    public AppConfig Load()
    {
        if (!File.Exists(_filePath))
        {
            return new AppConfig();
        }

        AppConfig? loaded;
        try
        {
            loaded = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(_filePath), SerializerOptions);
        }
        catch (JsonException)
        {
            return new AppConfig();
        }

        return loaded ?? new AppConfig();
    }

    /// <summary>儲存設定；設定檔目錄不存在時自動建立。</summary>
    /// <param name="config">要儲存的應用設定。</param>
    public void Save(AppConfig config)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_filePath, JsonSerializer.Serialize(config, SerializerOptions));
    }
}