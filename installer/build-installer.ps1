$ErrorActionPreference = "Stop"
$projectRoot = Split-Path $PSScriptRoot -Parent
$publishDirectory = Join-Path $projectRoot "publish\win-x64"
$artifactsDirectory = Join-Path $projectRoot "artifacts"
$targetPath = Join-Path $artifactsDirectory "SubLim3-Innovations-Timekeeper-Setup-0.1.0-x64.exe"
$nsisCommand = Get-Command makensis.exe -ErrorAction SilentlyContinue
$workspaceCompiler = [IO.Path]::GetFullPath((Join-Path $projectRoot "..\..\work\nsis-tool-3.12.0\tools\makensis.exe"))
$nsisCompiler = if ($nsisCommand) { $nsisCommand.Source } elseif (Test-Path $workspaceCompiler) { $workspaceCompiler } else { $null }
$scriptPath = Join-Path $PSScriptRoot "SubLim3-Timekeeper.nsi"

if (-not (Test-Path (Join-Path $publishDirectory "TimeKeeper.App.exe"))) {
    throw "The self-contained Windows x64 publish output was not found."
}
if (-not $nsisCompiler) {
    throw "The NSIS 3.12 compiler was not found. Install NSIS and add makensis.exe to PATH."
}
New-Item -ItemType Directory -Path $artifactsDirectory -Force | Out-Null

Push-Location $PSScriptRoot
try {
    & $nsisCompiler "/V2" "/DOUTPUTFILE=$targetPath" $scriptPath
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally {
    Pop-Location
}

if (-not (Test-Path $targetPath)) {
    throw "The installer compiler did not create the expected output."
}
Get-Item $targetPath
