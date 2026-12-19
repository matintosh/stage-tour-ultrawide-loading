# Draws icon.png (256x256) from the mod's own colours (no game art).
Add-Type -AssemblyName System.Drawing
function C($h) { [Drawing.ColorTranslator]::FromHtml($h) }
function New-Canvas { $s = 1024; $script:b = New-Object Drawing.Bitmap $s, $s; $script:g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality' }
function Save-Icon($path) { $o = New-Object Drawing.Bitmap 256, 256; $q = [Drawing.Graphics]::FromImage($o); $q.InterpolationMode = 'HighQualityBicubic'; $q.PixelOffsetMode = 'HighQuality'; $q.DrawImage($b, (New-Object Drawing.Rectangle 0, 0, 256, 256)); $o.Save($path, [Drawing.Imaging.ImageFormat]::Png); $q.Dispose(); $o.Dispose(); $g.Dispose(); $b.Dispose() }
$paper = C '#F6F1E6'; $orange = C '#FF5A2A'
# Ultrawide Loading: a wide screen, the whole picture in the middle, soft sides.
New-Canvas
$g.Clear((C '#14171F')); $g.TranslateTransform(0, -108)
$o = New-Object Drawing.Rectangle 72, 356, 880, 312
$lg = New-Object Drawing.Drawing2D.LinearGradientBrush $o, (C '#14171F'), (C '#14171F'), 0
$cb = New-Object Drawing.Drawing2D.ColorBlend 5; $cb.Positions = 0, 0.25, 0.5, 0.75, 1; $cb.Colors = (C '#232C52'), (C '#4059B8'), (C '#5B79E6'), (C '#4059B8'), (C '#232C52'); $lg.InterpolationColors = $cb; $g.FillRectangle($lg, $o)
$pic = New-Object Drawing.Rectangle 338, 356, 348, 312
$g.FillRectangle((New-Object Drawing.SolidBrush (C '#7E9BFF')), $pic)
$g.FillEllipse((New-Object Drawing.SolidBrush $orange), 548, 396, 84, 84)
$hill = [Drawing.PointF[]]@((New-Object Drawing.PointF 338, 668), (New-Object Drawing.PointF 338, 590), (New-Object Drawing.PointF 448, 470), (New-Object Drawing.PointF 536, 566), (New-Object Drawing.PointF 590, 520), (New-Object Drawing.PointF 686, 620), (New-Object Drawing.PointF 686, 668))
$g.FillPolygon((New-Object Drawing.SolidBrush $paper), $hill)
$g.DrawRectangle((New-Object Drawing.Pen $paper, 26), 59, 343, 906, 338)
$pen = New-Object Drawing.Pen $orange, 34
foreach ($x in @(@(330, 150), @(694, 874))) { $g.DrawLine($pen, $x[0], 840, $x[1], 840); $d = [math]::Sign($x[1] - $x[0]); $tip = $x[1] + 64 * $d; $g.FillPolygon((New-Object Drawing.SolidBrush $orange), [Drawing.PointF[]]@((New-Object Drawing.PointF $tip, 840), (New-Object Drawing.PointF $x[1], 776), (New-Object Drawing.PointF $x[1], 904))) }
Save-Icon "$PSScriptRoot\icon.png"
