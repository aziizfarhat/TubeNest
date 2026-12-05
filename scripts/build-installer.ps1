# Builds the optional Inno Setup installer for the Windows x64 build.
#
# The portable ZIP from scripts/publish.ps1 is the primary distribution method. This script
# is the second method and requires Inno Setup 6 (ISCC.exe). It searches PATH, the standard
# per-user and machine-wide install folders, and the Inno Setup uninstall registry entries.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-installer.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-installer.ps1 -SkipPublish
#
# The version is read from Directory.Build.props through MSBuild and passed to the .iss
# file, so the installer never contains a second copy of the version. The output is
# artifacts\releases\TubeNest-<version>-win-x64-setup.exe, next to the archives.
# Unless -NoChecksums is passed, SHA256SUMS in the output folder is regenerated so it
# includes the installer as well as the archives.

[CmdletBinding()]
param(
    [string]$PublishDirectory,
    [string]$OutputDirectory,
    [switch]$SkipPublish,
    [switch]$NoChecksums
)

$ErrorActionPreference = 'Stop'
$scriptRoot = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $scriptRoot '..'))
$project = Join-Path $repositoryRoot 'src\TubeNest\TubeNest.csproj'

$defaultPublishDirectory = Join-Path $repositoryRoot 'artifacts\publish\win-x64'
if (-not $PublishDirectory) {
    $PublishDirectory = $defaultPublishDirectory
}

if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $repositoryRoot 'artifacts\releases'
}

$PublishDirectory = [System.IO.Path]::GetFullPath($PublishDirectory)
$OutputDirectory = [System.IO.Path]::GetFullPath($OutputDirectory)

$versionJson = (& dotnet msbuild $project -getProperty:Version -getProperty:AssemblyVersion) -join "`n"
if ($LASTEXITCODE -ne 0) {
    throw "Could not read the version from Directory.Build.props."
}
$version = ($versionJson | ConvertFrom-Json).Properties.Version
if ([string]::IsNullOrWhiteSpace($version)) {
    throw "The MSBuild Version property is empty."
}

$isDefaultPublish = [string]::Equals(
    $PublishDirectory.TrimEnd('\'),
    $defaultPublishDirectory.TrimEnd('\'),
    [System.StringComparison]::OrdinalIgnoreCase)

if (-not $SkipPublish -and $isDefaultPublish) {
    & (Join-Path $scriptRoot 'publish.ps1') -RuntimeIdentifier 'win-x64'
    if ($LASTEXITCODE -ne 0) {
        throw "publish.ps1 failed."
    }
}

$executable = Join-Path $PublishDirectory 'TubeNest.exe'
if (-not (Test-Path $executable -PathType Leaf)) {
    throw "Published executable not found: $executable. Publish win-x64 first, or omit -PublishDirectory/-SkipPublish."
}

# The installer's [Files] entry copies the whole publish folder, so these files must be
# present there. publish.ps1 already stages them; copying again makes -SkipPublish safe and
# guarantees the installer ships the current license and notices.
foreach ($file in @('LICENSE', 'README.md', 'THIRD-PARTY-NOTICES.txt')) {
    $source = Join-Path $repositoryRoot $file
    if (-not (Test-Path $source -PathType Leaf)) {
        throw "Required installer file is missing: $source"
    }

    Copy-Item -LiteralPath $source -Destination (Join-Path $PublishDirectory $file) -Force
}

$licenseFile = Join-Path $repositoryRoot 'LICENSE'
if (-not (Test-Path $licenseFile -PathType Leaf)) {
    throw "The license page source is missing: $licenseFile"
}

function Find-InnoSetupCompiler {
    $command = Get-Command iscc.exe, iscc -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($command) {
        return $command.Source
    }

    $candidates = New-Object System.Collections.Generic.List[string]
    if ($env:LOCALAPPDATA) {
        $candidates.Add((Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'))
    }
    if (${env:ProgramFiles(x86)}) {
        $candidates.Add((Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'))
    }
    if ($env:ProgramFiles) {
        $candidates.Add((Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'))
    }

    $uninstallKeys = @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1',
        'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1'
    )
    foreach ($key in $uninstallKeys) {
        $entry = Get-ItemProperty -Path $key -ErrorAction SilentlyContinue
        if ($entry -and $entry.InstallLocation) {
            $candidates.Add((Join-Path $entry.InstallLocation 'ISCC.exe'))
        }
    }

    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path $candidate -PathType Leaf)) {
            return $candidate
        }
    }

    return $null
}

$iscc = Find-InnoSetupCompiler
if (-not $iscc) {
    throw "Inno Setup 6 was not found. Install it from https://jrsoftware.org/isinfo.php (or keep using the portable ZIP, the primary method)."
}

if (-not (Test-Path $OutputDirectory)) {
    New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
}

$iss = Join-Path $repositoryRoot 'packaging\windows\TubeNest.iss'
Write-Host "Using Inno Setup: $iscc"
Write-Host "Building TubeNest $version installer from $PublishDirectory"

& $iscc "/DMyAppVersion=$version" "/DSourceDir=$PublishDirectory" "/DOutputDir=$OutputDirectory" "/DLicenseFile=$licenseFile" $iss
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup failed with exit code $LASTEXITCODE."
}

$setup = Join-Path $OutputDirectory "TubeNest-$version-win-x64-setup.exe"
if (-not (Test-Path $setup -PathType Leaf)) {
    throw "Inno Setup reported success but the expected installer was not found: $setup"
}

$size = (Get-Item $setup).Length
Write-Host ("Installer written: {0} ({1:N1} MiB)" -f $setup, ($size / 1MB))

if (-not $NoChecksums) {
    $checksumPath = Join-Path $OutputDirectory 'SHA256SUMS'
    $lines = Get-ChildItem -Path $OutputDirectory -File |
        Where-Object { $_.Name -ne 'SHA256SUMS' } |
        Sort-Object Name |
        ForEach-Object {
            $hash = (Get-FileHash -Path $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            "$hash  $($_.Name)"
        }

    $utf8 = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllLines($checksumPath, $lines, $utf8)
    Write-Host "Wrote $checksumPath (includes the installer)."
}
