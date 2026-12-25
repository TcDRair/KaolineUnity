# Run the same PlayMode probe in an isolated source export. The active project is never switched.
param([Parameter(Mandatory)][string]$Revision, [string]$UnityPath)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$commit = git -C $root rev-parse --verify --end-of-options "$Revision^{commit}"
if ($LASTEXITCODE) { throw "Unknown revision $Revision" }
$folder = Join-Path $root ("Logs/Perf-" + $commit.Substring(0,10) + "-" + (Get-Date -Format yyyyMMdd-HHmmss))
New-Item -ItemType Directory -Path $folder | Out-Null
$project = Join-Path $folder 'Snapshot'
$archive = Join-Path $folder 'source.zip'
git -C $root archive --format=zip -o $archive $commit -- Assets Packages ProjectSettings
if ($LASTEXITCODE) { throw 'Cannot export project sources.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::ExtractToDirectory($archive, $project)
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'DesktopProbe.cs') -Destination (Join-Path $project 'Assets/Tests')
if (!$UnityPath) {
    $version = (Get-Content (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -First 1).Split(' ')[1]
    $UnityPath = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
$log = Join-Path $folder 'editor.log'
$results = Join-Path $folder 'results.xml'
$arguments = "-batchmode -buildTarget Win64 -projectPath ""$project"" -runTests -testPlatform PlayMode " +
    "-testFilter Kaoline.Tests.DesktopProbe.RepeatDay -testResults ""$results"" -logFile ""$log"""
$editor = Start-Process -FilePath $UnityPath -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
if ($editor.ExitCode -ne 0 -or !(Test-Path -LiteralPath $results)) { throw "Probe failed. See $log" }
[xml]$report = Get-Content $results -Raw -Encoding UTF8
if ($report.'test-run'.result -ne 'Passed' -or $report.'test-run'.passed -ne '1') {
    throw "Probe incomplete. See $results"
}
$csv = Join-Path $project 'profile.csv'
function Get-ProbeMedian($values) {
    $sorted = @($values | Sort-Object)
    $middle = [int][math]::Floor($sorted.Count / 2)
    if ($sorted.Count % 2) { return $sorted[$middle] }
    # Filtering collections can leave an even number of samples.
    return ($sorted[$middle - 1] + $sorted[$middle]) / 2
}
Import-Csv $csv | Group-Object action | ForEach-Object {
    $ms = Get-ProbeMedian ($_.Group | ForEach-Object { [double]$_.milliseconds })
    $clean = @($_.Group | Where-Object { $_.collections -eq '0' })
    $bytes = if ($clean.Count) { Get-ProbeMedian ($clean | ForEach-Object { [long]$_.heapDelta }) } else { 'n/a' }
    "$($_.Name) ($($_.Count)) $ms ms, heap delta $bytes bytes ($($clean.Count) without GC)"
}
Write-Output $csv
