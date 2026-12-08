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
    private static class NativeMethods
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

        /// <summary>INPUT 結構（鍵盤事件用）。</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct Input
        {
            /// <summary>事件類型（INPUT_KEYBOARD = 1）。</summary>
            public uint Type;
            /// <summary>鍵盤事件資料。</summary>
            public KeyboardInput Keyboard;
        }

        /// <summary>KEYBDINPUT 結構。</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct KeyboardInput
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

        /// <summary>以 SendInput 模擬「修飾鍵 + 主鍵」的按下與放開。</summary>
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
            _ = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input)));
        }

        /// <summary>建立單一鍵盤事件輸入。</summary>
        /// <param name="vk">虛擬鍵碼。</param>
        /// <param name="flags">事件旗標。</param>
        /// <returns>INPUT 結構。</returns>
        private static Input CreateKeyInput(ushort vk, uint flags) => new()
        {
            Type = 1,
            Keyboard = new KeyboardInput
            {
                Vk = vk,
                Flags = flags,
            },
        };
    }
}