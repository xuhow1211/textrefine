using System.IO;

using TextRefine.Core.Models;
using TextRefine.Core.Services;

using Xunit;

namespace TextRefine.Core.Tests;

/// <summary>SettingsService 設定讀寫測試（一律使用暫存目錄，不動真實 %APPDATA%）。</summary>
public sealed class SettingsServiceTests
{
    /// <summary>建立在暫存區下的唯一測試目錄。</summary>
    /// <returns>暫存測試目錄完整路徑。</returns>
    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "TextRefineTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    /// <summary>設定 record 的預設值符合規格。</summary>
    [Fact]
    public void AppConfig_預設值符合規格()
    {
        var config = new AppConfig();

        Assert.Equal("Ctrl+Alt+1", config.Hotkeys.ToEnglish);
        Assert.Equal("Ctrl+Alt+2", config.Hotkeys.ToChinese);
        Assert.Equal("Ctrl+Alt+3", config.Hotkeys.Polish);
        Assert.Equal("claude-sonnet-4-6", config.Model);
        Assert.Equal(30, config.TimeoutSeconds);
    }

    /// <summary>設定檔不存在時，Load 回傳預設值。</summary>
    [Fact]
    public void Load_檔案不存在回傳預設值()
    {
        var directory = CreateTempDirectory();
        try
        {
            var service = new SettingsService(Path.Combine(directory, "settings.json"));

            var config = service.Load();

            Assert.Equal(new AppConfig(), config);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>設定檔存在但缺部分欄位時，缺的欄位用預設值，其餘用檔案值。</summary>
    [Fact]
    public void Load_缺部分欄位用預設值()
    {
        var directory = CreateTempDirectory();
        try
        {
            var filePath = Path.Combine(directory, "settings.json");
            File.WriteAllText(filePath, """{ "model": "claude-opus-4-7" }""");
            var service = new SettingsService(filePath);

            var config = service.Load();

            Assert.Equal("claude-opus-4-7", config.Model);
            Assert.Equal(new HotkeySettings(), config.Hotkeys);
            Assert.Equal(30, config.TimeoutSeconds);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>設定檔內容損壞（非 JSON 或結構錯誤）時，Load 回傳預設值且不丟例外。</summary>
    [Fact]
    public void Load_檔案損壞回傳預設值()
    {
        var directory = CreateTempDirectory();
        try
        {
            var filePath = Path.Combine(directory, "settings.json");
            File.WriteAllText(filePath, "{ 這不是合法的 JSON !!!");
            var service = new SettingsService(filePath);

            var config = service.Load();

            Assert.Equal(new AppConfig(), config);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>儲存後載入，內容與存入設定一致。</summary>
    [Fact]
    public void Save_儲存後Load回讀一致()
    {
        var directory = CreateTempDirectory();
        try
        {
            var service = new SettingsService(Path.Combine(directory, "settings.json"));
            var config = new AppConfig
            {
                Hotkeys = new HotkeySettings
                {
                    ToEnglish = "Ctrl+Alt+E",
                    ToChinese = "Ctrl+Alt+C",
                    Polish = "Ctrl+Alt+P",
                },
                Model = "claude-opus-4-7",
                TimeoutSeconds = 45,
            };

            service.Save(config);
            var loaded = service.Load();

            Assert.Equal(config, loaded);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>儲存時設定檔所在目錄不存在，會自動建立並成功寫入。</summary>
    [Fact]
    public void Save_目錄不存在自動建立()
    {
        var directory = CreateTempDirectory();
        try
        {
            var service = new SettingsService(Path.Combine(directory, "nested", "settings.json"));

            service.Save(new AppConfig());

            Assert.True(File.Exists(Path.Combine(directory, "nested", "settings.json")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}