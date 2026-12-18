param(
    [switch]$Release,
    [switch]$SkipFormat
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$dotnetCmd = (Get-Command dotnet -ErrorAction SilentlyContinue)?.Source
if (-not $dotnetCmd) {
    $fallback = Join-Path $env:ProgramFiles "dotnet\dotnet.exe"
    if (Test-Path $fallback) { $dotnetCmd = $fallback }
    else { throw "dotnet CLI not found on PATH or at $fallback" }
}
Push-Location $root

try {
    Write-Host "==> Restoring with lockfiles..." -ForegroundColor Cyan
    & $dotnetCmd restore 3DWriter.sln --locked-mode
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    $configs = if ($Release) { @("Debug", "Release") } else { @("Debug") }
    foreach ($cfg in $configs) {
        Write-Host "==> Building ($cfg)..." -ForegroundColor Cyan
        & $dotnetCmd build 3DWriter.sln --no-restore --configuration $cfg /p:TreatWarningsAsErrors=true
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

        Write-Host "==> Testing ($cfg)..." -ForegroundColor Cyan
        & $dotnetCmd test 3DWriter.sln --no-build --configuration $cfg --verbosity minimal
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }

    if (-not $SkipFormat) {
        Write-Host "==> Checking formatting..." -ForegroundColor Cyan
        & $dotnetCmd format 3DWriter.sln --no-restore --verify-no-changes
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }

    Write-Host "==> Checking git diff --check..." -ForegroundColor Cyan
    git diff --check HEAD -- . ':(exclude)*.resx'
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    Write-Host "==> All local verification checks passed." -ForegroundColor Green
}
finally {
    Pop-Location
}
