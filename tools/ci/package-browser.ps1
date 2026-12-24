#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$PublishDir,
    [Parameter(Mandatory = $true)][string]$OutDir
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$publishAbs = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($PublishDir)
$outAbs = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
$wwwroot = Join-Path $publishAbs 'wwwroot'
if (-not (Test-Path -LiteralPath $wwwroot -PathType Container)) {
    throw "Missing browser publish output: $wwwroot"
}
foreach ($required in @('index.html', 'picasa-browser.js', '.nojekyll', '_framework', '_content')) {
    $path = Join-Path $wwwroot $required
    if (-not (Test-Path -LiteralPath $path)) { throw "Incomplete browser publish output; missing $required in $wwwroot" }
}

New-Item -ItemType Directory -Force -Path $outAbs | Out-Null
$zip = Join-Path $outAbs "Picasa.AwA-$Version-web-wasm.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
[System.IO.Compression.ZipFile]::CreateFromDirectory(
    $wwwroot,
    $zip,
    [System.IO.Compression.CompressionLevel]::Optimal,
    $false)

$file = Get-Item -LiteralPath $zip
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "Packaged Browser: $($file.FullName) ($([Math]::Round($file.Length / 1MB, 2)) MB, sha256=$hash)"
