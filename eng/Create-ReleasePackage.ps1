[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^v?\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$solutionPath = Join-Path $repositoryRoot 'KeyClick.sln'
$appProjectPath = Join-Path $repositoryRoot 'src\KeyClick.App\KeyClick.App.csproj'
$outputRoot = Join-Path $repositoryRoot 'artifacts\release'
$releaseDirectory = Join-Path $outputRoot $Version
$publishDirectory = Join-Path $releaseDirectory 'publish'
$archivePath = Join-Path $releaseDirectory "KeyClick-$Version-win-x64.zip"

$resolvedOutputRoot = [System.IO.Path]::GetFullPath($outputRoot).TrimEnd(
    [System.IO.Path]::DirectorySeparatorChar,
    [System.IO.Path]::AltDirectorySeparatorChar
) + [System.IO.Path]::DirectorySeparatorChar
$resolvedReleaseDirectory = [System.IO.Path]::GetFullPath($releaseDirectory)
if (-not $resolvedReleaseDirectory.StartsWith(
        $resolvedOutputRoot,
        [System.StringComparison]::OrdinalIgnoreCase
    )) {
    throw "Release output path is outside the expected artifacts directory."
}

if (Test-Path -LiteralPath $releaseDirectory) {
    Remove-Item -LiteralPath $releaseDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $publishDirectory -Force | Out-Null

dotnet restore $solutionPath --locked-mode
if ($LASTEXITCODE -ne 0) {
    throw "dotnet restore failed with exit code $LASTEXITCODE."
}

dotnet test $solutionPath --configuration Release --no-restore
if ($LASTEXITCODE -ne 0) {
    throw "dotnet test failed with exit code $LASTEXITCODE."
}

dotnet publish $appProjectPath `
    --configuration Release `
    --output $publishDirectory `
    --no-restore `
    -p:SelfContained=false `
    -p:DebugSymbols=false `
    -p:DebugType=None
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

$requiredFiles = @(
    'KeyClick.App.exe',
    'KeyClick.App.dll',
    'KeyClick.App.deps.json',
    'KeyClick.App.runtimeconfig.json',
    'KeyClick.AutomationHost.exe',
    'KeyClick.AutomationHost.dll',
    'KeyClick.AutomationHost.deps.json',
    'KeyClick.AutomationHost.runtimeconfig.json',
    'KeyClick.Core.dll',
    'KeyClick.Contracts.dll'
)
foreach ($file in $requiredFiles) {
    if (-not (Test-Path -LiteralPath (Join-Path $publishDirectory $file) -PathType Leaf)) {
        throw "Required release file is missing: $file"
    }
}

$pdbFiles = @(Get-ChildItem -LiteralPath $publishDirectory -Filter '*.pdb' -File -Recurse)
if ($pdbFiles.Count -gt 0) {
    $names = ($pdbFiles | ForEach-Object { $_.Name }) -join ', '
    throw "Debug symbols must not be included in the release package: $names"
}

foreach ($file in @('LICENSE', 'README.md', 'THIRD-PARTY-NOTICES.md')) {
    Copy-Item -LiteralPath (Join-Path $repositoryRoot $file) -Destination $publishDirectory
}

Compress-Archive `
    -Path (Join-Path $publishDirectory '*') `
    -DestinationPath $archivePath `
    -CompressionLevel Optimal `
    -Force

if (-not (Test-Path -LiteralPath $archivePath -PathType Leaf)) {
    throw "Release archive was not created: $archivePath"
}

Write-Host "Release package created: $archivePath"
