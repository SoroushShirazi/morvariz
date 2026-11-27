#Requires -Version 5.1
<#
.SYNOPSIS
  Generates the Morvariz tooth icon (.ico) used by local shortcuts.

.DESCRIPTION
  Draws the Morvariz mark — a white pearl-cradling molar on the brand-blue
  tile — at several sizes and packs the PNG images into a multi-resolution
  Windows .ico file. No external tools are required (System.Drawing ships
  with Windows PowerShell).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/local/New-ToothIcon.ps1
#>
[CmdletBinding()]
param(
  [string]$OutputPath = ''
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
  $OutputPath = Join-Path $PSScriptRoot 'assets/dentallab.ico'
}
$outDir = Split-Path -Parent $OutputPath
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

function New-RoundedRectPath([single]$width, [single]$height, [single]$radius) {
  $path = New-Object System.Drawing.Drawing2D.GraphicsPath
  $d = $radius * 2
  $path.AddArc(0, 0, $d, $d, 180, 90)
  $path.AddArc($width - $d, 0, $d, $d, 270, 90)
  $path.AddArc($width - $d, $height - $d, $d, $d, 0, 90)
  $path.AddArc(0, $height - $d, $d, $d, 90, 90)
  $path.CloseFigure()
  return $path
}

function New-ToothPng([int]$size) {
  $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  try {
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    # Brand tile: deep blue vertical gradient with a soft top-left glow.
    $rect = New-Object System.Drawing.Rectangle(0, 0, $size, $size)
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
      $rect,
      [System.Drawing.Color]::FromArgb(255, 45, 108, 255),
      [System.Drawing.Color]::FromArgb(255, 15, 43, 140),
      [System.Drawing.Drawing2D.LinearGradientMode]::Vertical)
    $radius = [single]($size * 0.22)
    $tile = New-RoundedRectPath $size $size $radius
    $g.FillPath($bg, $tile)

    $glowRect = New-Object System.Drawing.RectangleF(0, 0, [single]($size * 0.9), [single]($size * 0.9))
    $glow = New-Object System.Drawing.Drawing2D.GraphicsPath
    $glow.AddEllipse($glowRect)
    $glowBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush($glow)
    $glowBrush.CenterColor = [System.Drawing.Color]::FromArgb(70, 255, 255, 255)
    $glowBrush.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 255, 255, 255))
    $g.FillPath($glowBrush, $glow)

    # Draw the tooth in its own 100x100 space, fitted into the tile.
    $boxX = [single]($size * 0.18)
    $boxY = [single]($size * 0.11)
    $scaleX = [single](($size * 0.64) / 100.0)
    $scaleY = [single](($size * 0.78) / 100.0)
    $g.TranslateTransform($boxX, $boxY)
    $g.ScaleTransform($scaleX, $scaleY)

    # Build the Morvariz molar path directly from the SVG-like geometry.
    # Same symmetric pearl-cradling figure as the web BrandGlyph (32-grid,
    # scaled x3.125 into this 100x100 space).
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.StartFigure()
    $path.AddBezier(29.7, 26.6, 29.7, 21.9, 33.4, 18.8, 37.8, 19.4)
    $path.AddBezier(37.8, 19.4, 41.9, 20.0, 43.8, 22.8, 46.9, 22.8)
    $path.AddLine(46.9, 22.8, 53.1, 22.8)
    $path.AddBezier(53.1, 22.8, 56.3, 22.8, 58.1, 20.0, 62.2, 19.4)
    $path.AddBezier(62.2, 19.4, 66.6, 18.8, 70.3, 21.9, 70.3, 26.6)
    $path.AddBezier(70.3, 26.6, 70.3, 33.8, 68.1, 37.2, 67.2, 43.8)
    $path.AddBezier(67.2, 43.8, 66.3, 50.6, 65.3, 64.1, 60.3, 64.1)
    $path.AddBezier(60.3, 64.1, 56.3, 64.1, 56.9, 53.8, 50.0, 53.8)
    $path.AddBezier(50.0, 53.8, 43.1, 53.8, 43.8, 64.1, 39.7, 64.1)
    $path.AddBezier(39.7, 64.1, 34.7, 64.1, 33.8, 50.6, 32.8, 43.8)
    $path.AddBezier(32.8, 43.8, 31.9, 37.2, 29.7, 33.8, 29.7, 26.6)
    $path.CloseFigure()

    # Subtle drop shadow, then the tooth with a cool white gradient.
    $shadowMatrix = New-Object System.Drawing.Drawing2D.Matrix
    $shadowMatrix.Translate(0, [single]1.8)
    $shadowPath = $path.Clone()
    $shadowPath.Transform($shadowMatrix)
    $shadowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(55, 0, 10, 40))
    $g.FillPath($shadowBrush, $shadowPath)
    $shadowBrush.Dispose()
    $shadowPath.Dispose()
    $shadowMatrix.Dispose()

    $toothRect = New-Object System.Drawing.RectangleF(0, 0, 100, 100)
    $toothBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
      $toothRect,
      [System.Drawing.Color]::White,
      [System.Drawing.Color]::FromArgb(255, 221, 235, 255),
      [System.Drawing.Drawing2D.LinearGradientMode]::Vertical)
    $g.FillPath($toothBrush, $path)
    $toothBrush.Dispose()
    $path.Dispose()

    # Pearl cradled at the lower right of the crown — the Morvariz motif.
    $pearlBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $g.FillEllipse($pearlBrush, 61.6, 61.6, 21.0, 21.0)
    $pearlBrush.Dispose()

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()
    $ms.Dispose()
    Write-Output -NoEnumerate $bytes
  }
  finally {
    $g.Dispose()
    $bmp.Dispose()
  }
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$images = New-Object 'System.Collections.Generic.List[byte[]]'
foreach ($size in $sizes) {
  $images.Add((New-ToothPng $size))
  Write-Host "  rendered ${size}x${size}"
}

# ICO container: header + one 16-byte directory entry per image + PNG payloads.
$stream = [System.IO.File]::Create($OutputPath)
$writer = New-Object System.IO.BinaryWriter($stream)
try {
  $writer.Write([uint16]0)
  $writer.Write([uint16]1)
  $writer.Write([uint16]$images.Count)
  $offset = 6 + (16 * $images.Count)
  for ($i = 0; $i -lt $images.Count; $i++) {
    $size = $sizes[$i]
    $dim = if ($size -ge 256) { 0 } else { $size }
    $writer.Write([byte]$dim)
    $writer.Write([byte]$dim)
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$images[$i].Length)
    $writer.Write([uint32]$offset)
    $offset += $images[$i].Length
  }
  foreach ($image in $images) { $writer.Write([byte[]]$image) }
}
finally {
  $writer.Dispose()
  $stream.Dispose()
}

# A 256px PNG preview next to the icon (handy for docs/review).
$previewPath = [System.IO.Path]::ChangeExtension($OutputPath, '.png')
[System.IO.File]::WriteAllBytes($previewPath, $images[$images.Count - 1])

Write-Host ''
Write-Host "Icon written: $OutputPath" -ForegroundColor Green
Write-Host "Preview:      $previewPath"
