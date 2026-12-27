param(
    [string]$Output = (Join-Path $PSScriptRoot '..\assets\fuchi.ico'),
    [string]$Preview = (Join-Path $PSScriptRoot '..\docs\icon-256.png')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-RoundedPath {
    param([System.Drawing.RectangleF]$Rect, [single]$Radius)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $diameter = [single]($Radius * 2)
    $arc = New-Object System.Drawing.RectangleF($Rect.X, $Rect.Y, $diameter, $diameter)
    $path.AddArc($arc, 180, 90)
    $arc.X = $Rect.Right - $diameter
    $path.AddArc($arc, 270, 90)
    $arc.Y = $Rect.Bottom - $diameter
    $path.AddArc($arc, 0, 90)
    $arc.X = $Rect.X
    $path.AddArc($arc, 90, 90)
    $path.CloseFigure()
    return $path
}

function Get-PngBytes {
    param([System.Drawing.Bitmap]$Bitmap)
    $stream = New-Object System.IO.MemoryStream
    $Bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $stream.ToArray()
    $stream.Dispose()
    return ,$bytes
}

function Set-HighQuality {
    param([System.Drawing.Graphics]$Graphics)
    $Graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $Graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $Graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $Graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $Graphics.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
}

$master = New-Object System.Drawing.Bitmap(256, 256, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$master.SetResolution(96, 96)
$g = [System.Drawing.Graphics]::FromImage($master)
Set-HighQuality $g
$g.Clear([System.Drawing.Color]::Transparent)

$moss = [System.Drawing.Color]::FromArgb(53, 87, 75)
$cream = [System.Drawing.Color]::FromArgb(255, 247, 230)
$accent = [System.Drawing.Color]::FromArgb(192, 78, 50)

$bounds = New-Object System.Drawing.RectangleF(8, 8, 240, 240)
$path = New-RoundedPath $bounds 58
$brush = New-Object System.Drawing.SolidBrush($moss)
$g.FillPath($brush, $path)

# 内圈极细的奶白描边，让小尺寸也有层次。
$ringPath = New-RoundedPath (New-Object System.Drawing.RectangleF(20, 20, 216, 216)) 47
$ringPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(36, 255, 247, 230), 3)
$g.DrawPath($ringPen, $ringPath)

$installed = New-Object System.Drawing.Text.InstalledFontCollection
$names = @($installed.Families | ForEach-Object { $_.Name })
$familyName = @('STKaiti', 'KaiTi', 'FangSong', 'Microsoft YaHei') | Where-Object { $names -contains $_ } | Select-Object -First 1
if (-not $familyName) { $familyName = [System.Drawing.FontFamily]::GenericSansSerif.Name }
$glyphFont = New-Object System.Drawing.Font($familyName, [single]138, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
$format = New-Object System.Drawing.StringFormat
$format.Alignment = [System.Drawing.StringAlignment]::Center
$format.LineAlignment = [System.Drawing.StringAlignment]::Center
$format.FormatFlags = [System.Drawing.StringFormatFlags]::NoWrap
$format.SetMeasurableCharacterRanges(@([System.Drawing.CharacterRange]::new(0, 1)))
$glyphBrush = New-Object System.Drawing.SolidBrush($cream)
$glyphRect = New-Object System.Drawing.RectangleF(5, -4, 246, 252)
$g.DrawString('浮', $glyphFont, $glyphBrush, $glyphRect, $format)

# 右上角朱砂点。
$dotBrush = New-Object System.Drawing.SolidBrush($accent)
$g.FillEllipse($dotBrush, 179, 43, 26, 26)

$g.Dispose()
$path.Dispose()
$ringPath.Dispose()
$brush.Dispose()
$ringPen.Dispose()
$glyphFont.Dispose()
$glyphBrush.Dispose()
$dotBrush.Dispose()
$format.Dispose()
$installed.Dispose()

if ($Preview) {
    $previewDir = Split-Path -Parent $Preview
    if ($previewDir -and -not (Test-Path $previewDir)) { New-Item -ItemType Directory -Path $previewDir -Force | Out-Null }
    $master.Save($Preview, [System.Drawing.Imaging.ImageFormat]::Png)
}

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$entries = @()
foreach ($size in $sizes) {
    $small = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $small.SetResolution(96, 96)
    $sg = [System.Drawing.Graphics]::FromImage($small)
    Set-HighQuality $sg
    $sg.Clear([System.Drawing.Color]::Transparent)
    $sg.DrawImage($master, (New-Object System.Drawing.Rectangle(0, 0, $size, $size)), 0, 0, 256, 256, [System.Drawing.GraphicsUnit]::Pixel)
    $sg.Dispose()
    $entries += [pscustomobject]@{ Size = $size; Data = (Get-PngBytes $small) }
    $small.Dispose()
}
$master.Dispose()

$outputDir = Split-Path -Parent $Output
if ($outputDir -and -not (Test-Path $outputDir)) { New-Item -ItemType Directory -Path $outputDir -Force | Out-Null }
$file = [System.IO.File]::Create($Output)
$writer = New-Object System.IO.BinaryWriter($file)
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$entries.Count)
$offset = 6 + 16 * $entries.Count
foreach ($entry in $entries) {
    [byte]$widthByte = if ($entry.Size -ge 256) { 0 } else { $entry.Size }
    [byte]$heightByte = if ($entry.Size -ge 256) { 0 } else { $entry.Size }
    $writer.Write($widthByte)
    $writer.Write($heightByte)
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$entry.Data.Length)
    $writer.Write([uint32]$offset)
    $offset += $entry.Data.Length
}
foreach ($entry in $entries) { $writer.Write([byte[]]$entry.Data) }
$writer.Dispose()
$file.Dispose()

Write-Output ("Wrote {0} ({1} bytes, {2} sizes, font: {3})" -f (Resolve-Path $Output).Path, (Get-Item $Output).Length, $entries.Count, $familyName)
if ($Preview) { Write-Output ("Preview: {0}" -f (Resolve-Path $Preview).Path) }
