$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Windows.Forms
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class Inj {
    [StructLayout(LayoutKind.Sequential)]
    public struct KBD { public ushort Vk; public ushort Scan; public uint Flags; public uint Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT { public uint Type; public KBD K; }
    [DllImport("user32.dll")] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint vk, uint type);
    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int cmd);
}
'@

function Activate-Notepad {
    for ($i = 0; $i -lt 20; $i++) {
        $np = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -match "tr_text" }
        if ($np) {
            [Inj]::ShowWindow($np[0].MainWindowHandle, 9) | Out-Null
            [Inj]::SetForegroundWindow($np[0].MainWindowHandle) | Out-Null
            Start-Sleep -Milliseconds 300
            return $true
        }
        Start-Sleep -Milliseconds 200
    }
    return $false
}

function Send-Batch {
    param([int]$Modifier, [int]$Key)
    $keyup = [uint32]2
    $mk = { param($vk, $fl) $i = New-Object Inj+INPUT; $i.Type = 1; $i.K.Vk = [uint16]$vk; $i.K.Scan = [Inj]::MapVirtualKey([uint16]$vk, 0); $i.K.Flags = [uint32]$fl; $i }
    $inputs = @(
        & $mk $Modifier 0
        & $mk $Key 0
        & $mk $Key $keyup
        & $mk $Modifier $keyup
    )
    $arr = [Inj+INPUT[]]$inputs
    $r = [Inj]::SendInput([uint32]$arr.Length, $arr, [System.Runtime.InteropServices.Marshal]::SizeOf([type][Inj+INPUT]))
    Write-Output "SENDINPUT_RETURN=$r"
}

if (-not (Activate-Notepad)) {
    Start-Process "$env:SystemRoot\System32\notepad.exe" -ArgumentList "$env:TEMP\tr_text.txt" | Out-Null
    if (-not (Activate-Notepad)) { Write-Output "ACTIVATE=FAIL"; exit 1 }
}

Set-Clipboard -Value "SEED_MARKER"
# 全選（用 SendKeys，與測試 A 相同）
[System.Windows.Forms.SendKeys]::SendWait("^a")
Start-Sleep -Milliseconds 200
# 用與 CaptureService 完全相同的「單批 SendInput 四事件」送 Ctrl+C
Send-Batch -Modifier 0x11 -Key 0x43

for ($i = 0; $i -lt 8; $i++) {
    Start-Sleep -Milliseconds 150
    $c = Get-Clipboard -Raw
    if ($null -ne $c -and $c -ne "SEED_MARKER") {
        Write-Output "BATCH_OK=[$($c.Substring(0, [Math]::Min(30, $c.Length)))]"
        exit 0
    }
}
Write-Output "BATCH_FAIL="
