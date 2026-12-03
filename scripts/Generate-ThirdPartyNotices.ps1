# Generates THIRD-PARTY-NOTICES.txt from the real NuGet dependency graph.
#
# The list is read from `dotnet list package --include-transitive --format json`, then each
# package's license is read from the .nuspec in the local NuGet cache. Run it after changing a
# PackageReference and commit the regenerated text file:
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Generate-ThirdPartyNotices.ps1
#
# The script never downloads a package: restore first (`dotnet restore TubeNest.sln`) so the
# cache is populated. It works with Windows PowerShell 5.1 and PowerShell 7+.

[CmdletBinding()]
param(
    [string]$Project,
    [string]$Output
)

$ErrorActionPreference = 'Stop'
$scriptRoot = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }

if (-not $Project) {
    $Project = Join-Path $scriptRoot '..\src\TubeNest\TubeNest.csproj'
}

if (-not $Output) {
    $Output = Join-Path $scriptRoot '..\THIRD-PARTY-NOTICES.txt'
}

$Project = [System.IO.Path]::GetFullPath($Project)
$Output = [System.IO.Path]::GetFullPath($Output)

$json = & dotnet list $Project package --include-transitive --format json
if ($LASTEXITCODE -ne 0) {
    throw "dotnet list package failed with exit code $LASTEXITCODE."
}

$graph = $json | ConvertFrom-Json
$packages = @()

foreach ($framework in $graph.projects[0].frameworks) {
    foreach ($package in $framework.topLevelPackages) {
        $packages += [pscustomobject]@{
            Id = $package.id
            Version = $package.resolvedVersion
            Direct = $true
        }
    }

    foreach ($package in $framework.transitivePackages) {
        $packages += [pscustomobject]@{
            Id = $package.id
            Version = $package.resolvedVersion
            Direct = $false
        }
    }
}

$packages = $packages |
    Sort-Object Id, Version -Unique |
    Sort-Object @{ Expression = { -not $_.Direct } }, Id

$nugetRoot = $env:NUGET_PACKAGES
if ([string]::IsNullOrWhiteSpace($nugetRoot)) {
    $nugetRoot = Join-Path $env:USERPROFILE '.nuget\packages'
}

# A few packages ship without a <license> or <licenseUrl> element. Keep the reason explicit
# instead of guessing silently; the fallback is limited to packages whose project is known.
$licenseFallbacks = @{
    'AvaloniaUI.DiagnosticsSupport' = 'MIT (Avalonia project; the package metadata does not declare a license)'
}

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('TubeNest third-party notices')
$lines.Add('============================')
$lines.Add('')
$lines.Add('This file lists the NuGet packages that TubeNest uses, directly and transitively,')
$lines.Add('together with the license each package declares. It was generated from the project')
$lines.Add('dependency graph on ' + (Get-Date -Format 'yyyy-MM-dd') + '.')
$lines.Add('')
$lines.Add('TubeNest itself does not yet ship a LICENSE file. The project license is an open')
$lines.Add('decision recorded in DEVELOPMENT.md; this file does not choose one.')
$lines.Add('')
$lines.Add('The packages below are used unmodified. Their full license texts are in the NuGet')
$lines.Add('package cache and at the package page listed for each entry. When redistributing a')
$lines.Add('self-contained build, keep this notice with the application.')
$lines.Add('')

$directCount = @($packages | Where-Object { $_.Direct }).Count
$transitiveCount = @($packages | Where-Object { -not $_.Direct }).Count
$lines.Add("Direct dependencies: $directCount")
$lines.Add("Transitive dependencies: $transitiveCount")
$lines.Add('')

foreach ($package in $packages) {
    $id = $package.Id
    $version = $package.Version
    $nuspec = Join-Path $nugetRoot (($id.ToLowerInvariant()) + '\' + $version + '\' + ($id.ToLowerInvariant()) + '.nuspec')

    $license = 'license not found in the NuGet cache'
    $licenseUrl = ''
    $projectUrl = ''
    $authors = ''

    if ($licenseFallbacks.ContainsKey($id)) {
        $license = $licenseFallbacks[$id]
    }

    if (Test-Path $nuspec) {
        [xml]$spec = Get-Content $nuspec
        $metadata = $spec.package.metadata

        if ($metadata.license -and $metadata.license.'#text') {
            $license = $metadata.license.'#text'
            if ($metadata.license.type -eq 'file') {
                $license = 'license file: ' + $license
            }
        }
        elseif ($metadata.licenseUrl) {
            $license = $metadata.licenseUrl
        }

        $licenseUrl = $metadata.licenseUrl
        $projectUrl = $metadata.projectUrl
        $authors = $metadata.authors
    }

    $kind = if ($package.Direct) { 'direct' } else { 'transitive' }
    $lines.Add("$id $version ($kind)")
    $lines.Add("  License: $license")
    if ($licenseUrl) { $lines.Add("  License URL: $licenseUrl") }
    if ($projectUrl) { $lines.Add("  Project: $projectUrl") }
    if ($authors) { $lines.Add("  Authors: $authors") }
    $lines.Add('')
}

$lines.Add('Runtime and platform notes')
$lines.Add('--------------------------')
$lines.Add('TubeNest is built with the .NET runtime (MIT) and Avalonia UI (MIT).')
$lines.Add('Self-contained archives also contain the .NET runtime and native SkiaSharp/HarfBuzz')
$lines.Add('libraries redistributed by their NuGet packages. Those files keep their own licenses;')
$lines.Add('the package entries above identify the versions used by this build.')
$lines.Add('')
$lines.Add('TubeNest is not affiliated with or endorsed by YouTube or Google.')

$directory = [System.IO.Path]::GetDirectoryName($Output)
if (-not (Test-Path $directory)) {
    New-Item -ItemType Directory -Path $directory | Out-Null
}

$utf8 = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllLines($Output, $lines, $utf8)
Write-Host "Wrote $Output ($directCount direct, $transitiveCount transitive packages)."
