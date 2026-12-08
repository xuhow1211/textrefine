using System.Diagnostics;
using System.Windows;
using System.Windows.Input;

using TextRefine.App.Capture;
using TextRefine.Core.Conversion;
using TextRefine.Core.Models;

using Clipboard = System.Windows.Clipboard;

namespace TextRefine.App.Ui;

/// <summary>結果彈窗：顯示原文與轉換結果，提供複製、替換原處、關閉三個動作。</summary>
public partial class ResultWindow : Window
{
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
        var cursor = System.Windows.Forms.Cursor.Position;
        var workArea = SystemParameters.WorkArea;
        var width = ActualWidth > 0 ? ActualWidth : Width;
        var height = ActualHeight > 0 ? ActualHeight : Height;

        var left = cursor.X + 16 - width / 2;
        var top = cursor.Y + 16 - height / 2;
        Left = Math.Max(workArea.Left, Math.Min(left, workArea.Right - width));
        Top = Math.Max(workArea.Top, Math.Min(top, workArea.Bottom - height));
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

    /// <summary>複製結果到剪貼簿後關閉視窗。</summary>
    /// <param name="sender">事件來源。</param>
    /// <param name="e">事件參數。</param>
    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(ResultText.Text))
        {
            return;
        }

        Clipboard.SetText(ResultText.Text);
        _actionTaken = true;
        Close();
    }

    /// <summary>切回原視窗貼上新文字後關閉視窗。</summary>
    /// <param name="sender">事件來源。</param>
    /// <param name="e">事件參數。</param>
    private async void OnReplaceClick(object sender, RoutedEventArgs e)
    {
        CopyButton.IsEnabled = false;
        ReplaceButton.IsEnabled = false;
        _actionTaken = true;
        await _focusRestorer.ReplaceSelectionAsync(_sourceWindow, ResultText.Text);
        Close();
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
            _capture.RestoreClipboard();
        }
    }
}