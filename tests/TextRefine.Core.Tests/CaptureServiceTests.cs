using System.Windows;

using TextRefine.App.Capture;

using Xunit;

namespace TextRefine.Core.Tests;

/// <summary>CaptureService 剪貼簿快照測試。</summary>
public sealed class CaptureServiceTests
{
    /// <summary>快照應列舉來源所有格式，保留文字、HTML 與自訂格式的資料。</summary>
    [Fact]
    public void CreateSnapshot_保留全部格式的資料()
    {
        var source = new DataObject();
        source.SetData(DataFormats.UnicodeText, "原文");
        source.SetData(DataFormats.Html, "<html><body>HTML 內容</body></html>");
        var customData = new[] { 1, 2, 3 };
        source.SetData("TextRefine.CustomFormat", customData);

        var backup = CaptureService.CreateSnapshot(source);

        Assert.Equal("原文", backup.GetData(DataFormats.UnicodeText));
        Assert.Equal("<html><body>HTML 內容</body></html>", backup.GetData(DataFormats.Html));
        Assert.Same(customData, backup.GetData("TextRefine.CustomFormat"));
    }

    /// <summary>快照不含來源缺少的格式。</summary>
    [Fact]
    public void CreateSnapshot_不含來源缺少的格式()
    {
        var source = new DataObject();
        source.SetData(DataFormats.UnicodeText, "原文");

        var backup = CaptureService.CreateSnapshot(source);

        Assert.True(backup.GetDataPresent(DataFormats.UnicodeText));
        Assert.False(backup.GetDataPresent(DataFormats.Bitmap));
    }

    /// <summary>修飾鍵狀態全為 0（放開）時應判定為全部釋放，擷取可立刻送出模擬 Ctrl+C。</summary>
    [Fact]
    public void IsModifierSetReleased_全部放開時回傳true()
    {
        Assert.True(CaptureService.IsModifierSetReleased(0, 0, 0, 0, 0));
    }

    /// <summary>任一修飾鍵最高位元為 1（正被按住）時應判定為未全釋放。</summary>
    [Fact]
    public void IsModifierSetReleased_任一按住時回傳false()
    {
        const short pressed = unchecked((short)0x8000);
        Assert.False(CaptureService.IsModifierSetReleased(0, pressed, 0, 0, 0));
        Assert.False(CaptureService.IsModifierSetReleased(pressed, 0, 0, 0, 0));
        Assert.False(CaptureService.IsModifierSetReleased(0, 0, 0, 0, pressed));
    }

    /// <summary>GetAsyncKeyState 回傳 0 表示放開；其他低位元雜訊與切換狀態位元不影響判定。</summary>
    [Fact]
    public void IsKeyReleased_依最高位元判定()
    {
        Assert.True(CaptureService.IsKeyReleased(0));
        Assert.True(CaptureService.IsKeyReleased(0x0001));
        Assert.False(CaptureService.IsKeyReleased(unchecked((short)0x8000)));
        // 低位元雜訊與切換狀態位元（重複按下的 transient 位元）不應影響放開判定。
        Assert.True(CaptureService.IsKeyReleased(0x7FFF));
    }
}