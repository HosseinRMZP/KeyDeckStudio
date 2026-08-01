[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$artifactsRoot = [System.IO.Path]::GetFullPath((Join-Path $repoRoot '.artifacts'))
$publishRoot = [System.IO.Path]::GetFullPath((Join-Path $artifactsRoot 'publish'))
$targetDirectory = [System.IO.Path]::GetFullPath((Join-Path $publishRoot 'phase1-x64'))
$stagingDirectory = [System.IO.Path]::GetFullPath((Join-Path $publishRoot '.phase1-x64-staging'))
$archivePath = [System.IO.Path]::GetFullPath((Join-Path $publishRoot 'KeyDeckStudio-Phase1-x64.zip'))
$requiredPrefix = $artifactsRoot.TrimEnd([System.IO.Path]::DirectorySeparatorChar) +
    [System.IO.Path]::DirectorySeparatorChar

foreach ($path in @($publishRoot, $targetDirectory, $stagingDirectory, $archivePath)) {
    if (-not $path.StartsWith($requiredPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Publish path must remain below the repository artifacts directory: $path"
    }
}

$runningProcesses = @(Get-Process -Name 'KeyDeckStudio.App', 'KeyDeckStudio.Agent' -ErrorAction SilentlyContinue)
if ($runningProcesses.Count -gt 0) {
    $processNames = ($runningProcesses.ProcessName | Sort-Object -Unique) -join ', '
    throw "Close the running KeyDeck Studio processes before publishing: $processNames"
}

& (Join-Path $PSScriptRoot 'Invoke-RepoDotNet.ps1') restore KeyDeckStudio.sln --configfile NuGet.Config --property:WarningsNotAsErrors=NU1900
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

New-Item -ItemType Directory -Force -Path $publishRoot | Out-Null
if (Test-Path -LiteralPath $stagingDirectory) {
    Remove-Item -LiteralPath $stagingDirectory -Recurse -Force
}

New-Item -ItemType Directory -Path $stagingDirectory | Out-Null

foreach ($project in @(
    'src/KeyDeckStudio.Agent/KeyDeckStudio.Agent.csproj',
    'src/KeyDeckStudio.App/KeyDeckStudio.App.csproj')) {
    & (Join-Path $PSScriptRoot 'Invoke-RepoDotNet.ps1') publish $project `
        --configuration Release `
        --property:Platform=x64 `
        --self-contained false `
        --no-restore `
        --output $stagingDirectory
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

foreach ($fileName in @('KeyDeckStudio.App.exe', 'KeyDeckStudio.Agent.exe')) {
    if (-not (Test-Path -LiteralPath (Join-Path $stagingDirectory $fileName) -PathType Leaf)) {
        throw "Portable bundle is incomplete: $fileName was not published."
    }
}

if (Test-Path -LiteralPath $targetDirectory) {
    Remove-Item -LiteralPath $targetDirectory -Recurse -Force
}

Move-Item -LiteralPath $stagingDirectory -Destination $targetDirectory
Copy-Item -LiteralPath (Join-Path $repoRoot 'docs\QUICK_START_FA.md') `
    -Destination (Join-Path $targetDirectory 'README-FA.md')

if (Test-Path -LiteralPath $archivePath) {
    Remove-Item -LiteralPath $archivePath -Force
}

Compress-Archive -LiteralPath $targetDirectory -DestinationPath $archivePath -CompressionLevel Optimal
Write-Host "Phase 1 portable bundle: $targetDirectory"
Write-Host "Phase 1 portable archive: $archivePath"
