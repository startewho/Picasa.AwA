#requires -Version 7.0
<#
.SYNOPSIS
Builds (optional) and packages Picasa.AwA for one or more platforms.

.DESCRIPTION
Supported platforms: windows, linux, android, browser, all (host-supported subset).
Packages are written to -OutputDir using the same names as GitHub Release artifacts:
  windows : Picasa.AwA-<version>-<rid>-nativeaot.zip
  linux   : Picasa.AwA-<version>-<rid>-nativeaot.tar.gz
  android : Picasa.AwA-<version>-<rid>-nativeaot.apk (+ mapping-<rid>.txt when present)
  browser : Picasa.AwA-<version>-web-wasm.zip

.EXAMPLE
pwsh tools/package.ps1 -Platform windows -Version 0.14.0
pwsh tools/package.ps1 -Platform windows -Arch all -SkipSmokeTest
pwsh tools/package.ps1 -Platform android -Version 0.14.0 -Arch all
pwsh tools/package.ps1 -Platform browser -Version 0.14.0
pwsh tools/package.ps1 -Platform linux -Arch all -Version 0.14.0
pwsh tools/package.ps1 -Platform windows -SkipPublish   # package existing artifacts/publish/win-x64-nativeaot
#>
[CmdletBinding()]
param(
    [string]$Platform = 'all',
    [ValidateSet('auto', 'x64', 'arm64', 'all')]
    [string]$Arch = 'auto',
    [string[]]$Rid = @(),
    [string]$Version = '0.0.0-local',
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',
    [string]$OutputDir = 'artifacts/package',
    [string]$PublishRoot = 'artifacts/publish',
    [switch]$SkipPublish,
    [switch]$SkipSmokeTest,
    [switch]$SkipTests,
    [string]$AndroidSdkDirectory = '',
    [string]$JavaSdkDirectory = '',
    [string]$AndroidKeystore = '',
    [string]$AndroidKeystorePassword = '',
    [string]$AndroidKeyAlias = '',
    [string]$AndroidKeyPassword = ''
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$ciDir = Join-Path $PSScriptRoot 'ci'

function Resolve-RepoPath([string]$Path) {
    if ([string]::IsNullOrWhiteSpace($Path)) { return $repoRoot }
    if ([IO.Path]::IsPathRooted($Path)) { return [IO.Path]::GetFullPath($Path) }
    return [IO.Path]::GetFullPath((Join-Path $repoRoot $Path))
}

function Invoke-DotNet([string[]]$Arguments) {
    Write-Host "> dotnet $($Arguments -join ' ')"
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed with exit code $LASTEXITCODE" }
}

$isWindowsHost = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)
$isLinuxHost = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Linux)
$hostArch = if ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq [System.Runtime.InteropServices.Architecture]::Arm64) { 'arm64' } else { 'x64' }

# Normalize version (strip leading v; reject path-invalid characters).
$Version = ($Version ?? '').Trim()
if ($Version.StartsWith('v') -or $Version.StartsWith('V')) { $Version = $Version.Substring(1) }
if ([string]::IsNullOrWhiteSpace($Version)) { throw 'Version must not be empty.' }
$invalidChars = [IO.Path]::GetInvalidFileNameChars()
if ($Version.IndexOfAny($invalidChars) -ge 0) { throw "Version contains invalid file-name characters: $Version" }

$outputAbs = Resolve-RepoPath $OutputDir
$publishRootAbs = Resolve-RepoPath $PublishRoot
New-Item -ItemType Directory -Force -Path $outputAbs | Out-Null

$knownPlatforms = @('windows', 'linux', 'android', 'browser')
$requested = [System.Collections.Generic.List[string]]::new()
foreach ($part in ($Platform -split ',')) {
    $p = $part.Trim().ToLowerInvariant()
    if ($p.Length -eq 0) { continue }
    if ($p -eq 'all') { $requested.Add('all'); continue }
    if ($knownPlatforms -notcontains $p) { throw "Unknown platform '$p'. Use windows, linux, android, browser, or all." }
    if (-not $requested.Contains($p)) { $requested.Add($p) }
}
if ($requested.Count -eq 0) { throw 'No platform specified.' }
if ($requested.Contains('all')) {
    $requested.Remove('all') | Out-Null
    $hostPlatforms = [System.Collections.Generic.List[string]]::new()
    if ($isWindowsHost) { $hostPlatforms.AddRange([string[]]@('windows', 'android', 'browser')) }
    elseif ($isLinuxHost) { $hostPlatforms.AddRange([string[]]@('linux', 'android', 'browser')) }
    else { $hostPlatforms.Add('browser') }
    foreach ($p in $hostPlatforms) { if (-not $requested.Contains($p)) { $requested.Add($p) } }
    Write-Host "Platform 'all' on this host -> $($requested -join ', ')"
}

$ridToPlatform = @{
    'win-x64'      = 'windows'
    'win-arm64'    = 'windows'
    'linux-x64'    = 'linux'
    'linux-arm64'  = 'linux'
    'android-arm64' = 'android'
    'android-x64'  = 'android'
    'browser-wasm' = 'browser'
}

$targets = [System.Collections.Generic.List[object]]::new()
function Add-Target([string]$TargetPlatform, [string]$TargetRid) {
    $targets.Add([pscustomobject]@{
        Platform   = $TargetPlatform
        Rid        = $TargetRid
        PublishDir = switch ($TargetPlatform) {
            'windows' { Join-Path $publishRootAbs "$TargetRid-nativeaot" }
            'linux'   { Join-Path $publishRootAbs "$TargetRid-nativeaot" }
            'android' { Join-Path $publishRootAbs $TargetRid }
            default   { Join-Path $publishRootAbs 'browser-wasm' }
        }
    })
}

if ($Rid.Count -gt 0) {
    foreach ($rawRid in $Rid) {
        foreach ($r in ($rawRid -split ',')) {
            $ridName = $r.Trim().ToLowerInvariant()
            if ($ridName.Length -eq 0) { continue }
            if (-not $ridToPlatform.ContainsKey($ridName)) {
                throw "Unknown RID '$ridName'. Known RIDs: $($ridToPlatform.Keys -join ', ')"
            }
            $ridPlatform = $ridToPlatform[$ridName]
            if ($requested.Contains($ridPlatform)) { Add-Target $ridPlatform $ridName }
        }
    }
    if ($targets.Count -eq 0) { throw 'No RID matches the requested platform(s).' }
}
else {
    foreach ($p in $requested) {
        switch ($p) {
            'windows' {
                $rids = switch ($Arch) {
                    'x64'   { @('win-x64') }
                    'arm64' { @('win-arm64') }
                    'all'   { @('win-x64', 'win-arm64') }
                    default { @(if ($isWindowsHost -and $hostArch -eq 'arm64') { 'win-arm64' } else { 'win-x64' }) }
                }
                foreach ($r in $rids) { Add-Target 'windows' $r }
            }
            'linux' {
                $rids = switch ($Arch) {
                    'x64'   { @('linux-x64') }
                    'arm64' { @('linux-arm64') }
                    'all'   { @('linux-x64', 'linux-arm64') }
                    default { @(if ($isLinuxHost -and $hostArch -eq 'arm64') { 'linux-arm64' } else { 'linux-x64' }) }
                }
                foreach ($r in $rids) { Add-Target 'linux' $r }
            }
            'android' {
                $rids = switch ($Arch) {
                    'x64'   { @('android-x64') }
                    'arm64' { @('android-arm64') }
                    'all'   { @('android-arm64', 'android-x64') }
                    default { @('android-arm64') }
                }
                foreach ($r in $rids) { Add-Target 'android' $r }
            }
            'browser' { Add-Target 'browser' 'browser-wasm' }
        }
    }
}

# Early host/toolchain validation.
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if ($null -eq $dotnet) { throw 'dotnet SDK (10/11) is required.' }
if (-not $SkipPublish) {
    foreach ($t in $targets) {
        if ($t.Platform -eq 'windows' -and -not $isWindowsHost) {
            throw "Publishing Windows NativeAOT ($($t.Rid)) requires a Windows host. Use -SkipPublish to package a prebuilt output, or run on Windows."
        }
        if ($t.Platform -eq 'linux' -and -not $isLinuxHost) {
            throw "Publishing Linux NativeAOT ($($t.Rid)) requires a Linux host (with clang/zlib). Use -SkipPublish to package a prebuilt output, or run on Linux."
        }
        if ($t.Platform -eq 'android' -and -not ($isWindowsHost -or $isLinuxHost)) {
            throw 'Publishing Android NativeAOT requires Windows or Linux with the .NET Android workload.'
        }
    }
}
else {
    Write-Host 'SkipPublish: packaging existing publish outputs (smoke tests skipped).'
}

Write-Host "Picasa.AwA packaging $Version ($Configuration)"
foreach ($t in $targets) { Write-Host "  target: $($t.Platform) $($t.Rid) <- $($t.PublishDir)" }

if (-not $SkipPublish -and -not $SkipTests) {
    Invoke-DotNet @('test', 'tests/Picasa.AwA.Tests/Picasa.AwA.Tests.csproj', '-c', $Configuration, '--nologo')
}

function Publish-Target($Target) {
    $out = $Target.PublishDir
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    switch ($Target.Platform) {
        'windows' {
            Invoke-DotNet @(
                'publish', 'src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj',
                '-c', $Configuration, '-r', $Target.Rid,
                '-p:NativeAot=true', "-p:Version=$Version",
                '-o', $out
            )
        }
        'linux' {
            Invoke-DotNet @(
                'publish', 'src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj',
                '-c', $Configuration, '-r', $Target.Rid,
                '-p:NativeAot=true', "-p:Version=$Version",
                '-o', $out
            )
        }
        'android' {
            $publishArgs = [System.Collections.Generic.List[string]]::new()
            foreach ($a in @(
                'publish', 'src/Picasa.AwA.Android/Picasa.AwA.Android.csproj',
                '-c', $Configuration, '-f', 'net11.0-android', '-r', $Target.Rid,
                '-p:AndroidPackageFormat=apk', "-p:Version=$Version",
                '-p:ContinuousIntegrationBuild=true', '-o', $out
            )) { $publishArgs.Add($a) }

            $sdk = $AndroidSdkDirectory
            if (-not $sdk) { $sdk = $env:ANDROID_HOME }
            if (-not $sdk) { $sdk = $env:ANDROID_SDK_ROOT }
            if ($sdk) { $publishArgs.Add("-p:AndroidSdkDirectory=$sdk") }
            $jdk = $JavaSdkDirectory
            if (-not $jdk) { $jdk = $env:JAVA_HOME }
            if ($jdk) { $publishArgs.Add("-p:JavaSdkDirectory=$jdk") }

            $keystoreValue = $AndroidKeystore
            $keystoreIsBase64 = $false
            if (-not $keystoreValue) {
                if ($env:ANDROID_KEYSTORE) { $keystoreValue = $env:ANDROID_KEYSTORE }
                elseif ($env:ANDROID_KEYSTORE_BASE64) { $keystoreValue = $env:ANDROID_KEYSTORE_BASE64; $keystoreIsBase64 = $true }
            }
            $tempKeystore = $null
            if ($keystoreValue) {
                $storePass = if ($AndroidKeystorePassword) { $AndroidKeystorePassword } else { $env:ANDROID_KEYSTORE_PASSWORD }
                $alias = if ($AndroidKeyAlias) { $AndroidKeyAlias } else { $env:ANDROID_KEY_ALIAS }
                $keyPass = if ($AndroidKeyPassword) { $AndroidKeyPassword } else { $env:ANDROID_KEY_PASSWORD }
                if (-not $storePass -or -not $alias -or -not $keyPass) {
                    throw 'Release keystore requires AndroidKeystorePassword/ANDROID_KEYSTORE_PASSWORD, AndroidKeyAlias/ANDROID_KEY_ALIAS and AndroidKeyPassword/ANDROID_KEY_PASSWORD.'
                }
                $keystorePath = $null
                if (-not $keystoreIsBase64) {
                    $resolvedKey = if ([IO.Path]::IsPathRooted($keystoreValue)) { $keystoreValue } else { Join-Path $repoRoot $keystoreValue }
                    if (Test-Path -LiteralPath $resolvedKey -PathType Leaf) { $keystorePath = $resolvedKey }
                }
                if (-not $keystorePath) {
                    try { $keystoreBytes = [Convert]::FromBase64String($keystoreValue) }
                    catch { throw 'AndroidKeystore is neither an existing file path nor valid Base64.' }
                    $tempKeystore = Join-Path ([IO.Path]::GetTempPath()) "picasa-awa-$($Target.Rid)-$([Guid]::NewGuid().ToString('N')).keystore"
                    [IO.File]::WriteAllBytes($tempKeystore, $keystoreBytes)
                    $keystorePath = $tempKeystore
                }
                $publishArgs.Add('-p:AndroidKeyStore=true')
                $publishArgs.Add("-p:AndroidSigningKeyStore=$keystorePath")
                $publishArgs.Add("-p:AndroidSigningStorePass=$storePass")
                $publishArgs.Add("-p:AndroidSigningKeyAlias=$alias")
                $publishArgs.Add("-p:AndroidSigningKeyPass=$keyPass")
                Write-Host "Android signing: release keystore"
            }
            else {
                Write-Host 'Android signing: default debug keystore (set AndroidKeystore + passwords or ANDROID_KEYSTORE* env vars for release signing)'
            }
            try { Invoke-DotNet $publishArgs.ToArray() }
            finally {
                if ($tempKeystore -and (Test-Path -LiteralPath $tempKeystore)) { Remove-Item -LiteralPath $tempKeystore -Force -ErrorAction SilentlyContinue }
            }
        }
        'browser' {
            Invoke-DotNet @(
                'publish', 'src/Picasa.AwA.Browser/Picasa.AwA.Browser.csproj',
                '-c', $Configuration, "-p:Version=$Version",
                '-o', $out
            )
        }
    }
}

function Test-DesktopSmoke($Target) {
    if ($SkipPublish -or $SkipSmokeTest) { return }
    if ($Target.Platform -eq 'windows') {
        if (-not $isWindowsHost) { return }
        $targetArch = if ($Target.Rid -eq 'win-arm64') { 'arm64' } else { 'x64' }
        if ($targetArch -ne $hostArch) { Write-Host "Skip smoke test for $($Target.Rid) on $hostArch host."; return }
        $exe = Join-Path $Target.PublishDir 'Picasa.AwA.exe'
        if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Missing published exe: $exe" }
        Write-Host "Smoke test: $exe --software --smoke-test --smoke-settings"
        $proc = Start-Process -FilePath $exe -ArgumentList @('--software', '--smoke-test', '--smoke-settings') -PassThru
        if (-not $proc.WaitForExit(30000)) {
            try { $proc.Kill() } catch { }
            throw 'Desktop smoke test timed out after 30s.'
        }
        if ($proc.ExitCode -ne 0) { throw "Desktop smoke test failed with exit code $($proc.ExitCode)." }
        Write-Host 'Desktop smoke test passed.'
    }
    elseif ($Target.Platform -eq 'linux') {
        if (-not $isLinuxHost) { return }
        $targetArch = if ($Target.Rid -eq 'linux-arm64') { 'arm64' } else { 'x64' }
        if ($targetArch -ne $hostArch) { Write-Host "Skip smoke test for $($Target.Rid) on $hostArch host."; return }
        $exe = Join-Path $Target.PublishDir 'Picasa.AwA'
        if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Missing published executable: $exe" }
        if (Get-Command xvfb-run -ErrorAction SilentlyContinue) {
            & xvfb-run -a -s '-screen 0 1440x900x24' timeout 25s $exe --software --smoke-test
        }
        else {
            & timeout 25s $exe --software --smoke-test
        }
        if ($LASTEXITCODE -ne 0) { throw "Linux smoke test failed with exit code $LASTEXITCODE." }
        Write-Host 'Linux smoke test passed.'
    }
}

function Package-Target($Target) {
    $rid = $Target.Rid
    $pubDir = $Target.PublishDir
    switch ($Target.Platform) {
        'windows' {
            & (Join-Path $ciDir 'package-windows.ps1') -Version $Version -Rid $rid -PublishDir $pubDir -OutDir $outputAbs
        }
        'linux' {
            & (Join-Path $ciDir 'package-linux.ps1') -Version $Version -Rid $rid -PublishDir $pubDir -OutDir $outputAbs
        }
        'android' {
            & (Join-Path $ciDir 'package-android.ps1') -Version $Version -Rid $rid -PublishDir $pubDir -OutDir $outputAbs
        }
        'browser' {
            & (Join-Path $ciDir 'package-browser.ps1') -Version $Version -PublishDir $pubDir -OutDir $outputAbs
        }
    }
    if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { throw "Packaging failed for $($Target.Platform) $rid (exit $LASTEXITCODE)." }
}

Push-Location $repoRoot
try {
    foreach ($t in $targets) {
        if (-not $SkipPublish) {
            Write-Host "=== Publishing $($t.Platform) $($t.Rid) ==="
            Publish-Target $t
            Test-DesktopSmoke $t
        }
        Write-Host "=== Packaging $($t.Platform) $($t.Rid) ==="
        Package-Target $t
    }
}
finally {
    Pop-Location
}

Write-Host ''
Write-Host 'Packaged outputs:'
Get-ChildItem -LiteralPath $outputAbs -File | Sort-Object Name | ForEach-Object {
    Write-Host ("  {0}  ({1:N2} MB)" -f $_.FullName, ($_.Length / 1MB))
}
