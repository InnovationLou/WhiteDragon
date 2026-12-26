#requires -version 7
[CmdletBinding(DefaultParameterSetName='Product')]
param(
    [Parameter(Mandatory,ParameterSetName='Preview')][switch]$Preview,
    [Parameter(Mandatory,ParameterSetName='Product')][ValidatePattern('^[a-zA-Z0-9.-]{3,50}$')][string]$PackageName,
    [Parameter(Mandatory,ParameterSetName='Product')][ValidatePattern('^CN=.+')][string]$Publisher,
    [Parameter(Mandatory,ParameterSetName='Product')][ValidatePattern('\S')][string]$PublisherDisplayName
)
$ErrorActionPreference='Stop'
if ($PSCmdlet.ParameterSetName -eq 'Preview' -and !$Preview) { throw 'Specify -Preview or all three Partner Center identity fields.' }
$root=Split-Path -Parent $PSScriptRoot
$kits=(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots').KitsRoot10
$tool=Get-ChildItem "$kits\bin\10.*\x64\makeappx.exe" | Sort-Object { [version]$_.Directory.Parent.Name } -Descending | Select-Object -First 1
if (!$tool) { throw 'Install Windows SDK with MakeAppx.exe first.' }
$dotnet=Join-Path $root 'work\sdk10\dotnet.exe'
if (!(Test-Path -LiteralPath $dotnet)) {
    $dotnet=(Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source
}
Push-Location $root
try {
    $project='src/WhiteDragon/WhiteDragon.csproj'
    $version=([xml](Get-Content -LiteralPath $project -Raw -Encoding UTF8)).SelectSingleNode('/Project/PropertyGroup/Version').InnerText
    $manifest=[xml](Get-Content -LiteralPath 'installer/store/AppxManifest.xml' -Raw -Encoding UTF8)
    $identity=$manifest.Package.Identity
    $identity.SetAttribute('Version',"$version.0")
    if (!$Preview) {
        if ($Publisher -ne $Publisher.Trim() -or $PublisherDisplayName -ne $PublisherDisplayName.Trim()) {
            throw 'Unexpected leading or trailing spaces in the publisher information.'
        }
        if ($PackageName -eq $identity.GetAttribute('Name') -or $Publisher -eq $identity.GetAttribute('Publisher') -or
            $PublisherDisplayName -eq $manifest.Package.Properties.PublisherDisplayName) {
            throw 'Test identity cannot be used for a Store submission.'
        }
        $identity.SetAttribute('Name',$PackageName)
        $identity.SetAttribute('Publisher',$Publisher)
        $manifest.SelectSingleNode('/*/*[local-name()="Properties"]/*[local-name()="PublisherDisplayName"]').InnerText=$PublisherDisplayName
    }
    $stage=Join-Path $root ('artifacts\store-'+[Guid]::NewGuid().ToString('N'))
    $dir=Join-Path $stage 'package'
    $unpacked=Join-Path $stage 'unpacked'
    $base="WhiteDragon-$version-store-x64"
    if ($Preview) { $base+='-PREVIEW' }
    $msix=Join-Path $stage "$base.msix"
    & $dotnet publish $project -c Release -r win-x64 --self-contained true -o $dir --artifacts-path "$stage\dotnet" -p:StoreBuild=true -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false -warnaserror
    if ($LASTEXITCODE) { throw 'Store build failed.' }
    foreach ($name in 'WhiteDragon.exe','WhiteDragon.dll','WinRT.Runtime.dll','Microsoft.Windows.SDK.NET.dll') {
        if (!(Test-Path -LiteralPath "$dir\$name")) { throw "Missing Store runtime file: $name" }
    }
    if (Get-ChildItem -LiteralPath $dir -Recurse -File | Where-Object {
            $_.Extension -in '.pdb','.pfx','.snk','.pem','.key','.p12','.cer','.petpack' -or
            ($_.Extension -eq '.json' -and $_.Name -notin 'WhiteDragon.deps.json','WhiteDragon.runtimeconfig.json')
        }) {
        throw 'Unexpected private or debug files in staging folder.'
    }
    Copy-Item -LiteralPath 'LICENSE','ASSETS.md' -Destination $dir
    foreach ($name in 'LICENSE.txt','ThirdPartyNotices.txt') {
        Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $dotnet) $name) -Destination "$dir\DOTNET-$name"
    }
    $manifest.Save("$dir\AppxManifest.xml")
    Add-Type -AssemblyName System.Drawing
    New-Item -ItemType Directory -Path "$dir\Assets" | Out-Null
    $ico=[Drawing.Icon]::new((Resolve-Path 'src/WhiteDragon/Assets/WhiteDragon.ico').Path,256,256)
    $logo=$ico.ToBitmap()
    try {
        foreach ($size in @(44,50,150)) {
            $name=if ($size -eq 50) { 'StoreLogo' } else { "Square$($size)x$($size)Logo" }
            $image=[Drawing.Bitmap]::new($logo,$size,$size)
            try { $image.Save("$dir\Assets\$name.png",[Drawing.Imaging.ImageFormat]::Png) }
            finally { $image.Dispose() }
        }
    } finally { $logo.Dispose(); $ico.Dispose() }
    & $tool.FullName pack /d $dir /p $msix /o > "$stage\pack.log"
    if ($LASTEXITCODE) { Get-Content "$stage\pack.log" -Tail 18; throw 'MSIX validation failed.' }
    & $tool.FullName unpack /p $msix /d $unpacked /o > "$stage\unpack.log"
    if ($LASTEXITCODE) { throw 'MSIX extraction failed.' }
    $result=([xml](Get-Content -LiteralPath "$unpacked\AppxManifest.xml" -Raw -Encoding UTF8)).Package
    if (!$Preview -and ($result.Identity.GetAttribute('Name') -cne $PackageName -or
            $result.Identity.GetAttribute('Publisher') -cne $Publisher -or
            $result.Properties.PublisherDisplayName -cne $PublisherDisplayName)) {
        throw 'The packaged identity does not match the supplied Partner Center identity.'
    }
    $app=$result.Applications.Application
    $task=$app.Extensions.Extension.StartupTask
    if ($result.Identity.Version -ne "$version.0" -or $result.Identity.ProcessorArchitecture -ne 'x64' -or
        $app.Executable -cne 'WhiteDragon.exe' -or $task.TaskId -cne 'WhiteDragonStartup' -or $task.Enabled -cne 'false') {
        throw 'Unexpected package version, architecture, entry point or startup task.'
    }
    $files=Get-ChildItem -LiteralPath $dir -File -Recurse
    foreach ($file in $files) {
        $relative=[IO.Path]::GetRelativePath($dir,$file.FullName)
        if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath "$unpacked\$relative").Hash) {
            throw "Round-trip verification failed: $relative"
        }
    }
    # Exercise the assemblies and runtime from the unpacked MSIX. Never ship
    # the test drivers, example pack, test profiles, or their build outputs.
    & $dotnet build WhiteDragon.sln -c Release --artifacts-path "$stage\tests" -warnaserror
    if ($LASTEXITCODE) { throw 'Regression test build failed.' }
    & ./examples/Pack-Example.ps1 -OutputPath "$stage\MoonBun.petpack" | Out-Null
    foreach ($suite in 'WhiteDragon.Tests','WhiteDragon.Packs.Tests') {
        $driver="$unpacked\$suite.dll"
        Copy-Item -LiteralPath "$stage\tests\bin\$suite\release\$suite.dll" -Destination $driver
        $testArgs=@()
        if ($suite -eq 'WhiteDragon.Packs.Tests') {
            $testArgs=@("$root\src\WhiteDragon\Assets\WhiteDragon.petpack","$stage\MoonBun.petpack")
        }
        & $dotnet exec --runtimeconfig "$unpacked\WhiteDragon.runtimeconfig.json" --depsfile "$unpacked\WhiteDragon.deps.json" $driver @testArgs
        if ($LASTEXITCODE) { throw "MSIX regression suite failed: $suite" }
    }
    $destination=if ($Preview) { 'artifacts\preview' } else { 'dist\store' }
    New-Item -ItemType Directory -Path $destination -Force | Out-Null
    Copy-Item -LiteralPath $msix -Destination $destination -Force
    $sha=(Get-FileHash -LiteralPath $msix).Hash.ToLowerInvariant()
    "$sha  $base.msix" | Set-Content -LiteralPath "$destination\$base.sha256" -Encoding ascii
    "Verified $($files.Count) files. Unsigned MSIX: $destination\$base.msix"
    if ($Preview) { Write-Warning 'Local test identity. Do not submit this preview to Partner Center.' }
} finally { Pop-Location }
