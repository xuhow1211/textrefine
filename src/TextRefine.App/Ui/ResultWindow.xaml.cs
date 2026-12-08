using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;

using TextRefine.App.Capture;
using TextRefine.Core.Conversion;
using TextRefine.Core.Models;

using Clipboard = System.Windows.Clipboard;
using MessageBox = System.Windows.MessageBox;

namespace TextRefine.App.Ui;

/// <summary>結果彈窗：顯示原文與轉換結果，提供複製、替換原處、關閉三個動作。</summary>
public partial class ResultWindow : Window
{
    /// <summary>替換動作後、還原使用者原剪貼簿前的延遲（讓貼上的程式先讀到內容）。</summary>
    private static readonly TimeSpan RestoreDelay = TimeSpan.FromMilliseconds(200);

    private readonly CaptureService _capture;
    private readonly FocusRestorer _focusRestorer;
    private readonly IntPtr _sourceWindow;
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
    private bool _actionTaken;

    /// <summary>取得轉換模式的顯示標題。</summary>
    /// <param name="mode">轉換模式。</param>
    /// <returns>標題文字。</returns>
    public static string GetModeTitle(ConversionMode mode) => mode switch
    {
        ConversionMode.ToEnglish => "翻譯成英文",
        ConversionMode.ToChinese => "翻譯成繁體中文",
        ConversionMode.Polish => "修飾美化",
        _ => string.Empty,
    };

    /// <summary>建立結果彈窗。呼叫端須再呼叫 <see cref="PositionNearCursor"/> 與 <see cref="Show"/>。</summary>
    /// <param name="request">轉換請求（提供模式標題）。</param>
    /// <param name="sourceText">選取的原文。</param>
    /// <param name="capture">擷取服務（關閉未處理時還原剪貼簿）。</param>
    /// <param name="focusRestorer">焦點還原服務（替換原處用）。</param>
    /// <param name="sourceWindow">擷取時記下的原前景視窗。</param>
    public ResultWindow(ConversionRequest request, string sourceText, CaptureService capture, FocusRestorer focusRestorer, IntPtr sourceWindow)
    {
        InitializeComponent();
        _capture = capture;
        _focusRestorer = focusRestorer;
        _sourceWindow = sourceWindow;

        TitleText.Text = GetModeTitle(request.Mode);
        SourceText.Text = sourceText;
        ResultText.Text = string.Empty;
        StatusText.Text = "轉換中…";
        CopyButton.IsEnabled = false;
        ReplaceButton.IsEnabled = false;

        PreviewKeyDown += OnPreviewKeyDown;
    }

    /// <summary>把視窗定位到滑鼠游標附近，並避免超出螢幕工作區。須在 Show 之前呼叫。</summary>
    public void PositionNearCursor()
    {
        // 座標系說明：WinForms 的 Cursor.Position 與 Screen 工作區以「像素」為單位，
        // 而 WPF 的 Left/Top/Width/Height 以 DIP 為單位。先全部以像素計算視窗在該螢幕的放置矩形，
        // 最後除回 DPI 比例換成 DIP 指定 Left/Top。
        // DPI 比例取主螢幕的系統 DPI（Graphics.FromHwnd(IntPtr.Zero) 即主螢幕 DC），
        // 多螢幕不同 DPI 時為近似值。
        var cursor = System.Windows.Forms.Cursor.Position;
        var workArea = System.Windows.Forms.Screen.FromPoint(cursor).WorkingArea;

        double dpi;
        using (var graphics = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
        {
            dpi = graphics.DpiX;
        }

        var scale = dpi / 96.0;

        var widthPx = Width * scale;
        var heightPx = Height * scale;

        var leftPx = cursor.X + 16 - widthPx / 2;
        var topPx = cursor.Y + 16 - heightPx / 2;
        leftPx = Math.Max(workArea.Left, Math.Min(leftPx, workArea.Right - widthPx));
        topPx = Math.Max(workArea.Top, Math.Min(topPx, workArea.Bottom - heightPx));

        Left = leftPx / scale;
        Top = topPx / scale;
    }

    /// <summary>顯示轉換結果；成功時啟用複製與替換，失敗時狀態列顯示錯誤。須在 UI 執行緒呼叫。</summary>
    /// <param name="result">轉換結果。</param>
    public void ShowResult(ConversionResult result)
    {
        if (result.Success)
        {
            ResultText.Text = result.Output;
            StatusText.Text = $"完成，耗時 {_stopwatch.Elapsed.TotalSeconds:0.#} 秒";
            CopyButton.IsEnabled = true;
            ReplaceButton.IsEnabled = true;
        }
        else
        {
            StatusText.Text = result.ErrorMessage ?? "轉換失敗";
        }
    }

    /// <summary>複製結果到剪貼簿後關閉視窗。複製的產出就是剪貼簿內容，故不還原原剪貼簿。</summary>
    /// <param name="sender">事件來源。</param>
    /// <param name="e">事件參數。</param>
    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(ResultText.Text))
        {
            return;
        }

        try
        {
            Clipboard.SetText(ResultText.Text);
            // 記為已動作：複製的產出即剪貼簿內容，關閉時不可再把剪貼簿蓋回擷取前原內容。
            _actionTaken = true;
            Close();
        }
        catch (COMException)
        {
            // 剪貼簿可能被其他程序鎖定；提示後留在視窗讓使用者再試或改用替換。
            MessageBox.Show(this, "剪貼簿暫時無法寫入（可能被其他程式占用），請再試一次。", "TextRefine", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>切回原視窗貼上新文字後關閉視窗；失敗時先提示再關閉。</summary>
    /// <param name="sender">事件來源。</param>
    /// <param name="e">事件參數。</param>
    private async void OnReplaceClick(object sender, RoutedEventArgs e)
    {
        CopyButton.IsEnabled = false;
        ReplaceButton.IsEnabled = false;
        _actionTaken = true;
        try
        {
            var replaced = await _focusRestorer.ReplaceSelectionAsync(_sourceWindow, ResultText.Text);
            if (!replaced)
            {
                MessageBox.Show(this, "找不到原視窗，請改用複製。", "TextRefine", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            // async void 的例外不允許逃逸；先提示失敗原因。
            MessageBox.Show(this, $"替換失敗：{ex.Message}", "TextRefine", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            // 無論成敗，延遲還原使用者原剪貼簿（貼上的程式讀取後即還原），再關閉視窗。
            RestoreClipboardAfterDelay();
            Close();
        }
    }

    /// <summary>延遲 200ms 後還原使用者原剪貼簿（替換流程使用；此時貼上的內容已被原視窗使用）；還原失敗靜默忽略。</summary>
    private async void RestoreClipboardAfterDelay()
    {
        try
        {
            await Task.Delay(RestoreDelay).ConfigureAwait(true);
            _capture.RestoreClipboard();
        }
        catch (Exception)
        {
            // 還原使用者剪貼簿失敗不影響已完成的複製／替換結果。
        }
    }

    /// <summary>關閉視窗。</summary>
    /// <param name="sender">事件來源。</param>
    /// <param name="e">事件參數。</param>
    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    /// <summary>按 Esc 直接關閉。</summary>
    /// <param name="sender">事件來源。</param>
    /// <param name="e">事件參數。</param>
    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    /// <summary>關閉時若未複製也未替換，還原擷取前備份的剪貼簿內容。</summary>
    /// <param name="e">事件參數。</param>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_actionTaken)
        {
            try
            {
                _capture.RestoreClipboard();
            }
            catch (Exception)
            {
                // 關閉流程的還原可能因剪貼簿被其他程序鎖定而失敗，不得再丟例外而閃退。
            }
        }
    }
}