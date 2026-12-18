param(
    [string]$ResultsPath = "TestResults",
    [double]$MinLineCoverage = 0.80
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$coverageRoot = if ([System.IO.Path]::IsPathRooted($ResultsPath)) { $ResultsPath } else { Join-Path $root $ResultsPath }
$file = Get-ChildItem -Path $coverageRoot -Recurse -Filter coverage.cobertura.xml | Select-Object -First 1
    if (-not $file) {
        throw "Coverage file not found under $ResultsPath. Run tests with --collect:XPlat Code Coverage first."
    }

    $xml = [System.Xml.XmlDocument]::new()
    $xml.Load($file.FullName)
    $classes = $xml.SelectNodes("//*[local-name()='class'][contains(@filename,'Core')]")
    $covered = 0
    $valid = 0

    foreach ($c in $classes) {
        $lines = $c.SelectNodes("./*[local-name()='lines']/*[local-name()='line']")
        foreach ($l in $lines) {
            $valid++
            if ([int]$l.GetAttribute('hits') -gt 0) { $covered++ }
        }
    }

    if ($valid -eq 0) {
        throw "No Core coverage lines found in $file.FullName."
    }

    $ratio = $covered / $valid
    Write-Host ("Core line coverage: {0:P1} ({1}/{2})" -f $ratio, $covered, $valid)
    if ($ratio -lt $MinLineCoverage) {
        throw ("Core line coverage is {0:P1}, below the required {1:P1}." -f $ratio, $MinLineCoverage)
    }