[CmdletBinding()]
param()

& (Join-Path $PSScriptRoot 'Invoke-RepoDotNet.ps1') restore KeyDeckStudio.sln --configfile NuGet.Config
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

& (Join-Path $PSScriptRoot 'Invoke-RepoDotNet.ps1') test KeyDeckStudio.sln --configuration Release --no-restore
exit $LASTEXITCODE
