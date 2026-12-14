param([string]$BaseUrl = "http://localhost:5160")

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$runId = [DateTime]::UtcNow.ToString("yyyyMMdd-HHmmss-fff")
$results = New-Item -ItemType Directory -Path (Join-Path $root "TestResults/Excel-$runId")
$previousUrl = $env:UI_BASE_URL
$previousEvidence = $env:EVIDENCE_DIR

try {
    $env:UI_BASE_URL = $BaseUrl
    $env:EVIDENCE_DIR = Join-Path $results.FullName "evidence"

    & dotnet test (Join-Path $root "tests/ASPHotelM2631.Tests.Unit") -c Release `
        --logger "trx;LogFileName=unit.trx" --results-directory $results.FullName
    $unitExit = $LASTEXITCODE

    & dotnet test (Join-Path $root "tests/ASPHotelM2631.Tests.Ui") -c Release `
        --logger "trx;LogFileName=ui.trx" --results-directory $results.FullName
    $uiExit = $LASTEXITCODE

    & python -X utf8 (Join-Path $PSScriptRoot "Export-TestExcel.py") $results.FullName
    $excelExit = $LASTEXITCODE
}
finally {
    $env:UI_BASE_URL = $previousUrl
    $env:EVIDENCE_DIR = $previousEvidence
}

if ($unitExit -ne 0 -or $uiExit -ne 0 -or $excelExit -ne 0) { exit 1 }
exit 0
