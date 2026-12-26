# Run from any working directory. Requires Windows PowerShell 5.1 or PowerShell 7.
[CmdletBinding()]
param(
    [string] $OutputPath = (Join-Path $PSScriptRoot '../dist/MoonBun.petpack')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
$source = Join-Path $PSScriptRoot 'MoonBun'
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
if ([IO.Path]::GetExtension($destination) -ne '.petpack') {
    throw 'OutputPath must end in .petpack.'
}

# Include only files named by the manifest. A .petpack is an ordinary ZIP with
# the manifest at its root and forward slashes in frame names.
$manifest = Get-Content -Raw -LiteralPath (Join-Path $source 'pet.json') -Encoding UTF8 | ConvertFrom-Json
if ($manifest.formatVersion -ne 1 -or !$manifest.animations.idle.frames) {
    throw 'Expected a version 1 manifest containing an idle animation.'
}
$entries = [System.Collections.Generic.List[string]]::new()
$entries.Add('pet.json')
foreach ($action in $manifest.animations.PSObject.Properties) {
    foreach ($frame in $action.Value.frames) {
        if ($frame -cnotmatch '^[A-Za-z0-9_-]+/[0-9]+\.png$') {
            throw "Unexpected example frame path: $frame"
        }
        if (!$entries.Contains($frame)) { $entries.Add($frame) }
    }
}

# Build in memory so a missing frame never truncates the previous package.
$memory = [IO.MemoryStream]::new()
try {
    $zip = [IO.Compression.ZipArchive]::new($memory, [IO.Compression.ZipArchiveMode]::Create, $true)
    try {
        foreach ($name in $entries) {
            $data = [IO.File]::ReadAllBytes((Join-Path $source $name))
            $entry = $zip.CreateEntry($name, [IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime = [DateTimeOffset]::new(2000, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
            $target = $entry.Open()
            try { $target.Write($data, 0, $data.Length) } finally { $target.Dispose() }
        }
    } finally { $zip.Dispose() }
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
    [IO.File]::WriteAllBytes($destination, $memory.ToArray())
} finally { $memory.Dispose() }

Write-Output $destination
