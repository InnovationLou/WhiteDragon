[CmdletBinding()]
param([Parameter(Mandatory)][string]$Setup)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:WD_RUNNER_ENVIRONMENT -ne 'github-hosted' -or
    $env:RUNNER_OS -ne 'Windows' -or ![Environment]::Is64BitProcess) {
    throw 'Run this test only on disposable GitHub-hosted Windows x64 runners.'
}

function Invoke-SilentSetup([string]$File, [string[]]$Options = @()) {
    $flags = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') + $Options
    $process = Start-Process -FilePath $File -ArgumentList $flags -Wait -PassThru -WindowStyle Hidden
    if ($process.ExitCode -ne 0) { throw "$File exited with $($process.ExitCode)" }
}

$name = '白龙娘 WhiteDragon'
$dir = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\WhiteDragon'
$exe = Join-Path $dir 'WhiteDragon.exe'
$group = Join-Path ([Environment]::GetFolderPath('Programs')) $name
$desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) "$name.lnk"
$links = @{
    $desktop = ''
    (Join-Path $group "$name.lnk") = ''
    (Join-Path $group '角色与设置.lnk') = '--settings'
}
$entry = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{271FB899-E6DC-4CB3-9278-F7E86838D532}_is1'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
function Assert-NoStartup {
    if ((Get-ItemProperty -LiteralPath $run -ErrorAction SilentlyContinue).WhiteDragon -ne $null) {
        throw 'Unexpected WhiteDragon login entry.'
    }
    if (Get-Process -Name WhiteDragon -ErrorAction SilentlyContinue) { throw 'Unexpected running desktop pet.' }
}
Assert-NoStartup
foreach ($path in @($dir, $group, $desktop, $entry)) {
    if (Test-Path -LiteralPath $path) { throw "Existing installation detected at $path" }
}

Invoke-SilentSetup (Resolve-Path -LiteralPath $Setup).Path @('/TASKS=desktopicon', '/SP-')
$uninstaller = Join-Path $dir 'unins000.exe'
try {
    Assert-NoStartup
    foreach ($path in @($exe, $uninstaller, "$dir\MoonBun.petpack", "$dir\LICENSE", "$dir\ASSETS.md")) {
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing installed file $path" }
    }
    if ((Get-ItemPropertyValue -LiteralPath $entry -Name DisplayName) -ne $name) { throw 'Incorrect uninstall entry.' }
    # Resolve the original Unicode shortcut through Explorer. Legacy WSH
    # CreateShortcut can open a new, empty link on a non-Chinese code page.
    $shell = New-Object -ComObject Shell.Application
    foreach ($path in $links.Keys) {
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing shortcut $path" }
        $item = $shell.NameSpace((Split-Path -Parent $path)).ParseName((Split-Path -Leaf $path))
        if (!$item.IsLink) { throw "Invalid link $path" }
        $link = $item.GetLink
        $cwd = [Environment]::ExpandEnvironmentVariables([string]$link.WorkingDirectory).TrimEnd('\')
        if ($link.Path -ne $exe -or [string]$link.Arguments -ne $links[$path] -or $cwd -ne $dir) {
            throw "Incorrect shortcut $path -> [$($link.Path)] [$($link.Arguments)] [$cwd], expected [$exe] [$($links[$path])] [$dir]"
        }
    }
} finally {
    if (Test-Path -LiteralPath $uninstaller -PathType Leaf) { Invoke-SilentSetup $uninstaller }
}
Assert-NoStartup
foreach ($path in @($exe, $entry, $uninstaller) + @($links.Keys)) {
    if (Test-Path -LiteralPath $path) { throw "Uninstall left behind $path" }
}
Write-Output 'PASS: per-user install, shortcuts, silent launch policy and uninstall.'
