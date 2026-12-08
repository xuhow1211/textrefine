using System.Drawing;
using System.Windows.Forms;

namespace TextRefine.App.Tray;

/// <summary>系統匣服務：NotifyIcon 圖示（程式內嵌產生）、右鍵選單（設定、結束）與氣泡通知。</summary>
public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _icon;

    /// <summary>使用者選「設定」時觸發。</summary>
    public event Action? OpenSettings;

    /// <summary>使用者選「結束」時觸發。</summary>
    public event Action? ExitRequested;

    /// <summary>建立系統匣圖示（Drawing 畫色塊當圖示）與右鍵選單。</summary>
    public TrayIconService()
    {
        _icon = new NotifyIcon
        {
            Icon = CreateIcon(),
            Visible = true,
            Text = "TextRefine",
        };

        var menu = new ContextMenuStrip();
        var settingsItem = new ToolStripMenuItem("設定");
        settingsItem.Click += (_, _) => OpenSettings?.Invoke();
        var exitItem = new ToolStripMenuItem("結束");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();
        menu.Items.Add(settingsItem);
        menu.Items.Add(exitItem);
        _icon.ContextMenuStrip = menu;
    }

    /// <summary>顯示通知氣泡。</summary>
    /// <param name="message">訊息內容。</param>
    public void ShowBubble(string message)
    {
        _icon.ShowBalloonTip(2000, "TextRefine", message, ToolTipIcon.Info);
    }

    /// <summary>隱藏圖示並釋放資源。</summary>
    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }

    /// <summary>以 System.Drawing 產生簡單色塊圖示。</summary>
    /// <returns>16x16 圖示。</returns>
    private static Icon CreateIcon()
    {
        using var bitmap = new Bitmap(16, 16);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.Teal);
            graphics.FillRectangle(Brushes.White, 3, 3, 10, 10);
        }

        return Icon.FromHandle(bitmap.GetHicon());
    }
}