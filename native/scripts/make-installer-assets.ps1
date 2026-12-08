$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root "installer/Assets"
New-Item $output -ItemType Directory -Force | Out-Null

function New-BaudworkLogo([int]$size, [string]$name) {
    $bitmap = New-Object System.Drawing.Bitmap($size, $size)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
        $graphics.Clear([System.Drawing.Color]::FromArgb(11, 16, 22))

        $inset = [Math]::Max(2, [int]($size * 0.06))
        $pen = New-Object System.Drawing.Pen(
            [System.Drawing.Color]::FromArgb(58, 154, 140),
            [Math]::Max(1, [int]($size * 0.035)))
        try {
            $graphics.DrawEllipse($pen, $inset, $inset,
                $size - 2 * $inset - 1, $size - 2 * $inset - 1)
        }
        finally {
            $pen.Dispose()
        }

        $font = New-Object System.Drawing.Font(
            "Segoe UI",
            [Math]::Max(10, [single]($size * 0.48)),
            [System.Drawing.FontStyle]::Bold,
            [System.Drawing.GraphicsUnit]::Pixel)
        $brush = New-Object System.Drawing.SolidBrush(
            [System.Drawing.Color]::FromArgb(234, 244, 242))
        $format = New-Object System.Drawing.StringFormat
        try {
            $format.Alignment = [System.Drawing.StringAlignment]::Center
            $format.LineAlignment = [System.Drawing.StringAlignment]::Center
            $graphics.DrawString("B", $font, $brush,
                (New-Object System.Drawing.RectangleF(0, -1, $size, $size)), $format)
        }
        finally {
            $format.Dispose()
            $brush.Dispose()
            $font.Dispose()
        }

        $bitmap.Save((Join-Path $output $name),
            [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

New-BaudworkLogo 44 "Square44x44Logo.png"
New-BaudworkLogo 150 "Square150x150Logo.png"
New-BaudworkLogo 310 "Square310x310Logo.png"
New-BaudworkLogo 50 "StoreLogo.png"

Write-Host "Wrote installer assets to $output"
