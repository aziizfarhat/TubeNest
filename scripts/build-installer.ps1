# Builds the optional Inno Setup installer for the Windows x64 build.
#
# The portable ZIP from scripts/publish.ps1 is the primary distribution method. This script
# is only a convenience for the second method and requires Inno Setup 6 (iscc.exe).
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-installer.ps1
#
# The version is read from Directory.Build.props through MSBuild and passed to the .iss
# file, so the installer never contains a second copy of the version.

[CmdletBinding()]
param(
    [string]$PublishDirectory,
    [string]$OutputDirectory,
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'
$scriptRoot = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $scriptRoot '..'))

if (-not $PublishDirectory) {
    $PublishDirectory = Join-Path $repositoryRoot 'artifacts\publish\win-x64'
}

if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $repositoryRoot 'artifacts\installer'
}

$PublishDirectory = [System.IO.Path]::GetFullPath($PublishDirectory)
$OutputDirectory = [System.IO.Path]::GetFullPath($OutputDirectory)

$versionJson = (& dotnet msbuild (Join-Path $repositoryRoot 'src\TubeNest\TubeNest.csproj') -getProperty:Version -getProperty:AssemblyVersion) -join "`n"
if ($LASTEXITCODE -ne 0) {
    throw "Could not read the version from Directory.Build.props."
}
$version = ($versionJson | ConvertFrom-Json).Properties.Version
if ([string]::IsNullOrWhiteSpace($version)) {
    throw "The MSBuild Version property is empty."
}

if (-not $SkipPublish -or -not (Test-Path (Join-Path $PublishDirectory 'TubeNest.exe'))) {
    & (Join-Path $scriptRoot 'publish.ps1') -RuntimeIdentifier 'win-x64'
    if ($LASTEXITCODE -ne 0) {
        throw "publish.ps1 failed."
    }
}

$iscc = Get-Command iscc.exe, iscc -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $iscc) {
    $candidates = @(
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
    ) | Where-Object { $_ -and (Test-Path $_) }

    if ($candidates.Count -eq 0) {
        throw "Inno Setup 6 was not found. Install it from https://jrsoftware.org/isinfo.php, or keep using the portable ZIP (the primary method)."
    }
    $iscc = $candidates[0]
}
else {
    $iscc = $iscc.Source
}

if (-not (Test-Path $OutputDirectory)) {
    New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
}

$iss = Join-Path $repositoryRoot 'packaging\windows\TubeNest.iss'
& $iscc "/DMyAppVersion=$version" "/DSourceDir=$PublishDirectory" "/DOutputDir=$OutputDirectory" $iss
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup failed with exit code $LASTEXITCODE."
}

Write-Host "Installer written to $OutputDirectory (version $version)."
