using System.Runtime.InteropServices;
using System.Windows;

using Clipboard = System.Windows.Clipboard;
using DataFormats = System.Windows.DataFormats;
using DataObject = System.Windows.DataObject;
using IDataObject = System.Windows.IDataObject;

namespace TextRefine.App.Capture;

/// <summary>選取文字擷取服務：記錄前景視窗、備份剪貼簿、模擬 Ctrl+C 取得反白文字，並可還原剪貼簿。</summary>
public sealed class CaptureService
{
    /// <summary>等待剪貼簿出現文字的時間上限（單次嘗試）。</summary>
    private static readonly TimeSpan CaptureTimeout = TimeSpan.FromMilliseconds(500);

    /// <summary>每次輪詢剪貼簿的間隔。</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(25);

    /// <summary>擷取重試次數上限（部分應用程式渲染延遲或第一次注入被吃掉，再送一次 Ctrl+C 補救）。</summary>
    private const int CaptureAttempts = 2;

    /// <summary>等待使用者放開所有修飾鍵的時間上限；超過就照常繼續，避免卡死擷取流程。</summary>
    private static readonly TimeSpan ModifierReleaseTimeout = TimeSpan.FromMilliseconds(800);

    /// <summary>輪詢修飾鍵狀態的間隔（GetAsyncKeyState 為即時查詢，短間隔即可）。</summary>
    private static readonly TimeSpan ModifierPollInterval = TimeSpan.FromMilliseconds(15);

    /// <summary>虛擬鍵碼：Ctrl。</summary>
    private const ushort VkControl = 0x11;

    /// <summary>虛擬鍵碼：Alt。</summary>
    private const ushort VkMenu = 0x12;

    /// <summary>虛擬鍵碼：Shift。</summary>
    private const ushort VkShift = 0x10;

    /// <summary>虛擬鍵碼：左 Windows 鍵。</summary>
    private const ushort VkLwin = 0x5B;

    /// <summary>虛擬鍵碼：右 Windows 鍵。</summary>
    private const ushort VkRwin = 0x5C;

    /// <summary>虛擬鍵碼：C（模擬 Ctrl+C 用）。</summary>
    private const ushort VkC = 0x43;

    /// <summary>擷取前備份的剪貼簿完整資料物件（含文字與非文字格式）；備份取得失敗時為 null。</summary>
    private System.Windows.IDataObject? _backupData;

    /// <summary>取得擷取時的前景視窗控制代碼（供 FocusRestorer 切回）。</summary>
    public IntPtr ForegroundWindow { get; private set; }

    /// <summary>擷取反白文字。必須在 STA（WPF 主執行緒）執行緒呼叫。</summary>
    /// <remarks>擷取過程會暫時占用剪貼簿；需要時以 <see cref="RestoreClipboard"/> 還原原內容。</remarks>
    /// <returns>選取的文字；擷取不到（例如沒有選取範圍）時為 null。</returns>
    public string? CaptureSelection()
    {
        ForegroundWindow = NativeMethods.GetWindow();

        BackupClipboardData();

        // WM_HOTKEY 在使用者按住組合鍵的瞬間就會觸發，實體修飾鍵尚未放開；
        // 此時立刻注入 Ctrl+C 會與實體鍵混疊（例如收到 Alt+C），複製不成立，須先等使用者放手。
        WaitForModifiersReleased();

        for (int attempt = 0; attempt < CaptureAttempts; attempt++)
        {
            // 重試前再清空一次剪貼簿，避免上一次失敗後殘留的內容被誤判為本次擷取成功。
            NativeMethods.ClipboardClear();
            SendCopyShortcut();

            var text = WaitForClipboardText(CaptureTimeout);
            if (text is not null)
            {
                return text;
            }
        }

        return null;
    }

    /// <summary>
    /// 等待使用者放開所有修飾鍵（Ctrl、Alt、Shift、左右 Windows 鍵）。
    /// WM_HOTKEY 在使用者按下組合鍵的瞬間觸發，若此時立刻送出注入的 Ctrl+C，
    /// 仍被按住的實體修飾鍵會與注入鍵混疊（目標程式實際收到的是 Alt+C 等組合），複製不會成立。
    /// 最多等待 800ms，逾時照常繼續，避免使用者久按不放時卡死擷取流程。
    /// </summary>
    private void WaitForModifiersReleased()
    {
        var deadline = DateTime.UtcNow + ModifierReleaseTimeout;
        while (DateTime.UtcNow < deadline
            && !IsModifierSetReleased(
                NativeMethods.GetKeyDownState(VkControl),
                NativeMethods.GetKeyDownState(VkMenu),
                NativeMethods.GetKeyDownState(VkShift),
                NativeMethods.GetKeyDownState(VkLwin),
                NativeMethods.GetKeyDownState(VkRwin)))
        {
            Thread.Sleep(ModifierPollInterval);
        }
    }

    /// <summary>判斷全部修飾鍵的按鍵狀態是否皆為釋放（抽出純邏輯供單元測試驗證）。</summary>
    /// <param name="control">GetAsyncKeyState 對 VK_CONTROL 的回傳值。</param>
    /// <param name="menu">GetAsyncKeyState 對 VK_MENU 的回傳值。</param>
    /// <param name="shift">GetAsyncKeyState 對 VK_SHIFT 的回傳值。</param>
    /// <param name="lwin">GetAsyncKeyState 對 VK_LWIN 的回傳值。</param>
    /// <param name="rwin">GetAsyncKeyState 對 VK_RWIN 的回傳值。</param>
    /// <returns>全部修飾鍵皆為放開狀態時為 true。</returns>
    internal static bool IsModifierSetReleased(short control, short menu, short shift, short lwin, short rwin)
        => IsKeyReleased(control)
            && IsKeyReleased(menu)
            && IsKeyReleased(shift)
            && IsKeyReleased(lwin)
            && IsKeyReleased(rwin);

    /// <summary>GetAsyncKeyState 回傳值的最高位元為 1 表示該鍵目前正被按住；抽出成方法供單元測試驗證。</summary>
    /// <param name="state">GetAsyncKeyState 的回傳值。</param>
    /// <returns>該鍵為放開狀態（最高位元為 0）時為 true。</returns>
    internal static bool IsKeyReleased(short state) => (state & 0x8000) == 0;

    /// <summary>輪詢等待剪貼簿出現文字；逾時仍取不到則為 null。必須在 STA 執行緒呼叫。</summary>
    /// <param name="timeout">等待上限。</param>
    /// <returns>取得的文字；逾時或內容為空時為 null。</returns>
    private static string? WaitForClipboardText(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            Thread.Sleep(PollInterval);
            if (Clipboard.ContainsText())
            {
                var text = Clipboard.GetText();
                if (!string.IsNullOrEmpty(text))
                {
                    return text;
                }
            }
        }

        return null;
    }

    /// <summary>還原擷取前備份的剪貼簿內容（含文字與非文字格式）。必須在 STA 執行緒呼叫。</summary>
    public void RestoreClipboard()
    {
        if (_backupData is not null)
        {
            Clipboard.SetDataObject(_backupData, true);
            return;
        }

        Clipboard.Clear();
    }

    /// <summary>
    /// 備份目前剪貼簿的整份內容：列舉來源的所有剪貼簿格式，逐格式複製成記憶體快照，
    /// 避免之後擷取或剪貼簿變動使原資料失效。剪貼簿被其他程序占用而取不到時記為無備份。
    /// </summary>
    private void BackupClipboardData()
    {
        try
        {
            var source = Clipboard.GetDataObject();
            _backupData = source is null ? null : CreateSnapshot(source);
        }
        catch (COMException)
        {
            _backupData = null;
        }
    }

    /// <summary>列舉來源資料物件的所有格式，逐格式複製成新的備份物件（抽成方法供單元測試直接驗證保留行為）。</summary>
    /// <param name="source">擷取前剪貼簿的資料物件。</param>
    /// <returns>含全部可取得格式的備份資料物件。</returns>
    internal static DataObject CreateSnapshot(IDataObject source)
    {
        var backup = new DataObject();
        foreach (string format in source.GetFormats())
        {
            CopyFormat(source, backup, format);
        }

        return backup;
    }

    /// <summary>來源資料物件有指定格式時，複製其資料到備份物件；取不到資料的格式（如 delayed rendering）略過。</summary>
    /// <param name="source">擷取前剪貼簿的資料物件。</param>
    /// <param name="backup">要寫入的備份物件。</param>
    /// <param name="format">要複製的剪貼簿格式。</param>
    private static void CopyFormat(IDataObject source, DataObject backup, string format)
    {
        try
        {
            if (source.GetDataPresent(format))
            {
                backup.SetData(format, source.GetData(format));
            }
        }
        catch (COMException)
        {
            // delayed rendering 格式此時可能取不到資料（如來源程式已關閉），失敗就略過該格式。
        }
    }

    /// <summary>以 SendInput 模擬 Ctrl+C（依據目前的鍵盤佈局，Ctrl+C 觸發複製）。</summary>
    private void SendCopyShortcut() => NativeMethods.SendKeyCombination(VkControl, VkC);

    /// <summary>user32 GetForegroundWindow 與剪貼簿、SendInput 相關的 P/Invoke。</summary>
    /// <remarks>宣告為 internal 供單元測試（InternalsVisibleTo）驗證 INPUT 結構的版面大小。</remarks>
    internal static class NativeMethods
    {
        /// <summary>win32 INPUT 結構：聯合體須與原生版面完全一致（x64 上為 40 bytes），SendInput 以 cbSize 校驗。</summary>
        [StructLayout(LayoutKind.Sequential)]
        internal struct Input
        {
            /// <summary>事件類型（INPUT_KEYBOARD = 1）。</summary>
            public uint Type;

            /// <summary>聯合本體（滑鼠與鍵盤事件共用）。</summary>
            public InputUnion U;
        }

        /// <summary>win32 INPUT 聯合本體：滑鼠與鍵盤事件資料共用同一段記憶體。</summary>
        /// <remarks>以 LayoutKind.Explicit 模擬 C 聯合；成員偏移 0，INPUT 的 8 bytes 對齊由整體版面自動補上。</remarks>
        [StructLayout(LayoutKind.Explicit)]
        internal struct InputUnion
        {
            /// <summary>鍵盤事件資料（KEYBDINPUT）。</summary>
            [FieldOffset(0)]
            public KeyboardInput Keyboard;

            /// <summary>滑鼠事件資料（MOUSEINPUT）。</summary>
            [FieldOffset(0)]
            public MouseInput Mouse;
        }

        /// <summary>win32 KEYBDINPUT 結構（x64 上為 24 bytes）。</summary>
        [StructLayout(LayoutKind.Sequential)]
        internal struct KeyboardInput
        {
            /// <summary>虛擬鍵碼。</summary>
            public ushort Vk;
            /// <summary>掃描碼。</summary>
            public ushort Scan;
            /// <summary>旗標（按下為 0，放開為 KEYEVENTF_KEYUP = 2）。</summary>
            public uint Flags;
            /// <summary>時間戳（不使用）。</summary>
            public uint Time;
            /// <summary>附加資訊（不使用）。</summary>
            public IntPtr ExtraInfo;
        }

        /// <summary>win32 MOUSEINPUT 結構（x64 上為 32 bytes；決定 INPUT 聯合體的最大成員）。</summary>
        [StructLayout(LayoutKind.Sequential)]
        internal struct MouseInput
        {
            /// <summary>相對或絕對 X 座標（本工具僅模擬鍵盤，不使用）。</summary>
            public int X;
            /// <summary>相對或絕對 Y 座標（本工具僅模擬鍵盤，不使用）。</summary>
            public int Y;
            /// <summary>滾輪或 X 按鍵資料（不使用）。</summary>
            public uint MouseData;
            /// <summary>滑鼠事件旗標（不使用）。</summary>
            public uint Flags;
            /// <summary>時間戳（不使用）。</summary>
            public uint Time;
            /// <summary>附加資訊（不使用）。</summary>
            public IntPtr ExtraInfo;
        }

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint vk, uint mapType);

        [DllImport("user32.dll")]
        private static extern uint SendInput(uint inputCount, Input[] inputs, int inputSize);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool OpenClipboard(IntPtr owner);

        [DllImport("user32.dll")]
        private static extern bool EmptyClipboard();

        [DllImport("user32.dll")]
        private static extern bool CloseClipboard();

        /// <summary>取得目前前景視窗。</summary>
        /// <returns>前景視窗控制代碼。</returns>
        public static IntPtr GetWindow() => GetForegroundWindow();

        /// <summary>查詢指定虛擬鍵目前是否被實體按住（GetAsyncKeyState，高位元為按住）。</summary>
        /// <param name="vk">虛擬鍵碼。</param>
        /// <returns>GetAsyncKeyState 的原始回傳值。</returns>
        public static short GetKeyDownState(int vk) => GetAsyncKeyState(vk);

        /// <summary>將虛擬鍵碼換成掃描碼（MAPVK_VK_TO_VSC = 0）。</summary>
        /// <param name="vk">虛擬鍵碼。</param>
        /// <returns>對應的掃描碼。</returns>
        public static ushort GetScanCode(ushort vk) => (ushort)MapVirtualKey(vk, 0);

        /// <summary>開啟剪貼簿、清空後關閉（清掉所有格式，避免殘留影響偵測）。</summary>
        public static void ClipboardClear()
        {
            if (OpenClipboard(IntPtr.Zero))
            {
                EmptyClipboard();
                CloseClipboard();
            }
        }

        /// <summary>以 SendInput 模擬「修飾鍵 + 主鍵」的按下與放開。</summary>
        /// <remarks>
        /// SendInput 的回傳值為實際成功注入的事件數；為 0 時通常是 cbSize 與 win32 的 sizeof(INPUT)
        /// 不符而整批被拒收，少於輸入數則代表部分事件被系統或目標程式攔截。此處不拋例外，
        /// 上層由剪貼簿（或貼上結果）自行判斷注入是否生效。
        /// </remarks>
        /// <param name="modifierVk">修飾鍵虛擬鍵碼。</param>
        /// <param name="keyVk">主鍵虛擬鍵碼。</param>
        public static void SendKeyCombination(ushort modifierVk, ushort keyVk)
        {
            const uint keyUp = 0x0002;
            var inputs = new[]
            {
                CreateKeyInput(modifierVk, 0),
                CreateKeyInput(keyVk, 0),
                CreateKeyInput(keyVk, keyUp),
                CreateKeyInput(modifierVk, keyUp),
            };
            uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input)));
            // sent 為 0 或小於輸入數時代表注入失敗（見方法 remarks），此處不拋例外。
            _ = sent != (uint)inputs.Length;
        }

        /// <summary>建立單一鍵盤事件輸入（補掃描碼，提高部分程式對注入鍵的接受度）。</summary>
        /// <param name="vk">虛擬鍵碼。</param>
        /// <param name="flags">事件旗標（按下為 0，放開為 KEYEVENTF_KEYUP = 2）。</param>
        /// <returns>INPUT 結構。</returns>
        private static Input CreateKeyInput(ushort vk, uint flags) => new()
        {
            Type = 1,
            U = new InputUnion
            {
                Keyboard = new KeyboardInput
                {
                    Vk = vk,
                    Scan = GetScanCode(vk),
                    Flags = flags,
                },
            },
        };
    }
}