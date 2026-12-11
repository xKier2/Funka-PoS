# Starts a DEBUG build of Funka at one screen, captures the window's client area (411x823), then closes it.
# Usage: powershell -File capture.ps1 -Exe <path\Funka.exe> -Screen "confirm:cash" -Out <file.png> [-Db <file.db3>] [-Wait 6]
param([string]$Exe, [string]$Screen = "home", [string]$Out, [string]$Db = "", [int]$Wait = 6)
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class W {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}
"@
[W]::SetProcessDPIAware() | Out-Null
if ($Db -eq "") { $Db = Join-Path $env:TEMP ("funka_cmp_" + [guid]::NewGuid().ToString("N") + ".db3") }
$env:FUNKA_SCREEN = $Screen; $env:FUNKA_DB = $Db
$p = Start-Process $Exe -PassThru
$h = [IntPtr]::Zero
for ($i = 0; $i -lt 40 -and $h -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 500; $p.Refresh(); $h = $p.MainWindowHandle }
Start-Sleep -Seconds $Wait
$wr = New-Object W+RECT; [W]::GetWindowRect($h, [ref]$wr) | Out-Null
$cr = New-Object W+RECT; [W]::GetClientRect($h, [ref]$cr) | Out-Null
$pt = New-Object W+POINT; [W]::ClientToScreen($h, [ref]$pt) | Out-Null
$bmp = New-Object System.Drawing.Bitmap ($wr.R - $wr.L), ($wr.B - $wr.T)
$g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc()
[W]::PrintWindow($h, $dc, 2) | Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
$client = $bmp.Clone((New-Object System.Drawing.Rectangle ($pt.X - $wr.L), ($pt.Y - $wr.T), $cr.R, $cr.B), $bmp.PixelFormat)
$client.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
Stop-Process -Id $p.Id -Force
Remove-Item "$Db*" -ErrorAction SilentlyContinue
"saved $Out ($($cr.R)x$($cr.B))"
