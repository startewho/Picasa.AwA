#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$Rid,
    [Parameter(Mandatory = $true)][string]$PublishDir,
    [Parameter(Mandatory = $true)][string]$OutDir
)

$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..' '..')).Path
$publishAbs = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($PublishDir)
$outAbs = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
$exe = Join-Path $publishAbs 'Picasa.AwA'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
    throw "Missing Linux publish output: $exe"
}
foreach ($required in @('README.md', 'LICENSE')) {
    $source = Join-Path $repoRoot $required
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing repository file: $source" }
}

New-Item -ItemType Directory -Force -Path $outAbs | Out-Null
$packageName = "Picasa.AwA-$Version-$Rid-nativeaot"
$archive = Join-Path $outAbs "$packageName.tar.gz"
if (Test-Path -LiteralPath $archive) { Remove-Item -LiteralPath $archive -Force }

$files = [System.Collections.Generic.List[object]]::new()
$files.Add([pscustomobject]@{ Name = 'Picasa.AwA'; Path = $exe; Executable = $true })
$files.Add([pscustomobject]@{ Name = 'README.md'; Path = (Join-Path $repoRoot 'README.md'); Executable = $false })
$files.Add([pscustomobject]@{ Name = 'LICENSE'; Path = (Join-Path $repoRoot 'LICENSE'); Executable = $false })
$icon512 = Join-Path $repoRoot 'assets' 'app-icon-512.png'
if (Test-Path -LiteralPath $icon512 -PathType Leaf) {
    $files.Add([pscustomobject]@{ Name = 'picasa-awa.png'; Path = $icon512; Executable = $false })
}

$desktopContent = (@(
    '[Desktop Entry]',
    'Type=Application',
    'Name=Picasa.AwA',
    'Comment=Picasa-style image viewer',
    'Exec=Picasa.AwA %f',
    'Icon=picasa-awa',
    'Terminal=false',
    'Categories=Graphics;Viewer;',
    'MimeType=image/jpeg;image/png;image/webp;image/gif;image/tiff;image/bmp;image/x-icon;image/heic;'
) -join "`n") + "`n"
$modeExec = [System.IO.UnixFileMode]::UserRead -bor [System.IO.UnixFileMode]::UserWrite -bor [System.IO.UnixFileMode]::UserExecute -bor
    [System.IO.UnixFileMode]::GroupRead -bor [System.IO.UnixFileMode]::GroupExecute -bor
    [System.IO.UnixFileMode]::OtherRead -bor [System.IO.UnixFileMode]::OtherExecute
$modeFile = [System.IO.UnixFileMode]::UserRead -bor [System.IO.UnixFileMode]::UserWrite -bor
    [System.IO.UnixFileMode]::GroupRead -bor [System.IO.UnixFileMode]::OtherRead
$desktopTemp = Join-Path ([IO.Path]::GetTempPath()) ("picasa-awa-desktop-" + [Guid]::NewGuid().ToString('N') + ".desktop")
try {
    [IO.File]::WriteAllText($desktopTemp, $desktopContent, [Text.UTF8Encoding]::new($false))
    $files.Add([pscustomobject]@{ Name = 'picasa-awa.desktop'; Path = $desktopTemp; Executable = $false })

    $stream = [IO.File]::Open($archive, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
    try {
        $gzip = [System.IO.Compression.GZipStream]::new($stream, [System.IO.Compression.CompressionLevel]::Optimal, $true)
        try {
            $writer = [System.Formats.Tar.TarWriter]::new($gzip, [System.Formats.Tar.TarEntryFormat]::Pax, $true)
            try {
                $dirEntry = [System.Formats.Tar.PaxTarEntry]::new([System.Formats.Tar.TarEntryType]::Directory, "$packageName/")
                $dirEntry.Mode = $modeExec
                $dirEntry.ModificationTime = [DateTimeOffset]::UtcNow
                $writer.WriteEntry($dirEntry)

                foreach ($item in $files) {
                    $entryName = "$packageName/$($item.Name)"
                    $entry = [System.Formats.Tar.PaxTarEntry]::new([System.Formats.Tar.TarEntryType]::RegularFile, $entryName)
                    $entry.Mode = if ($item.Executable) { $modeExec } else { $modeFile }
                    $entry.ModificationTime = [DateTimeOffset]::UtcNow
                    $entry.DataStream = [IO.File]::OpenRead($item.Path)
                    try { $writer.WriteEntry($entry) }
                    finally { $entry.DataStream.Dispose(); $entry.DataStream = $null }
                }
            }
            finally { $writer.Dispose() }
        }
        finally { $gzip.Dispose() }
    }
    finally { $stream.Dispose() }
}
finally {
    if (Test-Path -LiteralPath $desktopTemp) { Remove-Item -LiteralPath $desktopTemp -Force -ErrorAction SilentlyContinue }
}

$file = Get-Item -LiteralPath $archive
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "Packaged Linux: $($file.FullName) ($([Math]::Round($file.Length / 1MB, 2)) MB, sha256=$hash)"
