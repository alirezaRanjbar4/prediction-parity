#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$root = Split-Path -Parent $PSScriptRoot
$run = Join-Path $root ("artifacts/smoke-" + [guid]::NewGuid().ToString('N'))
$feed = Join-Path $run 'feed'
$tools = Join-Path $run 'tools'
$cache = Join-Path $run 'cache'
New-Item -ItemType Directory -Force -Path $feed, $tools, $cache | Out-Null
$config = Join-Path $run 'NuGet.Config'
$escapedFeed = [System.Security.SecurityElement]::Escape($feed)
[IO.File]::WriteAllText($config, "<configuration><packageSources><clear/><add key='local' value='$escapedFeed'/></packageSources></configuration>")
$oldCache = $env:NUGET_PACKAGES
try {
    $env:NUGET_PACKAGES = $cache
    & dotnet pack (Join-Path $root 'src/PredictionParity') -c Release -o $feed --verbosity quiet
    if ($LASTEXITCODE -ne 0) { throw 'Package build failed.' }
    & dotnet tool install PredictionParity.Tool --version 0.1.0 --tool-path $tools --configfile $config --no-cache
    if ($LASTEXITCODE -ne 0) { throw 'Local tool installation failed.' }

    $tool = Join-Path $tools 'prediction-parity'
    if ($IsWindows) { $tool += '.exe' }
    $baseline = Join-Path $PSScriptRoot 'classification-baseline.jsonl'
    $candidate = Join-Path $PSScriptRoot 'classification-candidate.jsonl'
    $equal = & $tool $baseline $baseline --task classification
    if ($LASTEXITCODE -ne 0) { throw 'Equal snapshots failed.' }
    $report = $equal | ConvertFrom-Json
    if ($report.changedCount -ne 0 -or $report.matchedCount -ne 3) { throw 'Unexpected equal report.' }

    $different = & $tool $baseline $candidate --task classification
    if ($LASTEXITCODE -ne 1) { throw 'Expected classification differences.' }
    $report = $different | ConvertFrom-Json
    if ($report.missingCount -ne 1 -or $report.addedCount -ne 1 -or $report.changedCount -ne 1) {
        throw 'Unexpected classification report.'
    }

    $regression = & $tool (Join-Path $PSScriptRoot 'regression-baseline.jsonl') (Join-Path $PSScriptRoot 'regression-candidate.jsonl') --task regression --tolerance 0.25
    if ($LASTEXITCODE -ne 1) { throw 'Expected regression differences.' }
    $report = $regression | ConvertFrom-Json
    if ($report.changedCount -ne 1 -or $report.maximumAbsoluteDelta -ne 0.75) {
        throw 'Unexpected regression report.'
    }
    Write-Output 'Package smoke checks passed.'
}
finally {
    $env:NUGET_PACKAGES = $oldCache
}
exit 0
