using System.Drawing;
using System.Runtime.InteropServices;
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

    /// <summary>取得熱鍵註冊狀態說明文字的提供者；由主程式設定，避免本類別直接依賴 HotkeyManager。</summary>
    public Func<string?>? HotkeyStatusProvider { get; set; }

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
        var testHotkeyItem = new ToolStripMenuItem("測試熱鍵");
        testHotkeyItem.Click += (_, _) => ShowHotkeyStatus();
        var exitItem = new ToolStripMenuItem("結束");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();
        menu.Items.Add(settingsItem);
        menu.Items.Add(testHotkeyItem);
        menu.Items.Add(exitItem);
        _icon.ContextMenuStrip = menu;
    }

    /// <summary>以主程式提供的狀態文字顯示「測試熱鍵」對話框；無資料時不顯示。</summary>
    private void ShowHotkeyStatus()
    {
        var message = HotkeyStatusProvider?.Invoke();
        if (string.IsNullOrEmpty(message))
        {
            return;
        }

        MessageBox.Show(message, "TextRefine 熱鍵狀態", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
    /// <returns>16x16 圖示（回傳值自行持有控制代碼，隨 NotifyIcon 一起釋放）。</returns>
    private static Icon CreateIcon()
    {
        using var bitmap = new Bitmap(16, 16);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.Teal);
            graphics.FillRectangle(Brushes.White, 3, 3, 10, 10);
        }

        // GetHicon 產生的 HICON 不由 Icon.FromHandle 接管，因此複製一份由 GDI+ 管理的 Icon 後，
        // 以 DestroyIcon 釋放原始 HICON，避免遺漏。
        var hIcon = bitmap.GetHicon();
        try
        {
            using var fromHandle = Icon.FromHandle(hIcon);
            return (Icon)fromHandle.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }

    /// <summary>user32 DestroyIcon 的 P/Invoke（釋放 GetHicon 產生的 HICON）。</summary>
    private static class NativeMethods
    {
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DestroyIcon(IntPtr hIcon);
    }
}