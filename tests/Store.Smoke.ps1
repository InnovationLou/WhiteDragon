#requires -Version 5.1
# Use shell: powershell on a fresh Windows x64 hosted runner.
# Pass WD_RUNNER_ENVIRONMENT from the GitHub Actions runner.environment context.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Package)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:WD_RUNNER_ENVIRONMENT -ne 'github-hosted' -or
    $env:RUNNER_OS -ne 'Windows' -or $env:RUNNER_ARCH -ne 'X64' -or !$env:RUNNER_TEMP -or
    $env:GITHUB_EVENT_NAME -notin 'push','workflow_dispatch' -or
    $PSVersionTable.PSEdition -ne 'Desktop' -or ![Environment]::Is64BitProcess) {
    throw 'Only run on a fresh GitHub-hosted x64 Windows runner for a trusted push or manual dispatch, using Windows PowerShell 5.1.'
}
$session = [Diagnostics.Process]::GetCurrentProcess().SessionId
if ($session -eq 0 -or ![Environment]::UserInteractive) {
    throw 'No interactive desktop session. App activation cannot be verified on this runner.'
}
if (!(New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'The disposable runner must be able to install a temporary TrustedPeople leaf certificate.'
}
if (!(Get-Command Add-AppxPackage -ErrorAction SilentlyContinue) -or
    !(Get-Service AppXSvc -ErrorAction SilentlyContinue) -or (Get-Service AppXSvc).StartType -eq 'Disabled') {
    throw 'AppX deployment is unavailable. Use a Windows image with AppX deployment and an interactive session.'
}

$name = 'WhiteDragon.StorePackagingTest'
$publisher = 'CN=WhiteDragon Packaging Test'
$source = Get-Item -LiteralPath $Package
if ($source.PSProvider.Name -ne 'FileSystem' -or $source.PSIsContainer -or $source.FullName.StartsWith('\\') -or
    $source.Name -notmatch '(^|-)PREVIEW\.msix$') { throw 'Only a local PREVIEW.msix may be tested.' }
if ((Get-AppxPackage -Name $name) -or (Get-Process -Name WhiteDragon -ErrorAction SilentlyContinue)) {
    throw 'A test package or desktop pet already exists on this runner.'
}
$kits = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots').KitsRoot10
$tool = Get-ChildItem "$kits\bin\10.*\x64\signtool.exe" -File |
    Sort-Object { [version]$_.Directory.Parent.Name } -Descending | Select-Object -First 1
if (!$tool) { throw 'Windows SDK SignTool is required.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -TypeDefinition @'
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
public static class PreviewActivation {
    [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IApplicationActivationManager {
        [PreserveSig]
        int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string app,
            [MarshalAs(UnmanagedType.LPWStr)] string args, uint options, out uint processId);
    }
    public static int Launch(string app) {
        var type = Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"), true);
        var manager = (IApplicationActivationManager)Activator.CreateInstance(type);
        try {
            uint id;
            int code = manager.ActivateApplication(app, null, 2 /* AO_NOERRORUI */, out id);
            Marshal.ThrowExceptionForHR(code);
            if (code != 0 || id == 0) throw new InvalidOperationException("No successful activation with a process ID.");
            return checked((int)id);
        } finally { Marshal.ReleaseComObject(manager); }
    }
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int GetPackageFullName(IntPtr process, ref uint length, StringBuilder name);
    public static string Identity(Process process) {
        uint count = 1024;
        var name = new StringBuilder((int)count);
        int code = GetPackageFullName(process.Handle, ref count, name);
        if (code != 0) throw new System.ComponentModel.Win32Exception(code);
        return name.ToString();
    }
}
'@

function Assert-LivePreview {
    $primary.Refresh()
    $instances = @(Get-Process -Name WhiteDragon -ErrorAction SilentlyContinue)
    if ($primary.HasExited -or $instances.Count -ne 1 -or $instances[0].Id -ne $primary.Id -or
        $primary.SessionId -ne $session -or !$primary.Responding -or
        [PreviewActivation]::Identity($primary) -cne $installed.PackageFullName -or
        !(Test-Path -LiteralPath $pets -PathType Container)) {
        throw 'Expected one responsive original packaged process and a newly created Store pet library.'
    }
    $marker = [Threading.EventWaitHandle]::OpenExisting('Local\WhiteDragon_Store_3b03e9e0')
    $marker.Dispose()
}

$folder = (New-Item -ItemType Directory -Path (Join-Path $env:RUNNER_TEMP ('wd-preview-' + [guid]::NewGuid().ToString('N')))).FullName
$copy = Join-Path $folder 'preview.msix'
$public = Join-Path $folder 'preview.cer'
$cert = $null
$primary = $null
$attempted = $false
try {
    Copy-Item -LiteralPath $source.FullName -Destination $copy
    $zip = [IO.Compression.ZipFile]::OpenRead($copy)
    try {
        $entries = @($zip.Entries | Where-Object FullName -eq 'AppxManifest.xml')
        if ($entries.Count -ne 1 -or $entries[0].Length -gt 65536 -or
            ($zip.Entries | Where-Object FullName -eq 'AppxSignature.p7x')) { throw 'Expected one unsigned preview manifest.' }
        $doc = New-Object System.Xml.XmlDocument
        $doc.XmlResolver = $null
        $stream = $entries[0].Open()
        try { $doc.Load($stream) } finally { $stream.Dispose() }
    } finally { $zip.Dispose() }
    $identity = $doc.Package.Identity
    $app = $doc.Package.Applications.Application
    if ($identity.GetAttribute('Name') -cne $name -or $identity.Publisher -cne $publisher -or
        $identity.ProcessorArchitecture -ne 'x64' -or $app.Id -cne 'WhiteDragon' -or
        $app.Executable -cne 'WhiteDragon.exe' -or $app.Extensions.Extension.StartupTask.Enabled -cne 'false') {
        throw 'Refusing to sign a production identity or an unexpected preview.'
    }
    $parameters = @{
        Type = 'Custom'; Subject = $publisher; KeyUsage = 'DigitalSignature'
        CertStoreLocation = 'Cert:\CurrentUser\My'; KeyExportPolicy = 'NonExportable'
        KeyAlgorithm = 'RSA'; KeyLength = 2048; HashAlgorithm = 'SHA256'; NotAfter = (Get-Date).AddHours(2)
        TextExtension = @('2.5.29.37={text}1.3.6.1.5.5.7.3.3','2.5.29.19={text}')
    }
    $cert = New-SelfSignedCertificate @parameters
    & $tool.FullName sign /fd SHA256 /s My /sha1 $cert.Thumbprint $copy
    if ($LASTEXITCODE) { throw "SignTool failed with exit code $LASTEXITCODE." }
    Export-Certificate -Cert $cert -FilePath $public -Type CERT | Out-Null
    Import-Certificate -FilePath $public -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null

    $attempted = $true
    Add-AppxPackage -Path $copy
    $installed = Get-AppxPackage -Name $name
    if (!$installed -or $installed.Publisher -cne $publisher -or $installed.Version -ne $identity.Version -or
        $installed.Architecture -ne 'X64' -or $installed.Status -ne 'Ok') { throw 'Incorrect package registration.' }
    $aumid = $installed.PackageFamilyName + '!WhiteDragon'
    $pets = Join-Path $env:LOCALAPPDATA ('Packages\' + $installed.PackageFamilyName + '\LocalState\WhiteDragon\Pets')
    if (Test-Path -LiteralPath $pets) { throw 'The Store profile is not fresh.' }
    $first = [PreviewActivation]::Launch($aumid)
    $primary = Get-Process -Id $first
    if (!$primary.WaitForInputIdle(20000)) { throw 'First launch did not reach a message loop.' }
    Start-Sleep -Seconds 5
    Assert-LivePreview
    $second = [PreviewActivation]::Launch($aumid)
    Start-Sleep -Seconds 5
    Assert-LivePreview
    Write-Output "Activated $aumid twice ($first, $second). Original process owns Store marker and LocalState\WhiteDragon\Pets."
} finally {
    $errors = @()
    if ($attempted) {
        try {
            $current = Get-AppxPackage -Name $name
            if ($current -and $current.Publisher -ceq $publisher -and $current.Version -eq $identity.Version) {
                Remove-AppxPackage -Package $current.PackageFullName
            }
            if (Get-AppxPackage -Name $name) { throw 'Preview is still registered.' }
            if ($primary -and !$primary.WaitForExit(15000)) { throw 'Preview is still running after uninstall.' }
        } catch { $errors += $_.Exception.Message }
    }
    if ($cert) {
        $trustedPath = 'Cert:\LocalMachine\TrustedPeople\' + $cert.Thumbprint
        $myPath = 'Cert:\CurrentUser\My\' + $cert.Thumbprint
        try {
            if (Test-Path -LiteralPath $trustedPath) { Remove-Item -LiteralPath $trustedPath -Force }
            if (Test-Path -LiteralPath $trustedPath) { throw 'TrustedPeople cleanup failed.' }
        } catch { $errors += $_.Exception.Message }
        try {
            Remove-Item -LiteralPath $myPath -DeleteKey -Force
            if (Test-Path -LiteralPath $myPath) { throw 'Private key cleanup failed.' }
        } catch { $errors += $_.Exception.Message }
    }
    foreach ($path in @($public, $copy)) {
        try { if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force } }
        catch { $errors += $_.Exception.Message }
    }
    try { [IO.Directory]::Delete($folder, $false) } catch { $errors += $_.Exception.Message }
    if ($errors.Count) { throw ('Preview cleanup failed. ' + ($errors -join ' | ')) }
}
Write-Output 'PASS: preview install, package identity, two activations, one live instance, isolated data, uninstall and certificate cleanup.'
