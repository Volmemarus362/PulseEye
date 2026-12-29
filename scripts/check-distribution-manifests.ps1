#Requires -Version 5.1
<#
.SYNOPSIS
  Checks the winget and Scoop manifests in this repository against the project version
  and a SHA256SUMS.txt taken from a published GitHub release.
.DESCRIPTION
  The manifests must always point at the PUBLISHED release assets. Local files in dist\
  are rebuilt with new timestamps and have different SHA-256 values, so do not use
  dist\SHA256SUMS.txt for this check.

  Download the checksum file from the release first:
    Invoke-WebRequest https://github.com/Volmemarus362/PulseEye/releases/download/v4.0.6/SHA256SUMS.txt -OutFile sums.txt
  Then run:
    powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\check-distribution-manifests.ps1 -SumsPath .\sums.txt
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$SumsPath,
    [string]$Version = '',
    [string]$Tag = '',
    [string]$Repository = 'Volmemarus362/PulseEye'
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
if (-not $Version) {
    $Version = ([xml](Get-Content -LiteralPath (Join-Path $repo 'PulseEye.csproj') -Raw)).Project.PropertyGroup.Version | Select-Object -First 1
}
if (-not $Version) { throw 'Cannot read Version from PulseEye.csproj' }
if (-not $Tag) { $Tag = "v$Version" }
if (-not (Test-Path -LiteralPath $SumsPath -PathType Leaf)) { throw "SHA256SUMS.txt not found: $SumsPath" }

$sums = @{}
foreach ($line in Get-Content -LiteralPath $SumsPath) {
    if ($line -match '^\s*([0-9a-fA-F]{64})\s+\*?(.+?)\s*$') {
        $sums[$Matches[2].Trim()] = $Matches[1].ToLowerInvariant()
    }
}
$zipName = "PulseEye-$Version-win-x64.zip"
$setupName = "PulseEye-Setup-$Version.exe"
$baseUrl = "https://github.com/$Repository/releases/download/$Tag"
$failures = 0

function Check([bool]$ok, [string]$what) {
    if ($ok) { Write-Host "PASS: $what" }
    else { Write-Host "FAIL: $what"; $script:failures++ }
}
function Read-Text([string]$path) { return [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8) }
function Field([string]$text, [string]$name) {
    if ($text -match ('(?m)^\s*' + [regex]::Escape($name) + ':\s*(\S.*?)\s*$')) { return $Matches[1].Trim().Trim('"').Trim("'") }
    return $null
}

Check ($sums.ContainsKey($zipName)) "SHA256SUMS.txt has $zipName"
Check ($sums.ContainsKey($setupName)) "SHA256SUMS.txt has $setupName"

# ---- winget ----
$wingetDir = Join-Path $repo 'winget'
$files = @(
    'Volmemarus362.PulseEye.yaml',
    'Volmemarus362.PulseEye.installer.yaml',
    'Volmemarus362.PulseEye.locale.en-US.yaml',
    'Volmemarus362.PulseEye.locale.ru-RU.yaml'
)
foreach ($name in $files) {
    $path = Join-Path $wingetDir $name
    Check (Test-Path -LiteralPath $path -PathType Leaf) "winget manifest exists: $name"
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { continue }
    $text = Read-Text $path
    Check ((Field $text 'PackageIdentifier') -eq 'Volmemarus362.PulseEye') "$name PackageIdentifier is Volmemarus362.PulseEye"
    Check ((Field $text 'PackageVersion') -eq $Version) "$name PackageVersion is $Version"
}

$installerPath = Join-Path $wingetDir 'Volmemarus362.PulseEye.installer.yaml'
if (Test-Path -LiteralPath $installerPath -PathType Leaf) {
    $text = Read-Text $installerPath
    $expectedUrl = "$baseUrl/$setupName"
    Check ($text -match '(?m)^\s*Installers:\s*$') 'winget installer lists Installers'
    Check ($text -match ('(?m)^\s*InstallerUrl:\s*' + [regex]::Escape($expectedUrl) + '\s*$')) "winget InstallerUrl points to the published setup on $Tag"
    $sha = Field $text 'InstallerSha256'
    Check ($sha -and $sha.ToLowerInvariant() -eq $sums[$setupName]) 'winget InstallerSha256 matches published SHA256SUMS.txt'
}

# ---- Scoop ----
$scoopPath = Join-Path $repo 'scoop\pulseeye.json'
Check (Test-Path -LiteralPath $scoopPath -PathType Leaf) 'Scoop manifest exists: scoop\pulseeye.json'
if (Test-Path -LiteralPath $scoopPath -PathType Leaf) {
    $scoop = (Read-Text $scoopPath) | ConvertFrom-Json
    $arch = $scoop.architecture.'64bit'
    Check ($scoop.version -eq $Version) "Scoop version is $Version"
    Check ($arch.url -eq "$baseUrl/$zipName") "Scoop url points to the published ZIP on $Tag"
    Check ($arch.hash.ToLowerInvariant() -eq $sums[$zipName]) 'Scoop hash matches published SHA256SUMS.txt'
    $extractDir = if ($scoop.extract_dir) { $scoop.extract_dir } else { $arch.extract_dir }
    Check ($extractDir -eq "PulseEye-$Version-win-x64") 'Scoop extract_dir matches ZIP folder name'
    Check (($scoop.checkver -eq 'github') -or ($scoop.checkver.github -eq 'https://github.com/Volmemarus362/PulseEye')) 'Scoop checkver uses github'
}

if ($failures -gt 0) {
    Write-Host "TOTAL: $failures check(s) failed"
    exit 1
}
Write-Host 'TOTAL: all checks passed'
exit 0
