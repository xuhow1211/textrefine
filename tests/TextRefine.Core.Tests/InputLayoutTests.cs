using System.Runtime.InteropServices;

using TextRefine.App.Capture;

namespace TextRefine.Core.Tests;

/// <summary>P/Invoke INPUT 結構版面測試：SendInput 以 cbSize 校驗結構大小，不符時整批拒收並回傳 0。</summary>
public sealed class InputLayoutTests
{
    /// <summary>INPUT 結構大小須與 win32 完全一致：x64 上 sizeof(INPUT) 為 40 bytes（type 4 + padding 4 + 聯合體最大成員 MOUSEINPUT 於偏移 8 起算 32 bytes）。</summary>
    [Fact]
    public void InputSizeMatchesWin32()
    {
        Assert.Equal(40, Marshal.SizeOf(typeof(CaptureService.NativeMethods.Input)));
    }

    /// <summary>KEYBDINPUT 在 x64 上的原生大小為 24 bytes（2+2+4+4+ 對齊填充 4 + 指標 8）。</summary>
    [Fact]
    public void KeyboardInputSizeMatchesWin32()
    {
        Assert.Equal(24, Marshal.SizeOf(typeof(CaptureService.NativeMethods.KeyboardInput)));
    }

    /// <summary>MOUSEINPUT 在 x64 上的原生大小為 32 bytes（聯合體最大成員，決定 INPUT 的整體大小）。</summary>
    [Fact]
    public void MouseInputSizeMatchesWin32()
    {
        Assert.Equal(32, Marshal.SizeOf(typeof(CaptureService.NativeMethods.MouseInput)));
    }

    /// <summary>INPUT 聯合體中鍵盤與滑鼠成員位於相同偏移（共用同一段記憶體；偏移 0，INPUT 的 8 bytes 對齊由外層版面補上）。</summary>
    [Fact]
    public void UnionMembersShareSameOffset()
    {
        Assert.Equal(
            Marshal.OffsetOf(typeof(CaptureService.NativeMethods.InputUnion), nameof(CaptureService.NativeMethods.InputUnion.Keyboard)),
            Marshal.OffsetOf(typeof(CaptureService.NativeMethods.InputUnion), nameof(CaptureService.NativeMethods.InputUnion.Mouse)));
    }
}