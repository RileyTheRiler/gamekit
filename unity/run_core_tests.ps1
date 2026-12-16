# Compiles and runs GameKit.Core C# parity tests offline in ~1 second (no Unity Editor required).
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path ([System.IO.Path]::GetTempPath()) 'gamekit-core-tests'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$outExe = Join-Path $outDir 'gamekit_core_tests.exe'

$sources = @(Get-ChildItem (Join-Path $PSScriptRoot 'Packages\com.riley.gamekit\Runtime\Core\*.cs') | ForEach-Object { $_.FullName })
$sources += (Join-Path $PSScriptRoot 'Tests.DotNet\Program.cs')

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "C# compiler not found at $csc"
}

& $csc /nologo /warnaserror /out:$outExe $sources
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Push-Location $root
try {
    & $outExe
    exit $LASTEXITCODE
} finally {
    Pop-Location
}
