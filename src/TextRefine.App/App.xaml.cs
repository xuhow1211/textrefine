using System.Windows;

using TextRefine.App.Capture;
using TextRefine.App.Hotkeys;
using TextRefine.App.Services;
using TextRefine.App.Tray;
using TextRefine.App.Ui;
using TextRefine.Core.Conversion;
using TextRefine.Core.Models;
using TextRefine.Core.Services;

using MessageBox = System.Windows.MessageBox;

namespace TextRefine.App;

/// <summary>主程式進入點：載入設定、註冊熱鍵、常駐系統匣並串接擷取與轉換流程。主視窗全程隱藏。</summary>
public partial class App : System.Windows.Application
{
    private readonly ISettingsService _settingsService = new SettingsService();
    private readonly CaptureService _capture = new();
    private readonly FocusRestorer _focusRestorer = new();

    private AppConfig _settings = new();
    private HotkeyManager? _hotkeyManager;
    private TrayIconService? _tray;
    private ResultWindow? _resultWindow;
    private bool _busy;

    /// <summary>啟動：載入設定、註冊熱鍵、建立系統匣並顯示啟動氣泡。不顯示任何主視窗。</summary>
    /// <param name="e">啟動事件參數。</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _settings = _settingsService.Load();

        _hotkeyManager = new HotkeyManager();
        _hotkeyManager.HotkeyPressed += OnHotkeyPressed;
        var failures = _hotkeyManager.ReRegister(_settings);
        if (failures.Count > 0)
        {
            MessageBox.Show(
                $"熱鍵註冊失敗：{string.Join("、", failures.Select(ResultWindow.GetModeTitle))}。\n" +
                "可能是被其他程式占用，請在設定中更換。",
                "TextRefine",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        _tray = new TrayIconService();
        _tray.OpenSettings += OnOpenSettings;
        _tray.ExitRequested += OnExitRequested;
        _tray.HotkeyStatusProvider = DescribeHotkeyStatus;
        _tray.ShowBubble("TextRefine 已啟動");
    }

    /// <summary>結束系統匣圖示與熱鍵註冊。</summary>
    /// <param name="e">結束事件參數。</param>
    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _tray = null;
        _hotkeyManager?.Dispose();
        _hotkeyManager = null;
        base.OnExit(e);
    }

    /// <summary>開啟設定視窗；儲存後由 Saved 事件回呼重新註冊熱鍵。</summary>
    private void OnOpenSettings()
    {
        var settingsWindow = new SettingsWindow(_settingsService, _settings);
        settingsWindow.Saved += OnSettingsSaved;
        settingsWindow.ShowDialog();
    }

    /// <summary>設定儲存後更新設定、重新註冊熱鍵，失敗時警告。</summary>
    /// <param name="config">新設定。</param>
    private void OnSettingsSaved(AppConfig config)
    {
        _settings = config;
        var failures = _hotkeyManager?.ReRegister(config) ?? new List<ConversionMode>();
        if (failures.Count > 0)
        {
            MessageBox.Show(
                $"熱鍵註冊失敗：{string.Join("、", failures.Select(ResultWindow.GetModeTitle))}。\n" +
                "可能是被其他程式占用，請在設定中更換。",
                "TextRefine",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    /// <summary>結束程式：停止 WPF 訊息迴圈（OnExit 會清理系統匣與熱鍵）。</summary>
    private void OnExitRequested() => Shutdown();

    /// <summary>組出三個模式目前熱鍵註冊狀態的說明文字（供系統匣「測試熱鍵」顯示）。</summary>
    /// <returns>顯示用文字。</returns>
    private string DescribeHotkeyStatus()
    {
        var manager = _hotkeyManager;
        if (manager is null)
        {
            return "熱鍵尚未初始化。";
        }

        return string.Join(
            "\n",
            new[] { ConversionMode.ToEnglish, ConversionMode.ToChinese, ConversionMode.Polish }.Select(
                mode => $"{ResultWindow.GetModeTitle(mode)}：{manager.TryGetRegisteredHotkey(mode) ?? "未註冊"}"));
    }

    /// <summary>熱鍵觸發：擷取選取文字、呼叫 Anthropic API、以彈窗顯示結果。</summary>
    /// <param name="mode">轉換模式。</param>
    private async void OnHotkeyPressed(ConversionMode mode)
    {
        if (_busy || (_resultWindow is not null && _resultWindow.IsLoaded))
        {
            return;
        }

        _busy = true;
        try
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")))
            {
                MessageBox.Show(
                    "尚未設定 API 金鑰。\n請以帳密工具注入環境變數 ANTHROPIC_API_KEY 後重新啟動本程式。",
                    "TextRefine",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            // 擷取需 STA（主執行緒）執行；最長等待 500ms。
            var text = _capture.CaptureSelection();
            if (string.IsNullOrEmpty(text))
            {
                _capture.RestoreClipboard();
                MessageBox.Show("未擷取到選取文字。", "TextRefine", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var request = new ConversionRequest(mode, text);
            var window = new ResultWindow(request, text, _capture, _focusRestorer, _capture.ForegroundWindow);
            _resultWindow = window;
            window.Closed += (_, _) => _resultWindow = null;
            window.PositionNearCursor();
            window.Show();

            using var client = new AnthropicClient(_settings);
            var result = await client.ConvertAsync(request);
            window.ShowResult(result);
        }
        catch (Exception ex)
        {
            // async void 的例外會直接讓常駐程式閃退，任何逃逸例外一律轉為提示。
            MessageBox.Show($"轉換流程失敗：{ex.Message}", "TextRefine", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _busy = false;
        }
    }
}