# Generates the Linux icon theme PNGs and the macOS .icns bundle from logo.png.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Generate-PlatformIcons.ps1
#
# The generated files are committed so packaging on Windows does not need macOS tools.
# On a Mac, build-macos-app.sh can regenerate the .icns with sips/iconutil as an alternative.
# The artwork's aspect ratio is preserved and centred on a transparent square canvas.

[CmdletBinding()]
param(
    [string]$Source,
    [string]$LinuxRoot,
    [string]$MacIcon
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$scriptRoot = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $scriptRoot '..'))

if (-not $Source) {
    $Source = Join-Path $repositoryRoot 'src\TubeNest\Assets\logo.png'
}

if (-not $LinuxRoot) {
    $LinuxRoot = Join-Path $repositoryRoot 'packaging\linux\icons\hicolor'
}

if (-not $MacIcon) {
    $MacIcon = Join-Path $repositoryRoot 'packaging\macos\TubeNest.icns'
}

$Source = [System.IO.Path]::GetFullPath($Source)
$LinuxRoot = [System.IO.Path]::GetFullPath($LinuxRoot)
$MacIcon = [System.IO.Path]::GetFullPath($MacIcon)

if (-not (Test-Path -LiteralPath $Source -PathType Leaf)) {
    throw "Source image not found: $Source"
}

function ConvertTo-PngBytes {
    param(
        [System.Drawing.Image]$SourceImage,
        [int]$Size
    )

    $bitmap = [System.Drawing.Bitmap]::new(
        $Size,
        $Size,
        [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)

    try {
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.Clear([System.Drawing.Color]::Transparent)
            $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
            $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality

            $scale = [Math]::Min($Size / $SourceImage.Width, $Size / $SourceImage.Height)
            $width = [int][Math]::Round($SourceImage.Width * $scale)
            $height = [int][Math]::Round($SourceImage.Height * $scale)
            $x = [int](($Size - $width) / 2)
            $y = [int](($Size - $height) / 2)
            $graphics.DrawImage($SourceImage, $x, $y, $width, $height)
        }
        finally {
            $graphics.Dispose()
        }

        $stream = [System.IO.MemoryStream]::new()
        try {
            $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
            return $stream.ToArray()
        }
        finally {
            $stream.Dispose()
        }
    }
    finally {
        $bitmap.Dispose()
    }
}

function Write-BigEndianUInt32 {
    param(
        [System.IO.BinaryWriter]$Writer,
        [UInt32]$Value
    )

    $Writer.Write([Byte](($Value -shr 24) -band 0xFF))
    $Writer.Write([Byte](($Value -shr 16) -band 0xFF))
    $Writer.Write([Byte](($Value -shr 8) -band 0xFF))
    $Writer.Write([Byte]($Value -band 0xFF))
}

$sourceImage = [System.Drawing.Image]::FromFile($Source)
try {
    # Linux icon theme: one PNG per common hicolor size.
    $linuxSizes = @(16, 24, 32, 48, 64, 128, 256, 512)
    foreach ($size in $linuxSizes) {
        $directory = Join-Path $LinuxRoot ($size.ToString() + 'x' + $size.ToString() + '\apps')
        if (-not (Test-Path $directory)) {
            New-Item -ItemType Directory -Path $directory -Force | Out-Null
        }

        $destination = Join-Path $directory 'tubenest.png'
        [System.IO.File]::WriteAllBytes($destination, (ConvertTo-PngBytes -SourceImage $sourceImage -Size $size))
    }

    # macOS ICNS: PNG-compressed entries, including the @2x variants.
    $entries = @(
        [pscustomobject]@{ Type = 'icp4'; Size = 16 },
        [pscustomobject]@{ Type = 'icp5'; Size = 32 },
        [pscustomobject]@{ Type = 'icp6'; Size = 64 },
        [pscustomobject]@{ Type = 'ic07'; Size = 128 },
        [pscustomobject]@{ Type = 'ic08'; Size = 256 },
        [pscustomobject]@{ Type = 'ic09'; Size = 512 },
        [pscustomobject]@{ Type = 'ic10'; Size = 1024 },
        [pscustomobject]@{ Type = 'ic11'; Size = 32 },
        [pscustomobject]@{ Type = 'ic12'; Size = 64 },
        [pscustomobject]@{ Type = 'ic13'; Size = 256 },
        [pscustomobject]@{ Type = 'ic14'; Size = 512 }
    )

    $pngBySize = @{}
    $totalLength = 8
    foreach ($entry in $entries) {
        if (-not $pngBySize.ContainsKey($entry.Size)) {
            $pngBySize[$entry.Size] = [byte[]](ConvertTo-PngBytes -SourceImage $sourceImage -Size $entry.Size)
        }
        $totalLength += 8 + $pngBySize[$entry.Size].Length
    }

    $macDirectory = [System.IO.Path]::GetDirectoryName($MacIcon)
    if (-not (Test-Path $macDirectory)) {
        New-Item -ItemType Directory -Path $macDirectory -Force | Out-Null
    }

    $output = [System.IO.File]::Create($MacIcon)
    try {
        $writer = [System.IO.BinaryWriter]::new($output)
        try {
            $writer.Write([System.Text.Encoding]::ASCII.GetBytes('icns'))
            Write-BigEndianUInt32 -Writer $writer -Value ([UInt32]$totalLength)

            foreach ($entry in $entries) {
                $bytes = [byte[]]$pngBySize[$entry.Size]
                $writer.Write([System.Text.Encoding]::ASCII.GetBytes($entry.Type))
                Write-BigEndianUInt32 -Writer $writer -Value ([UInt32](8 + $bytes.Length))
                $writer.Write($bytes)
            }
        }
        finally {
            $writer.Dispose()
        }
    }
    finally {
        $output.Dispose()
    }
}
finally {
    $sourceImage.Dispose()
}

Write-Host "Wrote Linux icons under $LinuxRoot and $MacIcon."
