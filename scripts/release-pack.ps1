param(
    [string]$PublishPath = "artifacts/portable",
    [string]$OutputPath = "artifacts/3DWriter-local-win-x64.zip"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

function Resolve-FullPath([string]$Path) {
    if ([System.IO.Path]::IsPathRooted($Path)) { return $Path }
    return (Join-Path $root $Path)
}

$PublishPath = Resolve-FullPath $PublishPath
$OutputPath = Resolve-FullPath $OutputPath

foreach ($file in @('3DWriter.exe', '3DWriter.dll', '3DWriter.runtimeconfig.json')) {
    if (-not (Test-Path (Join-Path $PublishPath $file))) {
        throw "Missing publish output: $file"
    }
}

$fonts = Get-ChildItem (Join-Path $PublishPath 'fonts') -Filter *.cmf -ErrorAction Stop
if ($fonts.Count -eq 0) {
    throw "No .cmf font files found under $(Join-Path $PublishPath 'fonts')"
}

$zipDirectory = Split-Path -Parent $OutputPath
if (-not (Test-Path $zipDirectory)) {
    New-Item -ItemType Directory -Path $zipDirectory -Force | Out-Null
}

Compress-Archive -Path (Join-Path $PublishPath '*') -DestinationPath $OutputPath -Force
if (-not (Test-Path $OutputPath)) {
    throw "Zip creation failed: $OutputPath"
}

Write-Host ("Packaged {0} font files into {1} ({2:N1} MB)" -f `
    $fonts.Count, $OutputPath, ((Get-Item $OutputPath).Length / 1MB))