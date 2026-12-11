<#
  Generuje własną ikonę HandDeck (ciemny kafel z turkusowym panelem "dock") jako wielorozmiarowy plik .ico (PNG-in-ICO)
  oraz PNG 512 px. Nie używa żadnych cudzych grafik.
  Użycie: powershell -File scripts\make-icon.ps1
#>
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent
$outIco = Join-Path $root 'windows\src\HandDeck.App\Assets\handdeck.ico'
$outPng = Join-Path $root 'docs\handdeck-icon-512.png'
New-Item -ItemType Directory -Force (Split-Path $outIco) | Out-Null

function New-Frame([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    $r = [int]($size * 0.22)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc(0, 0, $d, $d, 180, 90); $path.AddArc($size - $d - 1, 0, $d, $d, 270, 90)
    $path.AddArc($size - $d - 1, $size - $d - 1, $d, $d, 0, 90); $path.AddArc(0, $size - $d - 1, $d, $d, 90, 90)
    $path.CloseFigure()
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush ([System.Drawing.Point]::new(0, 0)), ([System.Drawing.Point]::new($size, $size)), ([System.Drawing.Color]::FromArgb(255, 20, 26, 38)), ([System.Drawing.Color]::FromArgb(255, 8, 11, 18))
    $g.FillPath($bg, $path)
    # górny "ekran"
    $pad = $size * 0.2
    $screen = New-Object System.Drawing.Drawing2D.LinearGradientBrush ([System.Drawing.PointF]::new($pad, $pad)), ([System.Drawing.PointF]::new($size - $pad, $size * 0.62)), ([System.Drawing.Color]::FromArgb(255, 0, 214, 190)), ([System.Drawing.Color]::FromArgb(255, 56, 132, 255))
    $sp = New-Object System.Drawing.Drawing2D.GraphicsPath
    $sx = $pad; $sy = $pad; $sw = $size - 2 * $pad; $sh = $size * 0.42; $sr = $size * 0.07
    $sp.AddArc($sx, $sy, $sr * 2, $sr * 2, 180, 90); $sp.AddArc($sx + $sw - $sr * 2, $sy, $sr * 2, $sr * 2, 270, 90)
    $sp.AddArc($sx + $sw - $sr * 2, $sy + $sh - $sr * 2, $sr * 2, $sr * 2, 0, 90); $sp.AddArc($sx, $sy + $sh - $sr * 2, $sr * 2, $sr * 2, 90, 90)
    $sp.CloseFigure()
    $g.FillPath($screen, $sp)
    # podstawka (dock)
    $dockBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 230, 238, 250))
    $dh = $size * 0.09
    $dw = $size * 0.56
    $g.FillRectangle($dockBrush, ($size - $dw) / 2, $size * 0.72, $dw, $dh)
    $nw = $size * 0.12
    $g.FillRectangle($dockBrush, ($size - $nw) / 2, $size * 0.64, $nw, $size * 0.09)
    $g.Dispose()
    return $bmp
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) {
    $b = New-Frame $s
    $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $b.Dispose()
    , $ms.ToArray()
}

$fs = [System.IO.File]::Create($outIco)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $pngs[$i].Length
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s }))); $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$len); $bw.Write([uint32]$offset)
    $offset += $len
}
foreach ($p in $pngs) { $bw.Write($p) }
$bw.Close(); $fs.Close()

$big = New-Frame 512
$big.Save($outPng, [System.Drawing.Imaging.ImageFormat]::Png)
$big.Dispose()
Write-Host "OK: $outIco ; $outPng"
