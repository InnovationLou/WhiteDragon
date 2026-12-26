[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$dir=Join-Path $root 'work\Inno7'
$file=Join-Path $root 'work\innosetup-7.1.1-x64.exe'
$sha='8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0'
New-Item -ItemType Directory -Path (Split-Path $file -Parent) -Force | Out-Null
if (!(Test-Path -LiteralPath $file)) {
    Invoke-WebRequest -Uri 'https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/innosetup-7.1.1-x64.exe' -OutFile $file -UseBasicParsing
}
if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $sha -or
    (Get-AuthenticodeSignature -LiteralPath $file).Status -ne 'Valid') {
    throw 'Inno Setup compiler integrity check failed.'
}
# Portable mode leaves the system installer, associations and shortcuts alone.
$argsLine='/VERYSILENT /SUPPRESSMSGBOXES /CURRENTUSER /PORTABLE=1 /NORESTART /NOICONS /DIR="'+$dir+'"'
$process=Start-Process -FilePath $file -ArgumentList $argsLine -Wait -PassThru -WindowStyle Hidden
if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath "$dir\ISCC.exe")) {
    throw "Compiler setup failed ($($process.ExitCode))"
}
& "$dir\ISCC.exe" --version
