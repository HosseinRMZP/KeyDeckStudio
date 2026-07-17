[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$artifacts = Join-Path $repoRoot '.artifacts'
$downloadDirectory = Join-Path $artifacts 'downloads'
$archivePath = Join-Path $downloadDirectory 'dotnet-sdk-10.0.302-win-x64.zip'
$installDirectory = Join-Path $artifacts 'dotnet'
$downloadUri = 'https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.302/dotnet-sdk-10.0.302-win-x64.zip'
$expectedSha512 = '7D170ED75FA9AF34C00646621D92011DBD71943952E2787CD15DF9BE78E6452B55DADEF34D7EFF77B802E6AF4959E071A55855AC649AFEAC70901C3A2A258716'

New-Item -ItemType Directory -Force -Path $downloadDirectory, $installDirectory | Out-Null

if (-not (Test-Path -LiteralPath $archivePath)) {
    Invoke-WebRequest -Uri $downloadUri -OutFile $archivePath
}

$actualSha512 = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA512).Hash
if ($actualSha512 -ne $expectedSha512) {
    throw "The SDK checksum is invalid. Expected $expectedSha512 but received $actualSha512."
}

if (-not (Test-Path -LiteralPath (Join-Path $installDirectory 'dotnet.exe'))) {
    Expand-Archive -LiteralPath $archivePath -DestinationPath $installDirectory -Force
}

& (Join-Path $installDirectory 'dotnet.exe') --version
