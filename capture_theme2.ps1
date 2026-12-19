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

Add-Type -ReferencedAssemblies 'System.Drawing.Common' -TypeDefinition @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public class Win3 {
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc lpEnumFunc, IntPtr lParam);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
  [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
  [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
  [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hDC);
  [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleBitmap(IntPtr hDC, int w, int h);
  [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hDC, IntPtr obj);
  [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
  [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hDC);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint fw);
  public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
  public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
  public static void Enumerate() {
    EnumWindows((h,l) => {
      var sb = new StringBuilder(512);
      int n = GetWindowText(h, sb, 512);
      if (n > 0) System.Console.WriteLine("WIN: [" + sb.ToString() + "] handle=" + h);
      return true;
    }, IntPtr.Zero);
  }
  public static IntPtr Find(string fragment) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((h,l) => {
      var sb = new StringBuilder(512);
      if (GetWindowText(h, sb, 512) > 0 && sb.ToString().IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0) { found = h; return false; }
      return true;
    }, IntPtr.Zero);
    return found;
  }
  public static bool Capture(IntPtr hWnd, string outPath) {
    if (!GetWindowRect(hWnd, out RECT rect)) return false;
    int w = rect.Right - rect.Left;
    int h = rect.Bottom - rect.Top;
    if (w <= 0 || h <= 0) return false;
    IntPtr screenDC = GetDC(IntPtr.Zero);
    IntPtr memDC = CreateCompatibleDC(screenDC);
    IntPtr bitmap = CreateCompatibleBitmap(screenDC, w, h);
    IntPtr old = SelectObject(memDC, bitmap);
    bool ok = PrintWindow(hWnd, memDC, 2);
    SelectObject(memDC, old);
    if (ok) {
      using var bmp = System.Drawing.Image.FromHbitmap(bitmap);
      bmp.Save(outPath, System.Drawing.Imaging.ImageFormat.Png);
    }
    DeleteObject(bitmap);
    DeleteDC(memDC);
    ReleaseDC(IntPtr.Zero, screenDC);
    return ok;
  }
}
"@

$p = Start-Process $dotnet -ArgumentList "`"$exe`"" -WorkingDirectory $work -PassThru
Start-Sleep -Seconds 8
[Win3]::Enumerate()
$handle = [Win3]::Find("3DWriter (GRBL Pen Plotter)")
if ($handle -eq [IntPtr]::Zero) {
  Write-Output "WINDOW NOT FOUND"
  $p.Kill()
  exit 1
}
[Win3]::ShowWindow($handle, 9) | Out-Null
[Win3]::SetForegroundWindow($handle) | Out-Null
Start-Sleep -Milliseconds 1000
$ok = [Win3]::Capture($handle, $Out)
Write-Output "CAPTURE_OK=$ok path=$Out"
$p.Kill()
$p.WaitForExit(2000)
if (-not $ok) { exit 2 }