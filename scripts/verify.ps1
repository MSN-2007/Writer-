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
    $isWin = $env:OS -eq "Windows_NT" -or $IsWindows
    $configs = if ($Release) { @("Debug", "Release") } else { @("Debug") }

    if ($isWin) {
        Write-Host "==> Restoring full solution with lockfiles (Windows)..." -ForegroundColor Cyan
        & $dotnetCmd restore 3DWriter.sln --locked-mode
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

        foreach ($cfg in $configs) {
            Write-Host "==> Building ($cfg)..." -ForegroundColor Cyan
            & $dotnetCmd build 3DWriter.sln --no-restore --configuration $cfg /p:TreatWarningsAsErrors=true
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

            Write-Host "==> Testing ($cfg)..." -ForegroundColor Cyan
            & $dotnetCmd test 3DWriter.sln --no-build --configuration $cfg --verbosity minimal
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        }
    }
    else {
        Write-Host "==> Restoring cross-platform projects with lockfiles (Linux/macOS)..." -ForegroundColor Cyan
        $xplat = @(
            "3DWriter.Core/3DWriter.Core.csproj",
            "3DWriter.Cli/3DWriter.Cli.csproj",
            "3DWriter.Avalonia/3DWriter.Avalonia.csproj",
            "3DWriter.Tests/3DWriter.Tests.csproj"
        )
        foreach ($proj in $xplat) {
            & $dotnetCmd restore $proj --locked-mode
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        }

        foreach ($cfg in $configs) {
            foreach ($proj in $xplat) {
                Write-Host "==> Building $proj ($cfg)..." -ForegroundColor Cyan
                & $dotnetCmd build $proj --no-restore --configuration $cfg /p:TreatWarningsAsErrors=true
                if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            }

            Write-Host "==> Testing ($cfg)..." -ForegroundColor Cyan
            & $dotnetCmd test 3DWriter.Tests/3DWriter.Tests.csproj --no-build --configuration $cfg --verbosity minimal
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        }
    }

    Write-Host "==> Running Avalonia & CLI cross-platform smoke checks..." -ForegroundColor Cyan
    & $dotnetCmd run --project 3DWriter.Avalonia/3DWriter.Avalonia.csproj --no-build --configuration Debug -- --selftest
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    & $dotnetCmd run --project 3DWriter.Cli/3DWriter.Cli.csproj --no-build --configuration Debug -- info
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    if (-not $SkipFormat) {
        Write-Host "==> Checking formatting..." -ForegroundColor Cyan
        & $dotnetCmd format 3DWriter.sln --no-restore --verify-no-changes
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }

    Write-Host "==> Checking git diff --check..." -ForegroundColor Cyan
    git diff --check
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    Write-Host "==> All local verification checks passed." -ForegroundColor Green
}
finally {
    Pop-Location
}
