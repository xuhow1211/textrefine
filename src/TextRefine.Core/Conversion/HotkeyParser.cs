namespace TextRefine.Core.Conversion;

/// <summary>熱鍵修飾鍵旗標（與平台無關的抽象值，由各平台的熱鍵服務自行映射）。</summary>
[Flags]
public enum HotkeyModifiers
{
    /// <summary>無修飾鍵。</summary>
    None = 0,

    /// <summary>Ctrl 鍵。</summary>
    Control = 1,

    /// <summary>Alt 鍵。</summary>
    Alt = 2,

    /// <summary>Shift 鍵。</summary>
    Shift = 4,

    /// <summary>Windows 鍵。</summary>
    Windows = 8,
}

/// <summary>一組熱鍵：修飾鍵組合與虛擬鍵碼（Windows VK 碼）。</summary>
/// <param name="Modifiers">修飾鍵組合。</param>
/// <param name="VirtualKey">主鍵的 Windows 虛擬鍵碼。</param>
public sealed record HotkeyBinding(HotkeyModifiers Modifiers, int VirtualKey);

/// <summary>解析熱鍵字串（如 "Ctrl+Alt+1"、"Ctrl+Alt+T"、"F5"）為修飾鍵與虛擬鍵碼。</summary>
public static class HotkeyParser
{
    /// <summary>解析熱鍵字串。</summary>
    /// <param name="hotkey">熱鍵字串，以「+」分隔修飾鍵與主鍵；不區分大小寫。</param>
    /// <returns>解析結果；字串為空或含無法辨識的鍵名時為 null。</returns>
    public static HotkeyBinding? Parse(string? hotkey)
    {
        if (string.IsNullOrWhiteSpace(hotkey))
        {
            return null;
        }

        var parts = hotkey.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return null;
        }

        var modifiers = HotkeyModifiers.None;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var modifier = parts[i].ToLowerInvariant() switch
            {
                "ctrl" or "control" => HotkeyModifiers.Control,
                "alt" => HotkeyModifiers.Alt,
                "shift" => HotkeyModifiers.Shift,
                "win" or "windows" => HotkeyModifiers.Windows,
                _ => (HotkeyModifiers?)null,
            };
            if (modifier is null)
            {
                return null;
            }

            modifiers |= modifier.Value;
        }

        var key = ParseKey(parts[^1]);
        if (key is null)
        {
            return null;
        }

        return new HotkeyBinding(modifiers, key.Value);
    }

    /// <summary>解析主鍵名稱為 Windows 虛擬鍵碼。</summary>
    /// <param name="keyName">主鍵名稱（單一字元、F1~F24 或 Space）。</param>
    /// <returns>虛擬鍵碼；無法辨識時為 null。</returns>
    private static int? ParseKey(string keyName)
    {
        var name = keyName.Trim().ToLowerInvariant();
        if (name.Length == 1)
        {
            var c = char.ToUpperInvariant(name[0]);
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                return c;
            }
        }

        if (name.Length >= 2 && name[0] == 'f' && int.TryParse(name[1..], out var functionNumber))
        {
            if (functionNumber is >= 1 and <= 24)
            {
                return 0x70 + functionNumber - 1;
            }
        }

        if (name == "space")
        {
            return 0x20;
        }

        return null;
    }
}