# Launches the published Windows build with an isolated temporary data folder, verifies that
# it stays alive, checks the log and the packaged icon/assets, then closes it.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/smoke-test.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/smoke-test.ps1 -PublishDirectory artifacts/publish/win-x64
#
# Visual checks of the real window remain the owner's job: this is a process/log/package
# smoke test, not a substitute for launching the app on a desktop.
#
# TUBENEST_DATA_DIR is read by AppDataPaths and is set only for the child process. The owner's
# real %APPDATA%\TubeNest profile is never opened or written by this script.

[CmdletBinding()]
param(
    [string]$PublishDirectory,
    [int]$StartupTimeoutSeconds = 20,
    [int]$StayAliveSeconds = 4
)

$ErrorActionPreference = 'Stop'
$scriptRoot = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $scriptRoot '..'))

if (-not $PublishDirectory) {
    $PublishDirectory = Join-Path $repositoryRoot 'artifacts\publish\win-x64'
}
$PublishDirectory = [System.IO.Path]::GetFullPath($PublishDirectory)

$exe = Join-Path $PublishDirectory 'TubeNest.exe'
$dll = Join-Path $PublishDirectory 'TubeNest.dll'
$notices = Join-Path $PublishDirectory 'THIRD-PARTY-NOTICES.txt'

if (-not (Test-Path $exe -PathType Leaf)) {
    throw "Published executable not found: $exe"
}
if (-not (Test-Path $dll -PathType Leaf)) {
    throw "Published assembly not found: $dll"
}
if (-not (Test-Path $notices -PathType Leaf)) {
    throw "Third-party notices not found in the publish folder: $notices"
}

$versionJson = (& dotnet msbuild (Join-Path $repositoryRoot 'src\TubeNest\TubeNest.csproj') -getProperty:Version -getProperty:AssemblyVersion) -join "`n"
if ($LASTEXITCODE -ne 0) {
    throw "Could not read the version from Directory.Build.props."
}
$version = ($versionJson | ConvertFrom-Json).Properties.Version

$dataDirectory = Join-Path $env:TEMP ('tubenest-smoke-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dataDirectory -Force | Out-Null
$logPath = Join-Path $dataDirectory 'tubenest.log'
$previousOverride = $env:TUBENEST_DATA_DIR
$process = $null
$failure = $null

try {
    $env:TUBENEST_DATA_DIR = $dataDirectory
    $process = Start-Process -FilePath $exe -PassThru

    $deadline = (Get-Date).AddSeconds($StartupTimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if ($process.HasExited) { break }
        if (Test-Path $logPath) { break }
        Start-Sleep -Milliseconds 250
    }

    if ($process.HasExited) {
        throw "TubeNest exited during startup with code $($process.ExitCode)."
    }

    Start-Sleep -Seconds $StayAliveSeconds
    if ($process.HasExited) {
        throw "TubeNest exited $StayAliveSeconds seconds after startup with code $($process.ExitCode)."
    }

    if (-not (Test-Path $logPath)) {
        throw "Startup log was not created in the isolated data directory: $logPath"
    }

    $log = Get-Content -Path $logPath -Raw
    if ($log -notmatch '\[startup\].*TubeNest ' + [regex]::Escape($version) + ' starting') {
        throw "The startup log does not contain the expected version line.`n$log"
    }
    if ($log -match '\[error\]|Unhandled|Save failed') {
        throw "The startup log contains an error.`n$log"
    }

    Add-Type -AssemblyName System.Drawing
    $icon = [System.Drawing.Icon]::ExtractAssociatedIcon($exe)
    if ($null -eq $icon -or $icon.Width -le 0 -or $icon.Height -le 0) {
        throw "The published executable does not expose an application icon."
    }
    $iconSize = "$($icon.Width)x$($icon.Height)"
    $icon.Dispose()

    # Avalonia resources are embedded in the assembly. This is a light presence check; the
    # actual window is checked by the owner on a real desktop.
    $dllText = [System.Text.Encoding]::UTF8.GetString([System.IO.File]::ReadAllBytes($dll))
    foreach ($asset in @('logo.png', 'logo_name.png')) {
        if (-not $dllText.Contains($asset)) {
            throw "Expected asset name '$asset' was not found in TubeNest.dll."
        }
    }

    [pscustomobject]@{
        Version = $version
        ProcessId = $process.Id
        Alive = (-not $process.HasExited)
        DataDirectory = $dataDirectory
        Log = $log.Trim()
        Icon = $iconSize
        Notices = (Test-Path $notices)
    } | Format-List

    Write-Host "Smoke test passed. Visual checks of the real window remain the owner's job."
}
catch {
    $failure = $_
}
finally {
    if ($process -and -not $process.HasExited) {
        $null = $process.CloseMainWindow()
        if (-not $process.WaitForExit(5000)) {
            Stop-Process -Id $process.Id -Force
        }
    }

    $env:TUBENEST_DATA_DIR = $previousOverride

    if ($failure) {
        Write-Host "Smoke data kept for inspection: $dataDirectory" -ForegroundColor Yellow
    }
    else {
        Remove-Item -Path $dataDirectory -Recurse -Force -ErrorAction SilentlyContinue
    }
}

if ($failure) {
    throw $failure
}
