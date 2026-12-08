using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

using TextRefine.Core.Conversion;
using TextRefine.Core.Models;

namespace TextRefine.App.Hotkeys;

/// <summary>以 Win32 RegisterHotKey 在隱藏視窗上註冊全域熱鍵，並以事件通知轉換模式。</summary>
public sealed class HotkeyManager : IDisposable
{
    /// <summary>WM_HOTKEY 訊息編號。</summary>
    private const int WmHotkey = 0x0312;

    /// <summary>HWND_MESSAGE 父視窗（僅接收訊息的隱藏視窗）。</summary>
    private static readonly IntPtr HwndMessage = new(-3);

    private readonly Dictionary<int, ConversionMode> _modeById = new();
    private readonly Dictionary<ConversionMode, string> _registeredKeys = new();
    private readonly HwndSource _source;

    /// <summary>熱鍵被按下時觸發，附帶對應的轉換模式。</summary>
    public event Action<ConversionMode>? HotkeyPressed;

    /// <summary>建立熱鍵管理者並產生隱藏的訊息視窗。</summary>
    public HotkeyManager()
    {
        var parameters = new HwndSourceParameters("TextRefineHotkeyWindow")
        {
            PositionX = 0,
            PositionY = 0,
            Width = 0,
            Height = 0,
            ParentWindow = HwndMessage,
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    /// <summary>查詢模式目前成功註冊的熱鍵字串（供系統匣「測試熱鍵」顯示）；未註冊時為 null。</summary>
    /// <param name="mode">轉換模式。</param>
    /// <returns>已註冊的熱鍵字串；未註冊為 null。</returns>
    public string? TryGetRegisteredHotkey(ConversionMode mode)
        => _registeredKeys.TryGetValue(mode, out var hotkeyText) ? hotkeyText : null;

    /// <summary>依設定重新註冊三組熱鍵；先解除既有註冊再註冊新鍵，新鍵失敗時以設定前的舊鍵回滾，避免原本可用的熱鍵因此失效。</summary>
    /// <param name="config">應用設定（提供三組熱鍵字串）。</param>
    /// <returns>註冊失敗（衝突或字串無法解析，含回滾後仍失敗）的模式清單。</returns>
    public IReadOnlyList<ConversionMode> ReRegister(AppConfig config)
    {
        // 快照設定前已成功註冊的（模式 -> 熱鍵字串），供新註冊失敗時回滾。
        var previousKeys = _registeredKeys.ToDictionary(entry => entry.Key, entry => entry.Value);

        UnregisterAll();

        var failed = new List<ConversionMode>();
        RegisterMode(ConversionMode.ToEnglish, config.Hotkeys.ToEnglish, IdOf(ConversionMode.ToEnglish), failed);
        RegisterMode(ConversionMode.ToChinese, config.Hotkeys.ToChinese, IdOf(ConversionMode.ToChinese), failed);
        RegisterMode(ConversionMode.Polish, config.Hotkeys.Polish, IdOf(ConversionMode.Polish), failed);

        if (failed.Count > 0)
        {
            // 回滾：對設定前成功註冊過、這次失敗的模式，以舊鍵重新註冊。
            for (var index = failed.Count - 1; index >= 0; index--)
            {
                var mode = failed[index];
                if (!previousKeys.TryGetValue(mode, out var previousText))
                {
                    continue;
                }

                var rollbackFailed = new List<ConversionMode>();
                RegisterMode(mode, previousText, IdOf(mode), rollbackFailed);
                if (rollbackFailed.Count == 0)
                {
                    failed.RemoveAt(index);
                }
            }
        }

        return failed;
    }

    /// <summary>依模式取得 RegisterHotKey 用的識別碼。</summary>
    /// <param name="mode">轉換模式。</param>
    /// <returns>識別碼。</returns>
    private static int IdOf(ConversionMode mode) => mode switch
    {
        ConversionMode.ToEnglish => 1,
        ConversionMode.ToChinese => 2,
        ConversionMode.Polish => 3,
        _ => 4,
    };

    /// <summary>註冊單一模式的熱鍵，失敗時記錄到失敗清單，成功時記錄目前生效的熱鍵字串。</summary>
    /// <param name="mode">轉換模式。</param>
    /// <param name="hotkeyText">熱鍵字串。</param>
    /// <param name="id">RegisterHotKey 用的識別碼。</param>
    /// <param name="failed">失敗模式清單。</param>
    private void RegisterMode(ConversionMode mode, string hotkeyText, int id, List<ConversionMode> failed)
    {
        _modeById.Remove(id);
        _registeredKeys.Remove(mode);
        var binding = HotkeyParser.Parse(hotkeyText);
        if (binding is null)
        {
            failed.Add(mode);
            return;
        }

        var modifiers = ToNativeModifiers(binding.Modifiers);

        var hwnd = _source.Handle;
        if (NativeMethods.RegisterHotKey(hwnd, id, modifiers, binding.VirtualKey))
        {
            _modeById[id] = mode;
            _registeredKeys[mode] = hotkeyText;
        }
        else
        {
            failed.Add(mode);
        }
    }

    /// <summary>解除所有已註冊的熱鍵。</summary>
    private void UnregisterAll()
    {
        var hwnd = _source.Handle;
        foreach (var id in _modeById.Keys.ToList())
        {
            NativeMethods.UnregisterHotKey(hwnd, id);
        }

        _modeById.Clear();
        _registeredKeys.Clear();
    }

    /// <summary>將平台無關的修飾鍵旗標映射為 RegisterHotKey 的 fsModifiers 值。</summary>
    /// <param name="modifiers">修飾鍵旗標。</param>
    /// <returns>fsModifiers 值。</returns>
    private static uint ToNativeModifiers(HotkeyModifiers modifiers)
    {
        var flags = 0u;
        if (modifiers.HasFlag(HotkeyModifiers.Alt))
        {
            flags |= NativeMethods.ModAlt;
        }

        if (modifiers.HasFlag(HotkeyModifiers.Control))
        {
            flags |= NativeMethods.ModControl;
        }

        if (modifiers.HasFlag(HotkeyModifiers.Shift))
        {
            flags |= NativeMethods.ModShift;
        }

        if (modifiers.HasFlag(HotkeyModifiers.Windows))
        {
            flags |= NativeMethods.ModWin;
        }

        return flags;
    }

    /// <summary>訊息視窗的 WndProc：處理 WM_HOTKEY 並觸發事件。</summary>
    /// <param name="hwnd">視窗控制代碼。</param>
    /// <param name="msg">訊息編號。</param>
    /// <param name="wParam">附加資訊（熱鍵識別碼）。</param>
    /// <param name="lParam">附加資訊（修飾鍵與鍵碼）。</param>
    /// <param name="handled">是否已處理。</param>
    /// <returns>回傳值（固定 IntPtr.Zero）。</returns>
    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WmHotkey || HotkeyPressed is null)
        {
            return IntPtr.Zero;
        }

        if (_modeById.TryGetValue(wParam.ToInt32(), out var mode))
        {
            HotkeyPressed(mode);
            handled = true;
        }

        return IntPtr.Zero;
    }

    /// <summary>解除熱鍵並釋放訊息視窗。</summary>
    public void Dispose()
    {
        UnregisterAll();
        _source.Dispose();
    }

    /// <summary>user32 RegisterHotKey／UnregisterHotKey 與相關常數。</summary>
    private static class NativeMethods
    {
        /// <summary>Alt 修飾鍵旗標。</summary>
        public const uint ModAlt = 0x0001;

        /// <summary>Ctrl 修飾鍵旗標。</summary>
        public const uint ModControl = 0x0002;

        /// <summary>Shift 修飾鍵旗標。</summary>
        public const uint ModShift = 0x0004;

        /// <summary>Win 修飾鍵旗標。</summary>
        public const uint ModWin = 0x0008;

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, int vk);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }
}