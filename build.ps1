param(
    [string]$DalamudLibPath = "$env:APPDATA/XIVLauncher/addon/Hooks/15.0.4.2",
    [string]$OutputPath = "$PSScriptRoot/build"
)
$ErrorActionPreference = 'Stop'
dotnet build "$PSScriptRoot/HousingBoard.csproj" -c Release -o $OutputPath "-p:DalamudLibPath=$DalamudLibPath"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Compress-Archive -Path "$OutputPath/HousingBoard.dll", "$OutputPath/HousingBoard.json", "$OutputPath/images" -DestinationPath "$OutputPath/latest.zip" -Force

