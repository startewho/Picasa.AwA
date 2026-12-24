#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$Rid,
    [Parameter(Mandatory = $true)][string]$PublishDir,
    [Parameter(Mandatory = $true)][string]$OutDir
)

$ErrorActionPreference = 'Stop'

$publishAbs = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($PublishDir)
$outAbs = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
if (-not (Test-Path -LiteralPath $publishAbs -PathType Container)) {
    throw "Missing Android publish directory: $publishAbs"
}
$apk = Get-ChildItem -LiteralPath $publishAbs -Filter '*-Signed.apk' -File |
    Sort-Object LastWriteTimeUtc -Descending |
    Select-Object -First 1
if ($null -eq $apk) {
    throw "No signed APK (*-Signed.apk) found in $publishAbs"
}

New-Item -ItemType Directory -Force -Path $outAbs | Out-Null
$dest = Join-Path $outAbs "Picasa.AwA-$Version-$Rid-nativeaot.apk"
Copy-Item -LiteralPath $apk.FullName -Destination $dest -Force

$mapping = Join-Path $publishAbs 'mapping.txt'
if (Test-Path -LiteralPath $mapping -PathType Leaf) {
    Copy-Item -LiteralPath $mapping -Destination (Join-Path $outAbs "mapping-$Rid.txt") -Force
}

$file = Get-Item -LiteralPath $dest
$hash = (Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "Packaged Android: $($file.FullName) ($([Math]::Round($file.Length / 1MB, 2)) MB, sha256=$hash)"
