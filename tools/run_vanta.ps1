param(
    [switch]$Build,
    [switch]$Restart
)

$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$src  = "$repo\src"
$bin  = "$src\Vanta\bin\Debug\net10.0-windows7.0"
$dumps = "$repo\export\sixng_dumps"

if ($Build -or $Restart) {
    Stop-Process -Name Vanta -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 300
}

if ($Build) {
    Push-Location -LiteralPath $src
    try {
        dotnet build Vanta\Vanta.csproj
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    } finally {
        Pop-Location
    }
}

$p = Get-Process -Name Vanta -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) {
    $psi = [System.Diagnostics.ProcessStartInfo]::new("$bin\Vanta.exe")
    $psi.WorkingDirectory = $bin
    $psi.UseShellExecute = $false
    $psi.Environment["SIXNG_DUMPS"] = $dumps
    $p = [System.Diagnostics.Process]::Start($psi)
    Start-Sleep -Seconds 6
    $p.Refresh()
}

if ($p.HasExited) {
    Write-Host ("Vanta EXITED code=0x{0:X8}" -f ($p.ExitCode -band 0xFFFFFFFF))
    exit 1
}

Add-Type -AssemblyName System.Windows.Forms
Add-Type -TypeDefinition @"
using System;
using System.Text;
using System.Runtime.InteropServices;

public static class VantaWinHelper
{
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr hAfter, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);

    public static IntPtr FindMainVanta(uint targetPid)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr h, IntPtr l) {
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            if (pid == targetPid && IsWindowVisible(h))
            {
                var title = new StringBuilder(256);
                GetWindowText(h, title, 256);
                if (title.ToString() == "Vanta")
                {
                    found = h;
                    return false;
                }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
"@

$hwnd = [VantaWinHelper]::FindMainVanta([uint32]$p.Id)
$cur = [System.Windows.Forms.Cursor]::Position
$scr = [System.Windows.Forms.Screen]::FromPoint($cur).WorkingArea
Write-Host ("PID={0} MB={1} Hwnd={2} Cursor=({3},{4}) TargetMonitor=({5},{6},{7}x{8})" -f `
    $p.Id, [math]::Round($p.WorkingSet64 / 1MB, 1), $hwnd, $cur.X, $cur.Y, $scr.X, $scr.Y, $scr.Width, $scr.Height)

if ($hwnd -ne [IntPtr]::Zero) {
    $w = [math]::Min(1400, $scr.Width - 40)
    $h = [math]::Min(820, $scr.Height - 40)
    $x = $scr.X + [int](($scr.Width - $w) / 2)
    $y = $scr.Y + [int](($scr.Height - $h) / 2)
    [VantaWinHelper]::ShowWindow($hwnd, 9) | Out-Null
    [VantaWinHelper]::SetWindowPos($hwnd, [IntPtr](-1), $x, $y, $w, $h, 0x0040) | Out-Null
    [VantaWinHelper]::SetWindowPos($hwnd, [IntPtr](-2), $x, $y, $w, $h, 0x0040) | Out-Null
    [VantaWinHelper]::SetForegroundWindow($hwnd) | Out-Null
}
