param([string]$Mode)

$ErrorActionPreference = "Stop"
$tf = "$env:TEMP\tr_text.txt"
Set-Content -Path $tf -Value "Quick brown fox jumps over the lazy dog number 42" -Encoding UTF8

Add-Type -AssemblyName System.Windows.Forms
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class Win32 {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
'@

function Activate-Notepad {
    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep -Milliseconds 200
        $np = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -match "tr_text" }
        if ($np) {
            [Win32]::ShowWindow($np[0].MainWindowHandle, 9) | Out-Null
            [Win32]::SetForegroundWindow($np[0].MainWindowHandle) | Out-Null
            Start-Sleep -Milliseconds 300
            return $true
        }
    }
    return $false
}

function Get-Clip {
    Start-Sleep -Milliseconds 150
    try { return (Get-Clipboard -Raw) } catch { return "<clipboard-read-error>" }
}

if ($Mode -eq "A") {
    # 純 SendKeys 機制測試：全選 + 複製，不看 TextRefine
    $ok = Activate-Notepad
    if (-not $ok) { Write-Output "TESTA_ACTIVATE=FAIL"; exit 1 }
    [System.Windows.Forms.SendKeys]::SendWait("^a")
    Start-Sleep -Milliseconds 200
    [System.Windows.Forms.SendKeys]::SendWait("^c")
    $clip = Get-Clip
    Write-Output "TESTA_CLIP=[$($clip.Substring(0, [Math]::Min(40, $clip.Length)))]"
}
elseif ($Mode -eq "B") {
    # 整條管線測試：已先啟動 TextRefine（假金鑰），熱鍵觸發後檢查剪貼簿
    Set-Clipboard -Value "MARKER_BACKUP_XYZ"
    Start-Process "$env:SystemRoot\System32\notepad.exe" -ArgumentList $tf | Out-Null
    $ok = Activate-Notepad
    if (-not $ok) { Write-Output "TESTB_ACTIVATE=FAIL"; exit 1 }
    [System.Windows.Forms.SendKeys]::SendWait("^a")
    Start-Sleep -Milliseconds 200
    [System.Windows.Forms.SendKeys]::SendWait("^%1")
    Start-Sleep -Milliseconds 400
    $c1 = Get-Clip
    Start-Sleep -Milliseconds 800
    $c2 = Get-Clip
    if ($null -eq $c1) { $c1 = "<EMPTY>" }
    if ($null -eq $c2) { $c2 = "<EMPTY>" }
    $c1 = $c1.Trim()
    $c2 = $c2.Trim()
    if ($c1.Length -eq 0) { $c1 = "<EMPTY>" }
    if ($c2.Length -eq 0) { $c2 = "<EMPTY>" }
    Write-Output "TESTB_T1=[$($c1.Substring(0, [Math]::Min(30, $c1.Length)))]"
    Write-Output "TESTB_T2=[$($c2.Substring(0, [Math]::Min(30, $c2.Length)))]"
}
