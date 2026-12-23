# Draws Windows\lens.ico from the same vector mark the app uses. Windows PowerShell 5.1.
param([string]$Out=(Join-Path (Split-Path $PSScriptRoot -Parent) 'Windows\lens.ico'))
$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path (Split-Path $PSScriptRoot -Parent) 'Windows\BrandMark.cs'))
$source+=@'
namespace Lens {
    public static class IconFile {
        // White alone disappears on a light taskbar or folder, so the file icon carries its own black tile.
        public static byte[] Draw(int size) {
            using (var image = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(image)) {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float radius = size * 0.2f, d = radius * 2, line = Math.Max(1f, size / 96f);
                using (var tile = new GraphicsPath()) {
                    float a = 0, b = size;
                    tile.AddArc(a, a, d, d, 180, 90); tile.AddArc(b - d, a, d, d, 270, 90);
                    tile.AddArc(b - d, b - d, d, d, 0, 90); tile.AddArc(a, b - d, d, d, 90, 90); tile.CloseFigure();
                    using (var edge = new SolidBrush(Color.FromArgb(58, 58, 58))) g.FillPath(edge, tile);
                }
                using (var face = new GraphicsPath()) {
                    float a = line, b = size - line, e = d - line * 2;
                    face.AddArc(a, a, e, e, 180, 90); face.AddArc(b - e, a, e, e, 270, 90);
                    face.AddArc(b - e, b - e, e, e, 0, 90); face.AddArc(a, b - e, e, e, 90, 90); face.CloseFigure();
                    using (var fill = new SolidBrush(Color.FromArgb(8, 8, 8))) g.FillPath(fill, face);
                }
                float mark = size <= 24 ? size - 3f : size * 0.76f, x = (size - mark) / 2f;
                BrandMark.Draw(g, new RectangleF(x, x - size * 0.02f, mark, mark), Color.White);
                using (var data = new System.IO.MemoryStream()) { image.Save(data, System.Drawing.Imaging.ImageFormat.Png); return data.ToArray(); }
            }
        }
    }
}
'@
Add-Type -TypeDefinition $source -ReferencedAssemblies System.Drawing
$sizes=16,20,24,32,40,48,64,128,256
$images=foreach($size in $sizes){,[Lens.IconFile]::Draw($size)}
$file=[IO.MemoryStream]::new();$w=[IO.BinaryWriter]::new($file)
$w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]$sizes.Count)
$at=6+16*$sizes.Count
for($i=0;$i -lt $sizes.Count;$i++){
    $side=[byte]($sizes[$i]%256)
    $w.Write($side);$w.Write($side);$w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]32);$w.Write([uint32]$images[$i].Length);$w.Write([uint32]$at)
    $at+=$images[$i].Length
}
foreach($image in $images){$w.Write([byte[]]$image)}
$w.Flush();[IO.File]::WriteAllBytes($Out,$file.ToArray())
"Wrote $Out, $($sizes.Count) sizes"
