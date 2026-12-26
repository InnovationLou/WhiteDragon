[CmdletBinding()]
param([ValidateSet('win-x64')][string]$Runtime='win-x64')
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
# Prefer a project-local Windows SDK when one has been provisioned.
$sdkPath=Join-Path $root 'work/sdk10'
if (Test-Path -LiteralPath (Join-Path $sdkPath 'dotnet.exe')) {
    $env:DOTNET_ROOT=$sdkPath
    if (($env:Path -split ';')[0] -ne $sdkPath) { $env:Path="$sdkPath;$env:Path" }
}
Push-Location $root
try {
    & ./scripts/build.ps1
    $version=([xml](Get-Content src/WhiteDragon/WhiteDragon.csproj -Raw)).Project.PropertyGroup[0].Version
    $base="WhiteDragon-$version-$Runtime"
    $staging=Join-Path $root ('artifacts/stage-'+[Guid]::NewGuid().ToString('N'))
    $files=Join-Path $staging 'bundle'
    New-Item -ItemType Directory -Path $files -Force | Out-Null
    dotnet publish src/WhiteDragon/WhiteDragon.csproj -c Release -r $Runtime --self-contained true -o "$staging/publish" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -p:PersonalBuild=false
    if ($LASTEXITCODE) {throw "Publish failed ($LASTEXITCODE)"}
    Copy-Item -LiteralPath "$staging/publish/WhiteDragon.exe",'dist/MoonBun.petpack','LICENSE','ASSETS.md','CHANGELOG.md' -Destination $files
    $guide=Get-ChildItem -Path 'docs' -Filter '*.txt' -File | Select-Object -First 1
    Copy-Item -LiteralPath $guide.FullName -Destination $files
    $sdkBase=Split-Path -Parent (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
    foreach ($name in @('LICENSE.txt','ThirdPartyNotices.txt')) {
        $file=Join-Path $sdkBase $name
        if (Test-Path -LiteralPath $file) {Copy-Item -LiteralPath $file -Destination (Join-Path $files "DOTNET-$name")}
    }
    $output=Join-Path $root "dist/$base.zip"
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($files,(Join-Path $staging "$base.zip"))
    Copy-Item -LiteralPath (Join-Path $staging "$base.zip") -Destination $output -Force
    $lines=foreach($file in @($output,'dist/MoonBun.petpack')) {
        $sha=(Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash.ToLowerInvariant()
        "$sha  $([IO.Path]::GetFileName($file))"
    }
    Set-Content -Path "dist/$base.sha256" -Value $lines -Encoding Ascii
    Write-Output $output
} finally { Pop-Location }
