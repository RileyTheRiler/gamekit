# Runs GameKit Unity EditMode tests in batchmode against unity/StarterProject.
param(
    [string]$UnityExe = ""
)
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrEmpty($UnityExe)) {
    $hubRoot = 'C:\Program Files\Unity\Hub\Editor'
    if (Test-Path $hubRoot) {
        $latest = Get-ChildItem $hubRoot -Directory | Sort-Object Name -Descending | Select-Object -First 1
        if ($latest) { $UnityExe = Join-Path $latest.FullName 'Editor\Unity.exe' }
    }
}
if (-not (Test-Path $UnityExe)) {
    throw "Unity.exe not found. Pass -UnityExe <path>."
}

$projectPath = Join-Path $PSScriptRoot 'StarterProject'
$outDir = Join-Path ([System.IO.Path]::GetTempPath()) 'gamekit-unity-tests'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$resultsXml = Join-Path $outDir 'editmode-results.xml'
$logFile = Join-Path $outDir 'editmode.log'
if (Test-Path $resultsXml) { Remove-Item -Force $resultsXml }

$p = Start-Process -FilePath $UnityExe -ArgumentList @(
    '-batchmode', '-nographics',
    '-projectPath', $projectPath,
    '-runTests', '-testPlatform', 'EditMode',
    '-testFilter', 'GameKit.Tests',
    '-testResults', $resultsXml,
    '-logFile', $logFile
) -Wait -PassThru -NoNewWindow

if (Test-Path $resultsXml) {
    [xml]$xml = Get-Content $resultsXml
    $run = $xml.'test-run'
    Write-Output ("Unity EditMode: result={0} total={1} passed={2} failed={3} skipped={4}" -f $run.result, $run.total, $run.passed, $run.failed, $run.skipped)
    $cases = $xml.SelectNodes('//test-case')
    foreach ($tc in $cases) {
        Write-Output ("  [{0}] {1}" -f $tc.result, $tc.fullname)
    }
} else {
    Write-Error "Test results XML not generated. Check $logFile"
    if (Test-Path $logFile) { Get-Content $logFile -Tail 30 }
}

exit $p.ExitCode
