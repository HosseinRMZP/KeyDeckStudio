param(
    [Parameter(Position = 0, ValueFromRemainingArguments = $true)]
    [string[]] $DotNetArguments
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$artifacts = Join-Path $repoRoot '.artifacts'
$localDotNet = Join-Path $artifacts 'dotnet\dotnet.exe'

foreach ($path in @(
    (Join-Path $artifacts 'cli-home'),
    (Join-Path $artifacts 'nuget\packages'),
    (Join-Path $artifacts 'nuget\http-cache'),
    (Join-Path $artifacts 'appdata\NuGet'),
    (Join-Path $artifacts 'local-appdata'),
    (Join-Path $artifacts 'temp'))) {
    New-Item -ItemType Directory -Force -Path $path | Out-Null
}

$env:DOTNET_CLI_HOME = Join-Path $artifacts 'cli-home'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:NUGET_PACKAGES = Join-Path $artifacts 'nuget\packages'
$env:NUGET_HTTP_CACHE_PATH = Join-Path $artifacts 'nuget\http-cache'
$env:APPDATA = Join-Path $artifacts 'appdata'
$env:LOCALAPPDATA = Join-Path $artifacts 'local-appdata'
$env:TEMP = Join-Path $artifacts 'temp'
$env:TMP = $env:TEMP

$dotnet = if (Test-Path -LiteralPath $localDotNet) {
    $localDotNet
} else {
    (Get-Command dotnet -ErrorAction Stop).Source
}

$sdkList = & $dotnet --list-sdks
if ($LASTEXITCODE -ne 0 -or -not $sdkList) {
    throw 'A .NET SDK was not found. Run tools/scripts/Bootstrap-DotNet.ps1 or install the pinned SDK from global.json.'
}

Push-Location $repoRoot
try {
    & $dotnet @DotNetArguments
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
