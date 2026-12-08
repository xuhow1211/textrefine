using System.Runtime.InteropServices;
using System.Windows;

using Clipboard = System.Windows.Clipboard;

namespace TextRefine.App.Capture;

/// <summary>焦點還原服務：切回原前景視窗並以 Ctrl+V 貼上結果。</summary>
public sealed class FocusRestorer
{
    /// <summary>切換視窗焦點後、送出 Ctrl+V 前的等待時間。</summary>
    private static readonly TimeSpan PasteDelay = TimeSpan.FromMilliseconds(80);

    /// <summary>以新文字取代目標視窗目前的選取範圍。必須由 UI（STA）執行緒呼叫。</summary>
    /// <remarks>
    /// 限制：剪貼簿寫入與鍵盤模擬都需要 STA 執行緒，且 await 須在 WPF Dispatcher
    /// 上續行（ConfigureAwait(true)），因此不能從背景執行緒呼叫。此方法會短暫占用
    /// 剪貼簿（寫入新文字），原剪貼簿內容由呼叫端延遲後還原。
    /// </remarks>
    /// <param name="targetWindow">擷取時記下的原前景視窗控制代碼。</param>
    /// <param name="newText">要貼回的新文字。</param>
    /// <returns>是否成功送出貼上鍵（目標視窗仍存在且成功切回前景）。</returns>
    public async Task<bool> ReplaceSelectionAsync(IntPtr targetWindow, string newText)
    {
        // 目標視窗已關閉或失效時不貼上，避免結果被貼到意外的視窗。
        if (!NativeMethods.IsWindow(targetWindow))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(newText))
        {
            Clipboard.SetText(newText);
        }

        // 切不回前景時同樣不送出貼上鍵；呼叫端據此提示使用者改用複製。
        if (!BringToFront(targetWindow))
        {
            return false;
        }

        await Task.Delay(PasteDelay).ConfigureAwait(true);
        NativeMethods.SendKeyCombination(NativeMethods.VkControl, NativeMethods.VkV);
        return true;
    }

    /// <summary>把指定視窗切回前景（必要時還原最小化視窗，並以 AttachThreadInput 輔助切換）。</summary>
    /// <param name="targetWindow">目標視窗控制代碼。</param>
    /// <returns>SetForegroundWindow 是否成功。</returns>
    private static bool BringToFront(IntPtr targetWindow)
    {
        if (NativeMethods.IsIconic(targetWindow))
        {
            NativeMethods.ShowWindow(targetWindow, NativeMethods.SwRestore);
        }

        var currentThreadId = NativeMethods.GetCurrentThreadId();
        var targetThreadId = NativeMethods.GetWindowThreadProcessId(targetWindow, out _);
        var attached = currentThreadId != targetThreadId && NativeMethods.AttachThreadInput(currentThreadId, targetThreadId, true);
        try
        {
            return NativeMethods.SetForegroundWindow(targetWindow);
        }
        finally
        {
            if (attached)
            {
                NativeMethods.AttachThreadInput(currentThreadId, targetThreadId, false);
            }
        }
    }

    /// <summary>user32 與 kernel32 有關前景切換、視窗狀態、鍵盤模擬的 P/Invoke。</summary>
    /// <remarks>宣告為 internal 供單元測試（InternalsVisibleTo）驗證 INPUT 結構的版面大小。</remarks>
    internal static class NativeMethods
    {
        /// <summary>Ctrl 虛擬鍵碼。</summary>
        public const ushort VkControl = 0x11;

        /// <summary>V 鍵的虛擬鍵碼。</summary>
        public const ushort VkV = 0x56;

        /// <summary>ShowWindow 的 SW_RESTORE 值。</summary>
        public const int SwRestore = 9;

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int cmdShow);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool AttachThreadInput(uint attachThreadId, uint toThreadId, bool attach);

        [DllImport("user32.dll")]
        private static extern uint SendInput(uint inputCount, Input[] inputs, int inputSize);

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

        /// <summary>以 SendInput 模擬「修飾鍵 + 主鍵」的按下與放開。</summary>
        /// <remarks>
        /// SendInput 的回傳值為實際成功注入的事件數；為 0 時通常是 cbSize 與 win32 的 sizeof(INPUT)
        /// 不符而整批被拒收，少於輸入數則代表部分事件被系統或目標程式攔截。此處不拋例外，
        /// 成效由呼叫端對目標視窗的後續觀察判斷。
        /// </remarks>
        /// <param name="modifierVk">修飾鍵虛擬鍵碼。</param>
        /// <param name="keyVk">主鍵虛擬鍵碼。</param>
        public static void SendKeyCombination(ushort modifierVk, ushort keyVk)
        {
            const uint keyUp = 0x0002;
            var inputs = new Input[]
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

        /// <summary>建立單一鍵盤事件輸入。</summary>
        /// <param name="vk">虛擬鍵碼。</param>
        /// <param name="flags">事件旗標。</param>
        /// <returns>INPUT 結構。</returns>
        private static Input CreateKeyInput(ushort vk, uint flags) => new()
        {
            Type = 1,
            U = new InputUnion
            {
                Keyboard = new KeyboardInput
                {
                    Vk = vk,
                    Flags = flags,
                },
            },
        };
    }
}