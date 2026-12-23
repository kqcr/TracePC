[CmdletBinding()]
param([ValidateSet('x64','arm64')][string]$Architecture='x64',[switch]$Installer)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$platform=if($Architecture -eq 'arm64'){'ARM64'}else{'x64'}
$rid="win-$Architecture"
$dest=Join-Path (Get-Location) "dist/$rid"
if(Test-Path $dest){Remove-Item $dest -Recurse -Force}
dotnet run --project tests/TracePC.Tests -c Release
if($LASTEXITCODE -ne 0){throw 'Tests failed'}
dotnet run --project tests/TracePC.Windows.Tests -c Release
if($LASTEXITCODE -ne 0){throw 'Windows smoke tests failed'}
dotnet publish src/TracePC.App/TracePC.App.csproj -c Release -r $rid -p:Platform=$platform --self-contained true -o $dest
if($LASTEXITCODE -ne 0){throw 'Publish failed'}
Compress-Archive -Path "$dest/*" -DestinationPath "dist/TracePC-$Architecture-portable.zip" -Force
if($Installer){
    $iscc=Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe'
    if(!(Test-Path $iscc)){throw 'Install Inno Setup 6 or omit -Installer.'}
    & $iscc "/DArch=$Architecture" "/DSourceDir=$dest" scripts/TracePC.iss
    if($LASTEXITCODE -ne 0){throw 'Installer compilation failed'}
}
Write-Host "Output: dist/TracePC-$Architecture-portable.zip"
