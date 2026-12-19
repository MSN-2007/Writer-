param(
  [Parameter(Mandatory=$true)][string]$Dark,
  [Parameter(Mandatory=$true)][string]$Out
)

$settingsPath = "C:/work/writter/3DWriter/3DWriter.Avalonia/bin/Debug/net8.0/app_settings.json"
$json = Get-Content -LiteralPath $settingsPath -Raw | ConvertFrom-Json
$dark = ($Dark -eq "1" -or $Dark -eq "true" -or $Dark -eq "True")
if ($json.PSObject.Properties.Name -contains "DarkTheme") {
  $json.DarkTheme = $dark
} else {
  $json | Add-Member -NotePropertyName DarkTheme -NotePropertyValue $dark
}
$json | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $settingsPath -Encoding UTF8

Get-Process | Where-Object { $_.Path -like "*3DWriter.Avalonia.dll*" } | ForEach-Object { Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue }
Start-Sleep -Seconds 1

$dotnet = "C:/Program Files/dotnet/dotnet.exe"
$exe = "C:/work/writter/3DWriter/3DWriter.Avalonia/bin/Debug/net8.0/3DWriter.Avalonia.dll"
$work = "C:/work/writter/3DWriter/3DWriter.Avalonia/bin/Debug/net8.0"

Add-Type @"
using System;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;
public class Win {
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc lpEnumFunc, IntPtr lParam);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
  public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
  public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
  public static string FindTitle(string fragment) {
    string found = "";
    EnumWindows((h,l) => {
      var sb = new StringBuilder(512);
      if (GetWindowText(h, sb, 512) > 0 && sb.ToString().IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0) {
        found = sb.ToString();
        return false;
      }
      return true;
    }, IntPtr.Zero);
    return found;
  }
  public static bool GetRect(IntPtr hWnd, out RECT rect) => GetWindowRect(hWnd, out rect);
}
"@

$p = Start-Process $dotnet -ArgumentList "`"$exe`"" -WorkingDirectory $work -PassThru
Start-Sleep -Seconds 7

$title = $null
$handle = [IntPtr]::Zero
# Re-enumerate with handle by using a small helper through Get-Process? Use Win32 again with output handle.
Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public class Win2 {
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc lpEnumFunc, IntPtr lParam);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
  public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
  public static IntPtr Find(string fragment) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((h,l) => {
      var sb = new StringBuilder(512);
      if (GetWindowText(h, sb, 512) > 0 && sb.ToString().IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0) { found = h; return false; }
      return true;
    }, IntPtr.Zero);
    return found;
  }
}
"@
$handle = [Win2]::Find("3DWriter (GRBL Pen Plotter)")
if ($handle -eq [IntPtr]::Zero) {
  Write-Output "WINDOW NOT FOUND"
  $p.Kill()
  exit 1
}

[Win]::ShowWindow($handle, 9) | Out-Null
[Win]::SetForegroundWindow($handle) | Out-Null
Start-Sleep -Milliseconds 800

$rect = New-Object Win+RECT
[Win]::GetRect($handle, [ref]$rect) | Out-Null
$w = $rect.Right - $rect.Left
$h = $rect.Bottom - $rect.Top
$bitmap = New-Object System.Drawing.Bitmap($w, $h)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.CopyFromScreen($rect.Left, $rect.Top, 0, 0, (New-Object System.Drawing.Size($w, $h)))
$graphics.Dispose()
$bitmap.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$bitmap.Dispose()

Write-Output "CAPTURED $Out ($w x $h) title=[$title]"
$p.Kill()
$p.WaitForExit(2000)