#Requires -Version 7
<#
.SYNOPSIS
Renders the KelpieMCPServer application and tray icon (assets/kelpie-mcp.ico).

.DESCRIPTION
Draws the icon with System.Drawing at each Windows icon size and packs the frames into one ICO file.
Frames up to 64 px are stored as 32-bit DIBs for compatibility with GDI+; the 256 px frame is PNG.
Run from the repository root on Windows. Optional -PreviewDirectory writes each frame as PNG for review.
#>
param(
    [string]$OutputPath = (Join-Path $PSScriptRoot '..\assets\kelpie-mcp.ico'),
    [string]$PreviewDirectory = ''
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-RoundedRectanglePath([System.Drawing.RectangleF]$rect, [float]$radius) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Add-Frond([System.Drawing.Graphics]$g, [float]$s, [float]$baseX, [float]$height, [float]$sway, [float]$width, [System.Drawing.Color]$color) {
    # A kelp frond: a tapering wavy stalk drawn as a filled band between two offset Bezier curves.
    $bottom = 0.90 * $s
    $top = $bottom - $height * $s
    $w = [Math]::Max($width * $s, 1.0)
    $p = [System.Drawing.PointF]
    $left = @(
        (New-Object $p ($baseX * $s - $w / 2), $bottom),
        (New-Object $p (($baseX + $sway) * $s - $w / 2), ($bottom - $height * $s * 0.35)),
        (New-Object $p (($baseX - $sway) * $s - $w / 3), ($bottom - $height * $s * 0.70)),
        (New-Object $p (($baseX + $sway * 0.5) * $s), $top)
    )
    $right = @(
        (New-Object $p (($baseX + $sway * 0.5) * $s), $top),
        (New-Object $p (($baseX - $sway) * $s + $w / 3), ($bottom - $height * $s * 0.70)),
        (New-Object $p (($baseX + $sway) * $s + $w / 2), ($bottom - $height * $s * 0.35)),
        (New-Object $p ($baseX * $s + $w / 2), $bottom)
    )
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddBezier($left[0], $left[1], $left[2], $left[3])
    $path.AddBezier($right[0], $right[1], $right[2], $right[3])
    $path.CloseFigure()
    $brush = New-Object System.Drawing.SolidBrush $color
    $g.FillPath($brush, $path)
    $brush.Dispose(); $path.Dispose()
}

function New-IconFrame([int]$size) {
    $bitmap = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = [float]$size

    # Deep-water tile.
    $inset = [Math]::Max(0.5, $s * 0.03)
    $rect = New-Object System.Drawing.RectangleF $inset, $inset, ($s - 2 * $inset), ($s - 2 * $inset)
    $tile = New-RoundedRectanglePath $rect ($s * 0.22)
    $top = [System.Drawing.Color]::FromArgb(255, 14, 116, 144)
    $bottom = [System.Drawing.Color]::FromArgb(255, 8, 47, 73)
    $gradient = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, $top, $bottom, 90.0
    $g.FillPath($gradient, $tile)
    $gradient.Dispose()

    # Kelp fronds; fewer and wider at small sizes so they stay legible.
    $dark = [System.Drawing.Color]::FromArgb(255, 34, 160, 90)
    $light = [System.Drawing.Color]::FromArgb(255, 132, 222, 120)
    if ($size -le 20) {
        Add-Frond $g $s 0.36 0.66 0.10 0.20 $dark
        Add-Frond $g $s 0.62 0.74 -0.10 0.20 $light
    } else {
        Add-Frond $g $s 0.28 0.56 0.08 0.13 $dark
        Add-Frond $g $s 0.50 0.72 -0.09 0.15 $light
        Add-Frond $g $s 0.72 0.50 0.07 0.12 $dark
    }

    # Two rising bubbles from 32 px upward.
    if ($size -ge 32) {
        $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(220, 224, 247, 250)), ([Math]::Max(1.0, $s * 0.035))
        $g.DrawEllipse($pen, $s * 0.70, $s * 0.16, $s * 0.11, $s * 0.11)
        $g.DrawEllipse($pen, $s * 0.60, $s * 0.31, $s * 0.07, $s * 0.07)
        $pen.Dispose()
    }

    # Thin rim keeps the tile visible on dark taskbars.
    $rim = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(90, 255, 255, 255)), ([Math]::Max(1.0, $s / 64))
    $g.DrawPath($rim, $tile)
    $rim.Dispose(); $tile.Dispose(); $g.Dispose()
    return $bitmap
}

function ConvertTo-DibBytes([System.Drawing.Bitmap]$bitmap) {
    # BITMAPINFOHEADER + bottom-up BGRA pixels + 1-bit AND mask (all zero; alpha carries transparency).
    $size = $bitmap.Width
    $stream = New-Object System.IO.MemoryStream
    $writer = New-Object System.IO.BinaryWriter $stream
    $writer.Write([int]40); $writer.Write([int]$size); $writer.Write([int]($size * 2))
    $writer.Write([int16]1); $writer.Write([int16]32); $writer.Write([int]0)
    $maskStride = [int]([Math]::Ceiling($size / 32.0) * 4)
    $writer.Write([int]($size * $size * 4 + $maskStride * $size))
    $writer.Write([int]0); $writer.Write([int]0); $writer.Write([int]0); $writer.Write([int]0)
    for ($y = $size - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $size; $x++) {
            $c = $bitmap.GetPixel($x, $y)
            $writer.Write([byte]$c.B); $writer.Write([byte]$c.G); $writer.Write([byte]$c.R); $writer.Write([byte]$c.A)
        }
    }
    $writer.Write((New-Object byte[] ($maskStride * $size)))
    $writer.Flush()
    return ,([byte[]]$stream.ToArray())
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$frames = foreach ($size in $sizes) {
    $bitmap = New-IconFrame $size
    if ($PreviewDirectory) {
        New-Item -ItemType Directory -Force -Path $PreviewDirectory | Out-Null
        $bitmap.Save((Join-Path $PreviewDirectory "kelpie-mcp-$size.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    }
    if ($size -eq 256) {
        $png = New-Object System.IO.MemoryStream
        $bitmap.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
        $bytes = $png.ToArray()
    } else {
        $bytes = ConvertTo-DibBytes $bitmap
    }
    $bitmap.Dispose()
    [pscustomobject]@{ Size = $size; Bytes = [byte[]]$bytes }
}

$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $dimension = if ($f.Size -ge 256) { 0 } else { $f.Size }
    $w.Write([byte]$dimension); $w.Write([byte]$dimension); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$f.Bytes.Length); $w.Write([int]$offset)
    $offset += $f.Bytes.Length
}
foreach ($f in $frames) { $w.Write([byte[]]$f.Bytes, 0, $f.Bytes.Length) }
$w.Flush()
$target = [System.IO.Path]::GetFullPath($OutputPath)
New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
[System.IO.File]::WriteAllBytes($target, $out.ToArray())
"Icon written: $target ($($frames.Count) frames)"
