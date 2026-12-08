using System.Windows;

using TextRefine.App.Services;
using TextRefine.Core.Conversion;
using TextRefine.Core.Models;
using TextRefine.Core.Services;

using MessageBox = System.Windows.MessageBox;

namespace TextRefine.App.Ui;

/// <summary>設定視窗：編輯熱鍵、模型、逾時與開機啟動。</summary>
public partial class SettingsWindow : Window
{
    /// <summary>模型下拉選單的預載選項。</summary>
    private static readonly string[] ModelChoices =
    {
        "claude-sonnet-4-6",
        "claude-opus-4-7",
    };

    private readonly ISettingsService _settingsService;

    /// <summary>設定儲存成功後觸發，附帶新的設定供呼叫端重新註冊熱鍵。</summary>
    public event Action<AppConfig>? Saved;

    /// <summary>建立設定視窗並以目前設定填入欄位。</summary>
    /// <param name="settingsService">設定服務。</param>
    /// <param name="current">目前生效的設定。</param>
    public SettingsWindow(ISettingsService settingsService, AppConfig current)
    {
        InitializeComponent();
        _settingsService = settingsService;

        ToEnglishBox.Text = current.Hotkeys.ToEnglish;
        ToChineseBox.Text = current.Hotkeys.ToChinese;
        PolishBox.Text = current.Hotkeys.Polish;
        ModelBox.ItemsSource = ModelChoices;
        ModelBox.Text = current.Model;
        TimeoutBox.Text = current.TimeoutSeconds.ToString();
        AutoStartBox.IsChecked = AutoStartManager.IsEnabled();
    }

    /// <summary>驗證並儲存設定：熱鍵須可解析且互不重複、模型不可空白、逾時須為正整數。</summary>
    /// <param name="sender">事件來源。</param>
    /// <param name="e">事件參數。</param>
    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var toEnglish = HotkeyParser.Parse(ToEnglishBox.Text);
        var toChinese = HotkeyParser.Parse(ToChineseBox.Text);
        var polish = HotkeyParser.Parse(PolishBox.Text);
        if (toEnglish is null || toChinese is null || polish is null)
        {
            MessageBox.Show(this, "熱鍵格式無效，範例：Ctrl+Alt+1", "TextRefine", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // 以解析結果（修飾鍵與虛擬鍵碼）比較，避免 "Ctrl+Alt+1" 與 "Control+Alt+1" 這類同義寫法繞過重複檢查。
        if (toEnglish == toChinese || toEnglish == polish || toChinese == polish)
        {
            MessageBox.Show(this, "三組熱鍵不可重複，請更換後再儲存。", "TextRefine", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(ModelBox.Text))
        {
            MessageBox.Show(this, "模型名稱不可空白。", "TextRefine", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(TimeoutBox.Text, out var timeoutSeconds) || timeoutSeconds <= 0)
        {
            MessageBox.Show(this, "逾時秒數須為正整數", "TextRefine", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var config = new AppConfig
        {
            Hotkeys = new HotkeySettings
            {
                ToEnglish = ToEnglishBox.Text.Trim(),
                ToChinese = ToChineseBox.Text.Trim(),
                Polish = PolishBox.Text.Trim(),
            },
            Model = ModelBox.Text.Trim(),
            TimeoutSeconds = timeoutSeconds,
        };

        _settingsService.Save(config);
        AutoStartManager.SetEnabled(AutoStartBox.IsChecked == true);
        Saved?.Invoke(config);
        DialogResult = true;
    }

    /// <summary>取消編輯並關閉視窗。</summary>
    /// <param name="sender">事件來源。</param>
    /// <param name="e">事件參數。</param>
    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;
}