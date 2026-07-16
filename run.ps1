$ErrorActionPreference = "Stop"
$workspaceSdk = Join-Path $PSScriptRoot "..\..\work\.dotnet\dotnet.exe"
$dotnet = if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    "dotnet"
} elseif (Test-Path $workspaceSdk) {
    $workspaceSdk
} else {
    throw "The .NET 8 runtime was not found. Install it from https://dotnet.microsoft.com/download/dotnet/8.0"
}

$app = Join-Path $PSScriptRoot "src\TimeKeeper.App\bin\Release\net8.0-windows\TimeKeeper.App.dll"
if (-not (Test-Path $app)) {
    & "$PSScriptRoot\build.ps1"
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

& $dotnet $app
