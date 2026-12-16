# Renders real GPU screenshots of Starter.unity across 3 URP lighting moods (NO -nographics).
param(
    [string]$OutDir = "",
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
if (-not (Test-Path $UnityExe)) { throw "Unity.exe not found." }
if ([string]::IsNullOrEmpty($OutDir)) { $OutDir = Join-Path ([System.IO.Path]::GetTempPath()) 'gamekit-unity-captures' }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$env:GAMEKIT_CAPTURE_DIR = $OutDir
$projectPath = Join-Path $PSScriptRoot 'StarterProject'
$logFile = Join-Path $OutDir 'visual_verify.log'

$p = Start-Process -FilePath $UnityExe -ArgumentList @(
    '-batchmode', '-quit',
    '-projectPath', $projectPath,
    '-executeMethod', 'GameKit.Editor.GameKitVisualVerify.CaptureMoodScreenshots',
    '-logFile', $logFile
) -Wait -PassThru -NoNewWindow

Write-Output "Unity visual verify exit code: $($p.ExitCode)"
Get-ChildItem $OutDir -Filter '*.png' | Select-Object Name, Length
exit $p.ExitCode
