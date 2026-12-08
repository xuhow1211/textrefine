using TextRefine.Core.Conversion;

using Xunit;

namespace TextRefine.Core.Tests;

/// <summary>HotkeyParser 熱鍵字串解析測試。</summary>
public sealed class HotkeyParserTests
{
    /// <summary>解析預設熱鍵字串為正確的修飾鍵與虛擬鍵碼。</summary>
    [Theory]
    [InlineData("Ctrl+Alt+1", HotkeyModifiers.Control | HotkeyModifiers.Alt, '1')]
    [InlineData("Ctrl+Alt+T", HotkeyModifiers.Control | HotkeyModifiers.Alt, 'T')]
    public void Parse_修飾鍵加字母數字(string hotkey, HotkeyModifiers modifiers, char expectedKey)
    {
        var binding = HotkeyParser.Parse(hotkey);

        Assert.NotNull(binding);
        Assert.Equal(modifiers, binding.Modifiers);
        Assert.Equal(expectedKey, binding.VirtualKey);
    }

    /// <summary>解析不區分大小寫。</summary>
    [Fact]
    public void Parse_忽略大小寫()
    {
        var binding = HotkeyParser.Parse("ctrl+alt+q");

        Assert.NotNull(binding);
        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Alt, binding.Modifiers);
        Assert.Equal('Q', binding.VirtualKey);
    }

    /// <summary>解析功能鍵 F1~F24 為 0x70 起的虛擬鍵碼。</summary>
    [Theory]
    [InlineData("F5", 0x70 + 4)]
    [InlineData("f12", 0x70 + 11)]
    public void Parse_功能鍵(string hotkey, int expectedVk)
    {
        var binding = HotkeyParser.Parse(hotkey);

        Assert.NotNull(binding);
        Assert.Equal(HotkeyModifiers.None, binding.Modifiers);
        Assert.Equal(expectedVk, binding.VirtualKey);
    }

    /// <summary>支援 Shift 與 Win 修飾鍵。</summary>
    [Fact]
    public void Parse_支援Shift與Win()
    {
        var binding = HotkeyParser.Parse("Shift+Win+S");

        Assert.NotNull(binding);
        Assert.Equal(HotkeyModifiers.Shift | HotkeyModifiers.Windows, binding.Modifiers);
        Assert.Equal('S', binding.VirtualKey);
    }

    /// <summary>無效字串回傳 null（不丟例外）。</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Fake")]
    [InlineData("Ctrl+Alt+Fake+D")]
    public void Parse_無效字串回Null(string? hotkey)
    {
        Assert.Null(HotkeyParser.Parse(hotkey));
    }
}