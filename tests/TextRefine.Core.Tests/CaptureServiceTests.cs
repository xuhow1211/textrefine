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
}