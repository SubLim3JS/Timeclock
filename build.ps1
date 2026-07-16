$ErrorActionPreference = "Stop"
$workspaceSdk = Join-Path $PSScriptRoot "..\..\work\.dotnet\dotnet.exe"
$dotnet = if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    "dotnet"
} elseif (Test-Path $workspaceSdk) {
    $workspaceSdk
} else {
    throw "The .NET 8 SDK was not found. Install it from https://dotnet.microsoft.com/download/dotnet/8.0"
}

$env:DOTNET_CLI_HOME = Join-Path $PSScriptRoot ".build\dotnet-home"
$env:NUGET_PACKAGES = Join-Path $PSScriptRoot ".build\nuget-packages"
$env:APPDATA = Join-Path $PSScriptRoot ".build\appdata"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

& $dotnet restore "$PSScriptRoot\TimeKeeper.sln" --configfile "$PSScriptRoot\NuGet.Config"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $dotnet build "$PSScriptRoot\TimeKeeper.sln" --configuration Release --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $dotnet test "$PSScriptRoot\TimeKeeper.sln" --configuration Release --no-build --no-restore
exit $LASTEXITCODE
