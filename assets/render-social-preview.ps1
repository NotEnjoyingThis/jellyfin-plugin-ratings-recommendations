<#
.SYNOPSIS
    Draws assets/social-preview.png (1280x640, GitHub social preview): the logo on the left,
    the plugin name and one line of description on the right. Uses System.Drawing (Windows
    PowerShell 5.1 or PowerShell 7 on Windows). Keep the thumb in step with render-logo.ps1.
#>
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$width = 1280; $height = 640
$bmp = New-Object System.Drawing.Bitmap($width, $height)
$g = [System.Drawing.Graphics]::FromImage($bmp)
try {
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

    $bgRect = New-Object System.Drawing.Rectangle(0, 0, $width, $height)
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush($bgRect, [System.Drawing.Color]::FromArgb(27, 16, 54), [System.Drawing.Color]::FromArgb(11, 58, 92), 45.0)
    $g.FillRectangle($bg, $bgRect)

    # Same thumb and dots as render-logo.ps1, moved left and scaled to fit 640 px of height.
    $g.TranslateTransform(-300, -60)
    $g.ScaleTransform(0.95, 0.95, [System.Drawing.Drawing2D.MatrixOrder]::Append)
    $g.TranslateTransform(-30, 40, [System.Drawing.Drawing2D.MatrixOrder]::Append)
    $thumbRect = New-Object System.Drawing.Rectangle(450, 150, 420, 400)
    $thumbBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($thumbRect, [System.Drawing.Color]::FromArgb(185, 140, 255), [System.Drawing.Color]::FromArgb(63, 179, 232), 90.0)
    $cuff = New-Object System.Drawing.Drawing2D.GraphicsPath
    $cuff.AddArc(450, 300, 36, 36, 180, 90); $cuff.AddArc(504, 300, 36, 36, 270, 90)
    $cuff.AddArc(504, 494, 36, 36, 0, 90); $cuff.AddArc(450, 494, 36, 36, 90, 90)
    $cuff.CloseFigure()
    $g.FillPath($thumbBrush, $cuff)
    $hand = New-Object System.Drawing.Drawing2D.GraphicsPath
    $points = @(
        (New-Object System.Drawing.PointF(570, 310)), (New-Object System.Drawing.PointF(610, 300)),
        (New-Object System.Drawing.PointF(664, 180)), (New-Object System.Drawing.PointF(702, 160)),
        (New-Object System.Drawing.PointF(732, 190)), (New-Object System.Drawing.PointF(712, 320)),
        (New-Object System.Drawing.PointF(826, 320)), (New-Object System.Drawing.PointF(860, 360)),
        (New-Object System.Drawing.PointF(822, 500)), (New-Object System.Drawing.PointF(790, 530)),
        (New-Object System.Drawing.PointF(590, 530)), (New-Object System.Drawing.PointF(570, 510))
    )
    $hand.AddClosedCurve([System.Drawing.PointF[]]$points, 0.25)
    $g.FillPath($thumbBrush, $hand)
    $alphas = @(64, 115, 180, 255); $sizes = @(28, 28, 28, 36); $x = 470
    for ($i = 0; $i -lt 4; $i++) {
        $dot = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb($alphas[$i], 255, 255, 255))
        $s = $sizes[$i]
        $g.FillEllipse($dot, $x - $s / 2, 610 - $s / 2, $s, $s)
        $dot.Dispose()
        $x += 110
    }
    $g.ResetTransform()

    $white = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $soft = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(215, 225, 240))
    $titleFont = New-Object System.Drawing.Font('Segoe UI Semibold', 50, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
    $textFont = New-Object System.Drawing.Font('Segoe UI', 30, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
    $smallFont = New-Object System.Drawing.Font('Segoe UI', 24, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)

    $g.DrawString('Ratings &', $titleFont, $white, 580, 170)
    $g.DrawString('Recommendations', $titleFont, $white, 580, 232)
    $lineRect = New-Object System.Drawing.RectangleF(582, 330, 640, 140)
    $g.DrawString('Rate with 4 thumbs instead of a heart and get personal recommendations.', $textFont, $soft, $lineRect)
    $g.DrawString('Plugin for Jellyfin 10.11 and 12', $smallFont, $soft, 582, 480)

    $out = Join-Path $PSScriptRoot 'social-preview.png'
    $bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
    Write-Host "Written $out"
}
finally {
    $g.Dispose(); $bmp.Dispose()
}
