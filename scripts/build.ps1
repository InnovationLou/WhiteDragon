[CmdletBinding()]
param([ValidateSet('Debug','Release')][string]$Configuration='Release')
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
    dotnet build WhiteDragon.sln --configuration $Configuration -warnaserror
    if ($LASTEXITCODE) { throw "Build failed ($LASTEXITCODE)" }
    & ./examples/Pack-Example.ps1
    dotnet run --project tests/WhiteDragon.Packs.Tests --configuration $Configuration --no-build -- src/WhiteDragon/Assets/WhiteDragon.petpack dist/MoonBun.petpack
    if ($LASTEXITCODE) { throw "Pack tests failed ($LASTEXITCODE)" }
    dotnet run --project tests/WhiteDragon.Tests --configuration $Configuration --no-build
    if ($LASTEXITCODE) { throw "Application tests failed ($LASTEXITCODE)" }
} finally { Pop-Location }
