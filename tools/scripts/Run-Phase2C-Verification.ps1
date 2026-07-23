param(
    [string] $BrowserPath,
    [switch] $Parallel,
    [switch] $Execute
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$dotnetScript = Join-Path $repoRoot 'tools\scripts\Invoke-RepoDotNet.ps1'
$project = Join-Path $repoRoot 'tools\KeyDeckStudio.Phase2C.Verifier\KeyDeckStudio.Phase2C.Verifier.csproj'
$arguments = @(
    'run',
    '--project',
    $project,
    '--configuration',
    'Debug',
    '--property:Platform=x64',
    '--no-launch-profile',
    '--'
)

if (-not [string]::IsNullOrWhiteSpace($BrowserPath)) {
    $arguments += @('--browser', $BrowserPath)
}

if ($Parallel) {
    $arguments += '--parallel'
}

if ($Execute) {
    $arguments += '--execute-reviewed-plan'
}

& $dotnetScript @arguments
exit $LASTEXITCODE
