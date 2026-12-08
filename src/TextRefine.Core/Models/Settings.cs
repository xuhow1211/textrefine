namespace TextRefine.Core.Models;

/// <summary>熱鍵設定：三種轉換模式對應的快速鍵字串（格式如 "Ctrl+Alt+1"）。</summary>
public sealed record HotkeySettings
{
    /// <summary>翻譯成英文的熱鍵。</summary>
    public string ToEnglish { get; init; } = "Ctrl+Alt+1";

    /// <summary>翻譯成繁體中文的熱鍵。</summary>
    public string ToChinese { get; init; } = "Ctrl+Alt+2";

    /// <summary>修飾美化的熱鍵。</summary>
    public string Polish { get; init; } = "Ctrl+Alt+3";
}

/// <summary>應用設定：熱鍵、模型與逾時。</summary>
public sealed record AppConfig
{
    /// <summary>三種模式的熱鍵。</summary>
    public HotkeySettings Hotkeys { get; init; } = new();

    /// <summary>使用的模型名稱。</summary>
    public string Model { get; init; } = "claude-sonnet-4-6";

    /// <summary>API 呼叫逾時秒數。</summary>
    public int TimeoutSeconds { get; init; } = 30;
}