# Layout resources for the Windows installation wizard. Use the same icon
# and original waving pose as the running character, at their native aspect.
function New-WizardResources([string]$Stage) {
    Add-Type -AssemblyName System.Drawing
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $assets=Join-Path $PSScriptRoot '..\src\WhiteDragon\Assets'
    $icon=[Drawing.Icon]::new((Join-Path $assets 'WhiteDragon.ico'),128,128)
    $logo=$icon.ToBitmap()
    $pack=[IO.Compression.ZipFile]::OpenRead((Join-Path $assets 'WhiteDragon.petpack'))
    $stream=$pack.GetEntry('wave/2.png').Open()
    $pose=[Drawing.Image]::FromStream($stream)
    $panel=[Drawing.Bitmap]::new(492,942)
    $g=[Drawing.Graphics]::FromImage($panel)
    $gradient=[Drawing.Drawing2D.LinearGradientBrush]::new(
        [Drawing.Rectangle]::new(0,0,492,942),
        [Drawing.Color]::FromArgb(91,62,160),[Drawing.Color]::FromArgb(32,24,70),125)
    $halo=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(38,199,171,255))
    try {
        $logo.Save((Join-Path $Stage 'logo.png'),[Drawing.Imaging.ImageFormat]::Png)
        $g.SmoothingMode='AntiAlias'
        $g.InterpolationMode='HighQualityBicubic'
        $g.FillRectangle($gradient,0,0,492,942)
        $g.FillEllipse($halo,30,237,432,432)
        $g.FillEllipse($halo,96,694,300,40)
        $g.FillEllipse($halo,136,698,220,27)
        $random=[Random]::new(27)
        for ($i=0;$i -lt 70;$i++) {
            $size=$random.Next(2,6)
            $g.FillEllipse([Drawing.Brushes]::Lavender,$random.Next(24,468),$random.Next(25,915),$size,$size)
        }
        foreach ($point in @(@(92,184),@(411,290),@(375,780),@(124,841))) {
            $g.TranslateTransform($point[0],$point[1])
            $g.FillEllipse([Drawing.Brushes]::LemonChiffon,-3,-20,6,40)
            $g.FillEllipse([Drawing.Brushes]::LemonChiffon,-14,-3,28,6)
            $g.ResetTransform()
        }
        $scale=[Math]::Min(392/$pose.Width,495/$pose.Height)
        $w=[int]($pose.Width*$scale)
        $h=[int]($pose.Height*$scale)
        $g.DrawImage($pose,[Drawing.Rectangle]::new([int]((492-$w)/2),(712-$h),$w,$h))
        $panel.Save((Join-Path $Stage 'panel.png'),[Drawing.Imaging.ImageFormat]::Png)
    } finally {
        foreach ($resource in @($halo,$gradient,$g,$panel,$pose,$stream,$pack,$logo,$icon)) { $resource.Dispose() }
    }
}

function New-WhiteDragonInstaller([string]$Stage,[string]$Version) {
    $compiler=Join-Path $PSScriptRoot '..\work\Inno7\ISCC.exe'
    if (!(Test-Path -LiteralPath $compiler)) {
        throw 'Prepare the portable Inno Setup compiler with ./scripts/prepare-installer.ps1 first.'
    }
    New-WizardResources $Stage
    $flags=@('--quiet','--no-ide-signtools',"--define=Stage=$Stage","--define=AppVersion=$Version")
    if ($SigningThumbprint) {
        $tool=Get-ReleaseSignTool
        $command='$q'+$tool+'$q sign /s My /sha1 '+$SigningThumbprint+' /fd SHA256 /tr $q'+$TimestampUrl+'$q /td SHA256 $f'
        $flags+=@('--define=SignedBuild',"--signtool=wd=$command")
    }
    & $compiler @flags (Join-Path $PSScriptRoot '..\installer\WhiteDragon.iss')
    if ($LASTEXITCODE) { throw "Installer build failed ($LASTEXITCODE)" }
    if ($SigningThumbprint) {
        Assert-ReleaseSignature (Join-Path $Stage "WhiteDragon-$Version-win-x64-Setup.exe")
    }
}
