[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$dataRoot = Join-Path $repoRoot '.artifacts\manual-data'
New-Item -ItemType Directory -Force -Path $dataRoot | Out-Null
$env:KEYDECKSTUDIO_DATA_ROOT = $dataRoot

& (Join-Path $PSScriptRoot 'Invoke-RepoDotNet.ps1') run --project src/KeyDeckStudio.App/KeyDeckStudio.App.csproj --configuration Release --property:Platform=x64 --no-build --no-launch-profile
exit $LASTEXITCODE
