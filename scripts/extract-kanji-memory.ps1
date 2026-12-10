# Extract the five mnemonic panels from the existing, rendered PDF pages.
# Coordinates refer to the checked-in 1391x1800 / 1299x1800 source PNGs.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$projectRoot = Split-Path $PSScriptRoot -Parent
$crops = @(@('one',1,470,715,185,230),@('two',1,470,1245,185,240),@('three',2,380,215,180,250),@('four',2,380,730,180,250),@('five',2,380,1245,180,260))
foreach ($crop in $crops) {
    $source = [System.Drawing.Bitmap]::FromFile((Join-Path $projectRoot ('resource/knowledge/JLPT-N5/kanji/assets/lesson-01/source-pdf-00'+$crop[1]+'.png')))
    try {
        $image = $source.Clone([System.Drawing.Rectangle]::new($crop[2],$crop[3],$crop[4],$crop[5]),$source.PixelFormat)
        try { $image.Save((Join-Path $projectRoot ('frontend/src/features/kanji/assets/'+$crop[0]+'.png')),[System.Drawing.Imaging.ImageFormat]::Png) }
        finally { $image.Dispose() }
    } finally { $source.Dispose() }
}
