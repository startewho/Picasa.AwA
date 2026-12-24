#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$Rid,
    [Parameter(Mandatory = $true)][string]$PublishDir,
    [Parameter(Mandatory = $true)][string]$OutDir
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..' '..')).Path
$publishAbs = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($PublishDir)
$outAbs = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
$exe = Join-Path $publishAbs 'Picasa.AwA.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
    throw "Missing Windows publish output: $exe"
}
foreach ($required in @('README.md', 'LICENSE')) {
    $source = Join-Path $repoRoot $required
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing repository file: $source" }
}

New-Item -ItemType Directory -Force -Path $outAbs | Out-Null
$packageName = "Picasa.AwA-$Version-$Rid-nativeaot"
$zip = Join-Path $outAbs "$packageName.zip"
$stage = Join-Path $outAbs ".stage-$packageName-$([Guid]::NewGuid().ToString('N'))"
try {
    New-Item -ItemType Directory -Force -Path $stage | Out-Null
    Copy-Item -LiteralPath $exe -Destination $stage
    Copy-Item -LiteralPath (Join-Path $repoRoot 'README.md') -Destination $stage
    Copy-Item -LiteralPath (Join-Path $repoRoot 'LICENSE') -Destination $stage
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $stage,
        $zip,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $false)
}
finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue }
}

$file = Get-Item -LiteralPath $zip
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "Packaged Windows: $($file.FullName) ($([Math]::Round($file.Length / 1MB, 2)) MB, sha256=$hash)"
