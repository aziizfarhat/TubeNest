# Builds self-contained Release outputs and release archives for TubeNest.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1 -RuntimeIdentifier win-x64
#
# Outputs (all ignored by git):
#   artifacts/publish/<rid>/                 raw dotnet publish output
#   artifacts/staging/                       temporary archive staging folders
#   artifacts/releases/TubeNest-<version>-<rid>.zip       Windows and macOS raw builds
#   artifacts/releases/TubeNest-<version>-linux-x64.tar.gz
#   artifacts/releases/SHA256SUMS
#
# The version is read once from Directory.Build.props through MSBuild. No binary is
# committed. Trimming, single-file and ReadyToRun are deliberately off; see DEVELOPMENT.md.

[CmdletBinding()]
param(
    [string[]]$RuntimeIdentifier = @('win-x64', 'linux-x64', 'osx-x64', 'osx-arm64'),
    [string]$Configuration = 'Release',
    [string]$OutputRoot,
    [switch]$NoChecksums
)

$ErrorActionPreference = 'Stop'
$scriptRoot = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $scriptRoot '..'))
$project = Join-Path $repositoryRoot 'src\TubeNest\TubeNest.csproj'

if (-not $OutputRoot) {
    $OutputRoot = Join-Path $repositoryRoot 'artifacts'
}
$OutputRoot = [System.IO.Path]::GetFullPath($OutputRoot)

$supported = @('win-x64', 'linux-x64', 'osx-x64', 'osx-arm64')
foreach ($rid in $RuntimeIdentifier) {
    if ($supported -notcontains $rid) {
        throw "Unsupported runtime identifier '$rid'. Supported: $($supported -join ', ')."
    }
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$versionJson = (& dotnet msbuild $project -getProperty:Version -getProperty:AssemblyVersion) -join "`n"
if ($LASTEXITCODE -ne 0) {
    throw "Could not read the version from Directory.Build.props."
}
$version = ($versionJson | ConvertFrom-Json).Properties.Version
if ([string]::IsNullOrWhiteSpace($version)) {
    throw "The MSBuild Version property is empty."
}

$publishRoot = Join-Path $OutputRoot 'publish'
$stagingRoot = Join-Path $OutputRoot 'staging'
$releaseRoot = Join-Path $OutputRoot 'releases'
foreach ($directory in @($publishRoot, $stagingRoot, $releaseRoot)) {
    if (-not (Test-Path $directory)) {
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
    }
}

$commonFiles = @('README.md', 'THIRD-PARTY-NOTICES.txt', 'LICENSE')
foreach ($file in $commonFiles) {
    $path = Join-Path $repositoryRoot $file
    if (-not (Test-Path $path -PathType Leaf)) {
        throw "Required archive file is missing: $path"
    }
}

function Write-Utf8NoBom {
    param(
        [string]$Path,
        [string]$Text
    )

    $utf8 = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($Path, $Text, $utf8)
}

# ZipFile::CreateFromDirectory stores backslash separators on Windows, which macOS and
# Linux unzip treat as literal filename characters. Write standard forward-slash entries.
function New-ZipArchive {
    param(
        [string]$SourceDirectory,
        [string]$ArchivePath
    )

    $sourceRoot = (Resolve-Path -LiteralPath $SourceDirectory).Path.TrimEnd('\')
    $baseName = Split-Path -Leaf $sourceRoot
    $archive = [System.IO.Compression.ZipFile]::Open(
        $ArchivePath,
        [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        Get-ChildItem -LiteralPath $sourceRoot -Recurse -File | ForEach-Object {
            $relativePath = $_.FullName.Substring($sourceRoot.Length + 1).Replace('\', '/')
            [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive,
                $_.FullName,
                "$baseName/$relativePath",
                [System.IO.Compression.CompressionLevel]::Optimal)
        }
    }
    finally {
        $archive.Dispose()
    }
}

Write-Host "TubeNest $version - publishing $($RuntimeIdentifier -join ', ')"

foreach ($rid in $RuntimeIdentifier) {
    $publishDir = Join-Path $publishRoot $rid
    $stagingName = "TubeNest-$version-$rid"
    $stagingDir = Join-Path $stagingRoot $stagingName

    Remove-Item -Path $publishDir -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -Path $stagingDir -Recurse -Force -ErrorAction SilentlyContinue

    Write-Host "Publishing $rid..."
    & dotnet publish $project `
        -p:PublishProfile=$rid `
        -c $Configuration `
        -o $publishDir `
        --nologo `
        -v:minimal
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed for $rid with exit code $LASTEXITCODE."
    }

    # Symbols are not part of a release archive; native package symbols alone are ~100 MiB.
    Get-ChildItem -Path $publishDir -Recurse -File -Filter '*.pdb' |
        ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force }

    New-Item -ItemType Directory -Path $stagingDir -Force | Out-Null
    Copy-Item -Path (Join-Path $publishDir '*') -Destination $stagingDir -Recurse -Force

    foreach ($file in $commonFiles) {
        Copy-Item -Path (Join-Path $repositoryRoot $file) -Destination $publishDir -Force
        Copy-Item -Path (Join-Path $repositoryRoot $file) -Destination $stagingDir -Force
    }

    if ($rid -eq 'linux-x64') {
        Copy-Item -Path (Join-Path $repositoryRoot 'packaging\linux\tubenest.desktop') -Destination $stagingDir -Force
        Copy-Item -Path (Join-Path $repositoryRoot 'packaging\linux\install.sh') -Destination $stagingDir -Force
        Copy-Item -Path (Join-Path $repositoryRoot 'packaging\linux\icons') -Destination (Join-Path $stagingDir 'icons') -Recurse -Force
    }

    if ($rid -like 'osx-*') {
        $notice = @"
This archive is a raw cross-published build created on Windows. It is not a .app bundle and
has not been run on macOS. From a checkout of the TubeNest repository on a Mac, assemble the
bundle with:

  ./scripts/build-macos-app.sh --publish-dir <this extracted folder> --output <output folder>

See README.md and docs/PLATFORMS.md. macOS support is build-only and unverified.
"@
        Write-Utf8NoBom -Path (Join-Path $stagingDir 'README-macOS.txt') -Text $notice
    }

    $archiveName = "TubeNest-$version-$rid" + $(if ($rid -eq 'linux-x64') { '.tar.gz' } else { '.zip' })
    $archivePath = Join-Path $releaseRoot $archiveName
    Remove-Item -Path $archivePath -Force -ErrorAction SilentlyContinue

    Write-Host "Archiving $archiveName..."
    if ($rid -eq 'linux-x64') {
        & tar -czf $archivePath -C $stagingRoot $stagingName
        if ($LASTEXITCODE -ne 0) {
            throw "tar failed for $rid with exit code $LASTEXITCODE."
        }
    }
    else {
        New-ZipArchive -SourceDirectory $stagingDir -ArchivePath $archivePath

        $zipCheck = [System.IO.Compression.ZipFile]::OpenRead($archivePath)
        try {
            $badEntry = @($zipCheck.Entries | Where-Object { $_.FullName.Contains('\') })
            if ($badEntry.Count -gt 0) {
                throw "Archive $archiveName contains backslash path separators."
            }
        }
        finally {
            $zipCheck.Dispose()
        }
    }

    $size = (Get-Item $archivePath).Length
    Write-Host ("  {0} ({1:N1} MiB)" -f $archiveName, ($size / 1MB))
}

Remove-Item -Path $stagingRoot -Recurse -Force -ErrorAction SilentlyContinue

if (-not $NoChecksums) {
    $checksumPath = Join-Path $releaseRoot 'SHA256SUMS'
    $lines = Get-ChildItem -Path $releaseRoot -File |
        Where-Object { $_.Name -ne 'SHA256SUMS' } |
        Sort-Object Name |
        ForEach-Object {
            $hash = (Get-FileHash -Path $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            "$hash  $($_.Name)"
        }

    $utf8 = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllLines($checksumPath, $lines, $utf8)
    Write-Host "Wrote $checksumPath"
}

Write-Host "Done. Archives are in $releaseRoot"
