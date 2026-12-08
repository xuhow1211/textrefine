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
    /// <summary>等待剪貼簿出現文字的時間上限。</summary>
    private static readonly TimeSpan CaptureTimeout = TimeSpan.FromMilliseconds(500);

    /// <summary>每次輪詢剪貼簿的間隔。</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(25);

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

        NativeMethods.ClipboardClear();
        SendCopyShortcut();

        var deadline = DateTime.UtcNow + CaptureTimeout;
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
    private void SendCopyShortcut() => NativeMethods.SendKeyCombination(0x11, 0x43);

    /// <summary>user32 GetForegroundWindow 與剪貼簿、SendInput 相關的 P/Invoke。</summary>
    private static class NativeMethods
    {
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

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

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