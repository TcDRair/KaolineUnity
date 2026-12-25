# Run the meeting checks in the editor. No PlayerWithTests process or player connection is needed.
param([string]$UnityPath, [string]$ResultsDirectory, [switch]$Win64)
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
if (!$UnityPath) {
    $version = (Get-Content (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -First 1).Split(' ')[1]
    $UnityPath = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
if (!(Test-Path -LiteralPath $UnityPath)) { throw 'Specify the Unity editor executable with -UnityPath.' }
$folder = if ($ResultsDirectory) { $ResultsDirectory } else {
    Join-Path $project ("Logs/Meeting-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
}
New-Item -ItemType Directory -Path $folder | Out-Null
$results = Join-Path $folder 'results.xml'
$log = Join-Path $folder 'editor.log'
$arguments = "-batchmode -projectPath `"$project`" -runTests -testPlatform PlayMode -testResults `"$results`" -logFile `"$log`""
if ($Win64) { $arguments += ' -buildTarget Win64' }
$editor = Start-Process -FilePath $UnityPath -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
if (!(Test-Path -LiteralPath $results)) { throw "No test report. Check $log" }
[xml]$report = Get-Content -LiteralPath $results -Raw -Encoding UTF8
$run = $report.'test-run'
Write-Output "$($run.passed) passed, $($run.failed) failed, $($run.skipped) skipped. $results"
if ($editor.ExitCode -ne 0 -or $run.result -ne 'Passed' -or !$report.SelectSingleNode("//test-case[@methodname='WindowsPointerAndKeyboardCompleteAllLayouts' and @result='Passed']")) {
    throw "Meeting checks incomplete. See $results"
}
