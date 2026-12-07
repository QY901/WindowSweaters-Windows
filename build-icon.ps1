param([string]$OutputPath = (Join-Path $PSScriptRoot 'portable/WindowSweaters.ico'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$iconImages = @()
foreach ($pixelSize in @(16, 32, 48, 64, 256)) {
    $bitmap = New-Object System.Drawing.Bitmap($pixelSize, $pixelSize)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.ScaleTransform(($pixelSize / 64.0), ($pixelSize / 64.0))
    $green = New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb(71, 110, 91))
    $cream = New-Object Drawing.Pen([Drawing.Color]::FromArgb(238, 230, 203), 2.8)
    $cream.StartCap = $cream.EndCap = [Drawing.Drawing2D.LineCap]::Round
    $graphics.FillEllipse($green, 5, 9, 53, 47)
    foreach ($step in @(0, 1, 2, 3, 4)) { $graphics.DrawArc($cream, (6 + $step * 8), 10, 24, 45, 96, 154) }
    $graphics.DrawLine($cream, 12, 14, 53, 51)
    $graphics.DrawLine($cream, 13, 52, 51, 11)
    $stream = New-Object IO.MemoryStream
    $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    $iconImages += ,@{ Size = $pixelSize; Bytes = $stream.ToArray() }
    $stream.Dispose(); $cream.Dispose(); $green.Dispose(); $graphics.Dispose(); $bitmap.Dispose()
}
$file = [IO.File]::Create($OutputPath)
$writer = New-Object IO.BinaryWriter($file)
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$iconImages.Count)
    $offset = 6 + 16 * $iconImages.Count
    foreach ($iconImage in $iconImages) {
        $dimension = if ($iconImage.Size -eq 256) { 0 } else { $iconImage.Size }
        $writer.Write([byte]$dimension); $writer.Write([byte]$dimension); $writer.Write([byte]0); $writer.Write([byte]0)
        $writer.Write([uint16]1); $writer.Write([uint16]32); $writer.Write([uint32]$iconImage.Bytes.Length); $writer.Write([uint32]$offset)
        $offset += $iconImage.Bytes.Length
    }
    foreach ($iconImage in $iconImages) { $writer.Write([byte[]]$iconImage.Bytes) }
} finally { $writer.Dispose(); $file.Dispose() }
