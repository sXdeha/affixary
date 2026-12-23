Add-Type -AssemblyName System.Drawing
$sizes = @(16,20,24,32,40,48,64,128,256)
$images = @()
foreach ($size in $sizes) {
    $bmp = [Drawing.Bitmap]::new($size,$size)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform($size/64, $size/64)
    $p = [Drawing.Pen]::new([Drawing.Color]::White,4.8)
    $g.FillEllipse([Drawing.Brushes]::Black,3,3,58,58)
    $g.DrawArc($p,6,6,52,52,13,140)
    $g.DrawArc($p,6,6,52,52,193,140)
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddBezier(8,38,23,30,28,24,38,9)
    $path.AddBezier(38,9,37,25,40,26,56,26)
    $path.AddBezier(56,26,41,34,36,40,26,55)
    $path.AddBezier(26,55,27,39,24,38,8,38)
    $path.CloseFigure()
    $g.FillPath([Drawing.Brushes]::White,$path)
    $g.FillEllipse([Drawing.Brushes]::Black,27,27,10,10)
    $mem = [IO.MemoryStream]::new()
    $bmp.Save($mem,[Drawing.Imaging.ImageFormat]::Png)
    $images += ,$mem.ToArray()
    $g.Dispose()
    $bmp.Dispose()
    $mem.Dispose()
    $path.Dispose()
    $p.Dispose()
}
$w = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot "lens.ico")))
$w.Write([uint16]0)
$w.Write([uint16]1)
$w.Write([uint16]$sizes.Count)
$offset = 6 + 16*$sizes.Count
for ($i=0; $i -lt $sizes.Count; $i++) {
    $w.Write([byte]($sizes[$i]%256))
    $w.Write([byte]($sizes[$i]%256))
    $w.Write([uint16]0)
    $w.Write([uint16]1)
    $w.Write([uint16]32)
    $w.Write([int]$images[$i].Length)
    $w.Write([int]$offset)
    $offset += $images[$i].Length
}
foreach ($im in $images) { $w.Write([byte[]]$im) }
$w.Dispose()
