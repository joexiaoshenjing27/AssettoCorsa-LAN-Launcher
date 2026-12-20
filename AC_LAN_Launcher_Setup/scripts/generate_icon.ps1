# Generates AC_LAN_Launcher_Setup/assets/app.ico (multi-size PNG-in-ICO)
# matching the v3.0.0 Pit-Wall Graphite brand emblem in ui/src/App.tsx.
param(
    [string]$OutIco = "",
    [string]$PreviewPng = ""
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$setupDir = Split-Path -Parent $scriptDir
if ([string]::IsNullOrWhiteSpace($OutIco)) {
    $OutIco = Join-Path $setupDir "assets\app.ico"
}
$outDir = Split-Path -Parent $OutIco
if (-not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
}

function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2.0
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Render-IconPngBytes([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)

        # Outer padding so rounded square sits cleanly on Windows 11 Start Menu & Taskbar
        $pad = [float]($size * 0.04)
        if ($size -le 24) { $pad = 0.5 }
        $boxW = [float]$size - ($pad * 2.0)
        $radius = [float]($boxW * 0.22)

        # Matte Graphite rounded square (#19191B)
        $bgPath = New-RoundedRectPath $pad $pad $boxW $boxW $radius
        $bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 25, 25, 27))
        $g.FillPath($bgBrush, $bgPath)

        # Subtle top-to-bottom neutral tone step inside graphite (#232325 -> #161618)
        $gradRect = New-Object System.Drawing.RectangleF($pad, $pad, $boxW, $boxW)
        $gradBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            $gradRect,
            [System.Drawing.Color]::FromArgb(255, 35, 35, 37),
            [System.Drawing.Color]::FromArgb(255, 20, 20, 22),
            90.0
        )
        $g.FillPath($gradBrush, $bgPath)

        # Crisp 8-14% hairline border so icon reads clearly on both Dark and Light Windows themes
        $borderWidth = [Math]::Max(1.0, [float]($size * 0.025))
        $inset = $pad + ($borderWidth * 0.5)
        $innerW = $boxW - $borderWidth
        $innerR = [Math]::Max(2.0, $radius - ($borderWidth * 0.5))
        $borderPath = New-RoundedRectPath $inset $inset $innerW $innerW $innerR
        $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(46, 237, 237, 237), $borderWidth)
        $g.DrawPath($borderPen, $borderPath)

        # Map the exact 14x14 brand glyph from App.tsx into the padded inner canvas
        $glyphMargin = [float]($size * 0.16)
        $glyphScale = ([float]$size - ($glyphMargin * 2.0)) / 14.0

        # Primary slash (Chalk White #EDEDED): (2,11.5) -> (6.5,2.5) -> (9,2.5) -> (4.5,11.5)
        $ptsWhite = [System.Drawing.PointF[]]@(
            (New-Object System.Drawing.PointF(($glyphMargin + 2.0 * $glyphScale), ($glyphMargin + 11.5 * $glyphScale))),
            (New-Object System.Drawing.PointF(($glyphMargin + 6.5 * $glyphScale), ($glyphMargin + 2.5 * $glyphScale))),
            (New-Object System.Drawing.PointF(($glyphMargin + 9.0 * $glyphScale), ($glyphMargin + 2.5 * $glyphScale))),
            (New-Object System.Drawing.PointF(($glyphMargin + 4.5 * $glyphScale), ($glyphMargin + 11.5 * $glyphScale)))
        )
        $whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 237, 237, 237))
        $g.FillPolygon($whiteBrush, $ptsWhite)

        # Secondary apex slash (Racing Red #D91B42): (7.5,11.5) -> (10.2,6) -> (12.2,6) -> (9.5,11.5)
        $ptsRed = [System.Drawing.PointF[]]@(
            (New-Object System.Drawing.PointF(($glyphMargin + 7.5 * $glyphScale), ($glyphMargin + 11.5 * $glyphScale))),
            (New-Object System.Drawing.PointF(($glyphMargin + 10.2 * $glyphScale), ($glyphMargin + 6.0 * $glyphScale))),
            (New-Object System.Drawing.PointF(($glyphMargin + 12.2 * $glyphScale), ($glyphMargin + 6.0 * $glyphScale))),
            (New-Object System.Drawing.PointF(($glyphMargin + 9.5 * $glyphScale), ($glyphMargin + 11.5 * $glyphScale)))
        )
        $redBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 217, 27, 66))
        $g.FillPolygon($redBrush, $ptsRed)

        $whiteBrush.Dispose()
        $redBrush.Dispose()
        $borderPen.Dispose()
        $borderPath.Dispose()
        $gradBrush.Dispose()
        $bgBrush.Dispose()
        $bgPath.Dispose()

        $ms = New-Object System.IO.MemoryStream
        try {
            $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
            return $ms.ToArray()
        } finally {
            $ms.Dispose()
        }
    } finally {
        $g.Dispose()
        $bmp.Dispose()
    }
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$frames = @()
foreach ($s in $sizes) {
    $bytes = Render-IconPngBytes $s
    $frames += [PSCustomObject]@{ Size = $s; Bytes = $bytes }
}

if (-not [string]::IsNullOrWhiteSpace($PreviewPng)) {
    $pDir = Split-Path -Parent $PreviewPng
    if (-not (Test-Path $pDir)) { New-Item -ItemType Directory -Force -Path $pDir | Out-Null }
    $lastFrame = $frames[$frames.Count - 1]
    [System.IO.File]::WriteAllBytes($PreviewPng, $lastFrame.Bytes)
}

# Assemble standard Windows ICO header + directory + PNG payloads
$fs = New-Object System.IO.FileStream($OutIco, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
$bw = New-Object System.IO.BinaryWriter($fs)
try {
    # ICONDIR: Reserved(0), Type(1=ICO), Count
    $bw.Write([UInt16]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]$frames.Count)

    $offset = 6 + (16 * $frames.Count)
    foreach ($f in $frames) {
        $w = if ($f.Size -ge 256) { [byte]0 } else { [byte]$f.Size }
        $h = if ($f.Size -ge 256) { [byte]0 } else { [byte]$f.Size }
        $bw.Write($w)                    # Width
        $bw.Write($h)                    # Height
        $bw.Write([byte]0)               # ColorCount
        $bw.Write([byte]0)               # Reserved
        $bw.Write([UInt16]1)             # Planes
        $bw.Write([UInt16]32)            # BitCount
        $bw.Write([UInt32]$f.Bytes.Length) # BytesInRes
        $bw.Write([UInt32]$offset)       # ImageOffset
        $offset += $f.Bytes.Length
    }

    foreach ($f in $frames) {
        [byte[]]$payload = $f.Bytes
        $bw.Write($payload, 0, $payload.Length)
    }
} finally {
    $bw.Dispose()
    $fs.Dispose()
}

Write-Output ("Generated ICO: " + $OutIco + " (" + (Get-Item $OutIco).Length + " bytes, " + $frames.Count + " sizes)")
