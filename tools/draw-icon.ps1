# Draws the app icon, a runway in perspective on a dark plate, into src/AddonManager.App/app.ico (#48).
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-Brush([string]$Color) { [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($Color)) }

# All shapes are drawn in a 256 x 256 space.
function Add-Polygon($g, $brush, [double[]]$xy) {
    $points = for ($i = 0; $i -lt $xy.Count; $i += 2) { [Drawing.PointF]::new($xy[$i], $xy[$i + 1]) }
    $g.FillPolygon($brush, [Drawing.PointF[]]$points)
}

function Get-Png([int]$Size) {
    $bitmap = [Drawing.Bitmap]::new($Size, $Size)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.ScaleTransform($Size / 256, $Size / 256)

    $plate = [Drawing.Drawing2D.GraphicsPath]::new()
    foreach ($corner in @(@(8, 8, 180), @(152, 8, 270), @(152, 152, 0), @(8, 152, 90))) { $plate.AddArc($corner[0], $corner[1], 96, 96, $corner[2], 90) }
    $plate.CloseFigure()
    $g.FillPath((New-Brush '#20262B'), $plate)

    $asphalt = New-Brush '#59636B'
    $edge = New-Brush '#7BCFA6'
    $paint = New-Brush '#FFFFFF'
    Add-Polygon $g $asphalt @(108, 40, 148, 40, 218, 224, 38, 224)
    Add-Polygon $g $edge @(100, 40, 108, 40, 38, 224, 20, 224)
    Add-Polygon $g $edge @(148, 40, 156, 40, 236, 224, 218, 224)

    if ($Size -ge 32) {
        # Centre line, then the threshold bars.
        Add-Polygon $g $paint @(126, 52, 130, 52, 131, 74, 125, 74)
        Add-Polygon $g $paint @(125, 90, 131, 90, 133, 122, 123, 122)
        Add-Polygon $g $paint @(123, 140, 133, 140, 135, 172, 121, 172)
        foreach ($x in 58, 86, 154, 182) { Add-Polygon $g $paint @(($x + 4), 188, ($x + 18), 188, ($x + 18), 212, $x, 212) }
    }
    else {
        # At 16 and 24 px only one broad line survives.
        Add-Polygon $g $paint @(122, 72, 134, 72, 142, 200, 114, 200)
    }

    $stream = [IO.MemoryStream]::new()
    $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $bitmap.Dispose()
    , $stream.ToArray()
}

# An .ico is a header, one 16-byte entry per size, then the PNG images.
$sizes = 16, 24, 32, 48, 64, 128, 256
$images = foreach ($size in $sizes) { , (Get-Png $size) }
$ico = [IO.MemoryStream]::new()
$w = [IO.BinaryWriter]::new($ico)
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $side = [byte]($sizes[$i] % 256)
    $w.Write($side); $w.Write($side); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset)
    $offset += $images[$i].Length
}

foreach ($image in $images) { $w.Write([byte[]]$image) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '..\src\AddonManager.App\app.ico'), $ico.ToArray())
if ($args.Count) { [IO.File]::WriteAllBytes($args[0], (Get-Png 256)) }
