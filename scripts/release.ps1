[CmdletBinding()]
param(
    [ValidateSet('win-x64')][string]$Runtime='win-x64',
    [ValidatePattern('^[A-Fa-f0-9]{40}$')][string]$SigningThumbprint,
    [ValidatePattern('^https?://\S+$')][string]$TimestampUrl='http://timestamp.digicert.com',
    [switch]$AllowSelfSigned,
    [switch]$Installer
)
$ErrorActionPreference='Stop'
if (!$SigningThumbprint -and ($AllowSelfSigned -or $PSBoundParameters.ContainsKey('TimestampUrl'))) {
    throw 'Signing options require -SigningThumbprint.'
}

function Get-ReleaseSignTool {
    $kits=(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots' -ErrorAction SilentlyContinue).KitsRoot10
    if ($kits) {
        $tool=Get-ChildItem -Path "$kits\bin\10.*\x64\signtool.exe" -File -ErrorAction SilentlyContinue |
            Sort-Object { [version]$_.Directory.Parent.Name } -Descending | Select-Object -First 1
        if ($tool) { return $tool.FullName }
    }
    return (Get-Command signtool.exe -CommandType Application | Select-Object -First 1).Source
}

function Set-ReleaseSignature([string]$Path) {
    $tool=Get-ReleaseSignTool
    # /sha1 selects a certificate in CurrentUser\My. Both digests use SHA-256.
    & $tool sign /s My /sha1 $SigningThumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 $Path
    if ($LASTEXITCODE) { throw "Signing or timestamping failed ($LASTEXITCODE)" }
    Assert-ReleaseSignature $Path
}

function Assert-ReleaseSignature([string]$Path) {
    $signature=Get-AuthenticodeSignature -LiteralPath $Path
    $cert=$signature.SignerCertificate
    if ($cert.Thumbprint -ne $SigningThumbprint -or !$signature.TimeStamperCertificate) {
        throw 'Missing timestamp or unexpected signer.'
    }
    if ($signature.Status -eq 'Valid') {
        $tool=Get-ReleaseSignTool
        & $tool verify /pa /all /tw $Path
        if ($LASTEXITCODE) { throw "Authenticode verification failed ($LASTEXITCODE)" }
        return
    }

    # PowerShell reports CERT_E_UNTRUSTEDROOT as UnknownError. Accept only this
    # exact OS error and a one-certificate chain with no other validation errors.
    $untrustedRoot=[ComponentModel.Win32Exception]::new(0x800B0109).Message
    if (!$AllowSelfSigned -or $cert.Subject -ne $cert.Issuer -or
        $signature.Status -ne 'UnknownError' -or $signature.StatusMessage -ne $untrustedRoot) {
        throw "Authenticode verification failed: $($signature.StatusMessage)"
    }
    $chain=[Security.Cryptography.X509Certificates.X509Chain]::new()
    try {
        if ($chain.Build($cert) -or $chain.ChainElements.Count -ne 1 -or
            $chain.ChainStatus.Count -ne 1 -or $chain.ChainStatus[0].Status -ne 'UntrustedRoot') {
            throw 'Expected an otherwise valid self-signed certificate.'
        }
    } finally { $chain.Dispose() }
    Write-Warning "Self-signed release ($SigningThumbprint). Windows does not trust this publisher."
}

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
    $version=([xml](Get-Content src/WhiteDragon/WhiteDragon.csproj -Raw -Encoding UTF8)).SelectSingleNode('/Project/PropertyGroup/Version').InnerText
    $base="WhiteDragon-$version-$Runtime"
    $staging=Join-Path $root ('artifacts/stage-'+[Guid]::NewGuid().ToString('N'))
    $files=Join-Path $staging 'bundle'
    New-Item -ItemType Directory -Path $files -Force | Out-Null
    dotnet publish src/WhiteDragon/WhiteDragon.csproj -c Release -r $Runtime --self-contained true -o "$staging/publish" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false
    if ($LASTEXITCODE) {throw "Publish failed ($LASTEXITCODE)"}
    Copy-Item -LiteralPath "$staging/publish/WhiteDragon.exe",'dist/MoonBun.petpack','LICENSE','ASSETS.md','CHANGELOG.md' -Destination $files
    if ($SigningThumbprint) { Set-ReleaseSignature (Join-Path $files 'WhiteDragon.exe') }
    $guide=Get-ChildItem -Path 'docs' -Filter '*.txt' -File | Select-Object -First 1
    Copy-Item -LiteralPath $guide.FullName -Destination $files
    $sdkBase=Split-Path -Parent (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
    foreach ($name in @('LICENSE.txt','ThirdPartyNotices.txt')) {
        $file=Join-Path $sdkBase $name
        Copy-Item -LiteralPath $file -Destination (Join-Path $files "DOTNET-$name")
    }
    $output=Join-Path $root "dist/$base.zip"
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($files,(Join-Path $staging "$base.zip"))
    $artifacts=@($output,'dist/MoonBun.petpack')
    if ($Installer) {
        . "$PSScriptRoot/installer.ps1"
        New-WhiteDragonInstaller $staging $version
        $installerFile="$base-Setup.exe"
        Copy-Item -LiteralPath (Join-Path $staging $installerFile) -Destination "dist/$installerFile" -Force
        $artifacts+="dist/$installerFile"
    }
    Copy-Item -LiteralPath (Join-Path $staging "$base.zip") -Destination $output -Force
    $lines=foreach($file in $artifacts) {
        $sha=(Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash.ToLowerInvariant()
        "$sha  $([IO.Path]::GetFileName($file))"
    }
    Set-Content -Path "dist/$base.sha256" -Value $lines -Encoding Ascii
    Write-Output $output
} finally { Pop-Location }
