using Microsoft.Win32;

namespace TextRefine.App.Services;

/// <summary>管理開機自動啟動：寫刪 HKCU Run 的 "TextRefine" 值。</summary>
public static class AutoStartManager
{
    /// <summary>Run 機碼路徑。</summary>
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>登錄值名稱。</summary>
    private const string ValueName = "TextRefine";

    /// <summary>查詢目前是否已設定開機自動啟動。</summary>
    /// <returns>已設定時為 true。</returns>
    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(ValueName) is not null;
    }

    /// <summary>設定或取消開機自動啟動（使用目前執行檔的完整路徑）。</summary>
    /// <param name="enabled">true 為設定，false 為移除。</param>
    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (enabled)
        {
            key.SetValue(ValueName, $"\"{Environment.ProcessPath}\"");
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}