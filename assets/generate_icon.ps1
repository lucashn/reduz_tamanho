param(
    [string]$OutputPath = "$PSScriptRoot\app.ico"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing

function New-RoundedRectPath {
    param(
        [float]$X,
        [float]$Y,
        [float]$Width,
        [float]$Height,
        [float]$Radius
    )
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $Radius * 2.0
    $path.AddArc($X, $Y, $d, $d, 180, 90)
    $path.AddArc($X + $Width - $d, $Y, $d, $d, 270, 90)
    $path.AddArc($X + $Width - $d, $Y + $Height - $d, $d, $d, 0, 90)
    $path.AddArc($X, $Y + $Height - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-IconPngBytes {
    param([int]$Size)

    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = $Size * 0.06
    $rectSize = $Size - ($pad * 2)
    $radius = $Size * 0.20

    # Fundo gradiente azul
    $bgPath = New-RoundedRectPath -X $pad -Y $pad -Width $rectSize -Height $rectSize -Radius $radius
    $p1 = New-Object System.Drawing.PointF(0, 0)
    $p2 = New-Object System.Drawing.PointF($Size, $Size)
    $c1 = [System.Drawing.Color]::FromArgb(255, 36, 118, 224)
    $c2 = [System.Drawing.Color]::FromArgb(255, 18, 66, 160)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($p1, $p2, $c1, $c2)
    $g.FillPath($bgBrush, $bgPath)

    # Moldura de filme/vídeo branca
    $vx = $Size * 0.20
    $vy = $Size * 0.24
    $vw = $Size * 0.60
    $vh = $Size * 0.42
    $videoPath = New-RoundedRectPath -X $vx -Y $vy -Width $vw -Height $vh -Radius ($Size * 0.07)
    $whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $g.FillPath($whiteBrush, $videoPath)

    # Triângulo play azul no centro da tela
    $triPoints = New-Object System.Drawing.PointF[] 3
    $triPoints[0] = New-Object System.Drawing.PointF(($Size * 0.44), ($Size * 0.34))
    $triPoints[1] = New-Object System.Drawing.PointF(($Size * 0.44), ($Size * 0.56))
    $triPoints[2] = New-Object System.Drawing.PointF(($Size * 0.62), ($Size * 0.45))
    $playBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 28, 92, 198))
    $g.FillPolygon($playBrush, $triPoints)

    # Setas de compressão (para baixo, verde claro brilhante)
    $arrowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 92, 230, 152))
    $arrowPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 92, 230, 152), [float]([Math]::Max(1.8, $Size * 0.075)))
    $arrowPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $arrowPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $arrowPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    # Chevron para baixo abaixo do quadro de vídeo
    $chPts = New-Object System.Drawing.PointF[] 3
    $chPts[0] = New-Object System.Drawing.PointF(($Size * 0.34), ($Size * 0.74))
    $chPts[1] = New-Object System.Drawing.PointF(($Size * 0.50), ($Size * 0.85))
    $chPts[2] = New-Object System.Drawing.PointF(($Size * 0.66), ($Size * 0.74))
    $g.DrawLines($arrowPen, $chPts)

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()

    $ms.Dispose()
    $arrowPen.Dispose()
    $arrowBrush.Dispose()
    $playBrush.Dispose()
    $whiteBrush.Dispose()
    $videoPath.Dispose()
    $bgBrush.Dispose()
    $bgPath.Dispose()
    $g.Dispose()
    $bmp.Dispose()

    return ,$bytes
}

$sizes = @(16, 32, 48, 256)
$entries = @()
foreach ($s in $sizes) {
    [byte[]]$pngBytes = New-IconPngBytes -Size $s
    $entries += [PSCustomObject]@{
        Size = $s
        Bytes = $pngBytes
    }
}

$outDir = Split-Path -Parent $OutputPath
if ($outDir -and -not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}

$fs = New-Object System.IO.FileStream($OutputPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR header
$bw.Write([UInt16]0)            # Reserved
$bw.Write([UInt16]1)            # Type (1 = ICO)
$bw.Write([UInt16]$entries.Count)

$offset = 6 + (16 * $entries.Count)
foreach ($entry in $entries) {
    $dim = if ($entry.Size -ge 256) { [byte]0 } else { [byte]$entry.Size }
    $bw.Write($dim)                          # Width
    $bw.Write($dim)                          # Height
    $bw.Write([byte]0)                       # Color count
    $bw.Write([byte]0)                       # Reserved
    $bw.Write([UInt16]1)                     # Planes
    $bw.Write([UInt16]32)                    # Bit count
    $bw.Write([UInt32]$entry.Bytes.Length)   # Image size in bytes
    $bw.Write([UInt32]$offset)               # Image data offset
    $offset += $entry.Bytes.Length
}

foreach ($entry in $entries) {
    $fs.Write($entry.Bytes, 0, $entry.Bytes.Length)
}

$bw.Flush()
$fs.Flush()
$bw.Dispose()
$fs.Dispose()

Write-Host ("Icone gerado em: {0} ({1:N0} bytes)" -f $OutputPath, (Get-Item $OutputPath).Length)
