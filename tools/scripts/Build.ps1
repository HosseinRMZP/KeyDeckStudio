[CmdletBinding()]
param()

& (Join-Path $PSScriptRoot 'Invoke-RepoDotNet.ps1') build KeyDeckStudio.sln --configuration Release --nologo --configfile NuGet.Config
exit $LASTEXITCODE
