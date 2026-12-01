# Generates the Windows executable icon (src/TubeNest/Assets/logo.ico) from logo.png.
#
# The source artwork stays untouched; this script only resamples it into the four sizes
# Windows uses (16, 32, 48 and 256 px) and writes them as PNG-compressed ICO entries.
# Run it from anywhere after replacing logo.png:
#
#   powershell -ExecutionPolicy Bypass -File scripts/Generate-AppIcon.ps1
#
# The generated .ico is committed, so a normal build does not need to run this script.
# Linux icon sets and the macOS .icns bundle are handled in Phase 10.

[CmdletBinding()]
param(
    [string]$Source,
    [string]$Destination
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$scriptRoot = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
if (-not $Source) {
    $Source = Join-Path $scriptRoot '..\src\TubeNest\Assets\logo.png'
}

if (-not $Destination) {
    $Destination = Join-Path $scriptRoot '..\src\TubeNest\Assets\logo.ico'
}

$Source = [System.IO.Path]::GetFullPath($Source)
$Destination = [System.IO.Path]::GetFullPath($Destination)

if (-not (Test-Path -LiteralPath $Source -PathType Leaf)) {
    throw "Source image not found: $Source"
}

$sizes = @(16, 32, 48, 256)
$sourceImage = [System.Drawing.Image]::FromFile($Source)
$entries = [System.Collections.Generic.List[object]]::new()

try {
    foreach ($size in $sizes) {
        $bitmap = [System.Drawing.Bitmap]::new(
            $size,
            $size,
            [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)

        try {
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            try {
                $graphics.Clear([System.Drawing.Color]::Transparent)
                $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
                $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality

                # Keep the artwork's 828x834 aspect ratio, centred on a square canvas.
                $scale = [Math]::Min($size / $sourceImage.Width, $size / $sourceImage.Height)
                $width = [int][Math]::Round($sourceImage.Width * $scale)
                $height = [int][Math]::Round($sourceImage.Height * $scale)
                $x = [int](($size - $width) / 2)
                $y = [int](($size - $height) / 2)
                $graphics.DrawImage($sourceImage, $x, $y, $width, $height)
            }
            finally {
                $graphics.Dispose()
            }

            $stream = [System.IO.MemoryStream]::new()
            try {
                $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
                $entries.Add([pscustomobject]@{
                    Size = $size
                    Bytes = $stream.ToArray()
                })
            }
            finally {
                $stream.Dispose()
            }
        }
        finally {
            $bitmap.Dispose()
        }
    }
}
finally {
    $sourceImage.Dispose()
}

# ICO layout: 6-byte header, one 16-byte directory entry per image, then the image bytes.
$output = [System.IO.File]::Create($Destination)
try {
    $writer = [System.IO.BinaryWriter]::new($output)
    try {
        $writer.Write([UInt16]0)             # reserved
        $writer.Write([UInt16]1)             # type: icon
        $writer.Write([UInt16]$entries.Count)

        $offset = 6 + (16 * $entries.Count)
        foreach ($entry in $entries) {
            # 0 means 256 in the ICO directory.
            $dimension = if ($entry.Size -ge 256) { 0 } else { $entry.Size }
            $writer.Write([Byte]$dimension)  # width
            $writer.Write([Byte]$dimension)  # height
            $writer.Write([Byte]0)           # colour count
            $writer.Write([Byte]0)           # reserved
            $writer.Write([UInt16]1)         # colour planes
            $writer.Write([UInt16]32)        # bits per pixel
            $writer.Write([UInt32]$entry.Bytes.Length)
            $writer.Write([UInt32]$offset)
            $offset += $entry.Bytes.Length
        }

        foreach ($entry in $entries) {
            $writer.Write($entry.Bytes)
        }
    }
    finally {
        $writer.Dispose()
    }
}
finally {
    $output.Dispose()
}

Write-Host "Wrote $Destination ($($entries.Count) sizes: $($sizes -join ', '))."
