[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$MsiPath = "",
    [string]$OutputRoot = "",
    [string]$ReleaseDate = (Get-Date -Format "yyyy-MM-dd"),
    [string]$Repository = "konraddeleon55/Watch264"
)

$ErrorActionPreference = "Stop"

$scriptDir = $PSScriptRoot
$repoRoot = (Resolve-Path (Join-Path $scriptDir "..\..")).Path

if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $OutputRoot = Join-Path $scriptDir "manifests"
}

if ([string]::IsNullOrWhiteSpace($MsiPath)) {
    $searchDir = Join-Path $repoRoot "Watch264.Installer\bin"
    $candidate = Get-ChildItem -Path $searchDir -Filter "Watch264-*.msi" -Recurse -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if ($null -eq $candidate) {
        throw "No Watch264-*.msi file found under '$searchDir'. Build the installer first or pass -MsiPath."
    }
    $fullMsiPath = $candidate.FullName
}
else {
    $resolved = Resolve-Path -Path $MsiPath -ErrorAction Stop
    $fullMsiPath = $resolved.Path
}

if (-not (Test-Path -Path $fullMsiPath -PathType Leaf)) {
    throw "MSI file not found: '$fullMsiPath'"
}

$msiProps = @{}
$targetKeys = @("ProductCode", "UpgradeCode", "ProductName", "ProductVersion", "Manufacturer")

$installer = $null
$database = $null
$view = $null
$record = $null

try {
    $installer = New-Object -ComObject WindowsInstaller.Installer
    $database = $installer.OpenDatabase($fullMsiPath, 0)
    $view = $database.OpenView("SELECT Property, Value FROM Property")
    $view.Execute()

    while ($null -ne ($record = $view.Fetch())) {
        try {
            $key = $record.StringData(1)
            if ($targetKeys -contains $key) {
                $msiProps[$key] = $record.StringData(2)
            }
        }
        finally {
            [void][System.Runtime.InteropServices.Marshal]::FinalReleaseComObject($record)
            $record = $null
        }
    }
}
finally {
    if ($null -ne $view) {
        try { $view.Close() } catch { }
        [void][System.Runtime.InteropServices.Marshal]::FinalReleaseComObject($view)
    }
    if ($null -ne $database) {
        [void][System.Runtime.InteropServices.Marshal]::FinalReleaseComObject($database)
    }
    if ($null -ne $installer) {
        [void][System.Runtime.InteropServices.Marshal]::FinalReleaseComObject($installer)
    }
}

foreach ($requiredKey in @("ProductCode", "UpgradeCode", "ProductVersion")) {
    if ([string]::IsNullOrWhiteSpace($msiProps[$requiredKey])) {
        throw "Failed to read '$requiredKey' from MSI '$fullMsiPath'."
    }
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = $msiProps["ProductVersion"]
}

$Version = $Version.Trim() -replace '^v', ''
if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Version '$Version' is invalid. Expected semantic version '<major>.<minor>.<patch>' (e.g. 1.0.0)."
}

$productCode = $msiProps["ProductCode"]
$upgradeCode = $msiProps["UpgradeCode"]
$sha256 = (Get-FileHash -Path $fullMsiPath -Algorithm SHA256).Hash.ToUpperInvariant()

$packageId = "DarnokTechnologies.Watch264"
$manifestDir = Join-Path $OutputRoot "d\DarnokTechnologies\Watch264\$Version"
New-Item -ItemType Directory -Path $manifestDir -Force | Out-Null

$installerUrl = "https://github.com/$Repository/releases/download/v$Version/Watch264-$Version-x64.msi"
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)

function Write-ManifestFile {
    param(
        [string]$Path,
        [string]$Content
    )
    $normalized = ($Content -replace "`r`n", "`n").TrimEnd("`n") + "`n"
    [System.IO.File]::WriteAllText($Path, $normalized, $utf8NoBom)
}

$versionYaml = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.version.1.10.0.schema.json

PackageIdentifier: $packageId
PackageVersion: $Version
DefaultLocale: en-US
ManifestType: version
ManifestVersion: 1.10.0
"@

$installerYaml = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.installer.1.10.0.schema.json

PackageIdentifier: $packageId
PackageVersion: $Version
InstallerLocale: en-US
MinimumOSVersion: 10.0.0.0
InstallerType: wix
Scope: machine
InstallModes:
- interactive
- silent
- silentWithProgress
UpgradeBehavior: install
FileExtensions:
- 264
- avc
- h264
ReleaseDate: $ReleaseDate
AppsAndFeaturesEntries:
- DisplayName: Watch264
  Publisher: Darnok Technologies, Inc.
  DisplayVersion: $Version
  ProductCode: '$productCode'
  UpgradeCode: '$upgradeCode'
  InstallerType: msi
Installers:
- Architecture: x64
  InstallerUrl: $installerUrl
  InstallerSha256: $sha256
  ProductCode: '$productCode'
ManifestType: installer
ManifestVersion: 1.10.0
"@

$localeYaml = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.defaultLocale.1.10.0.schema.json

PackageIdentifier: $packageId
PackageVersion: $Version
PackageLocale: en-US
Publisher: Darnok Technologies, Inc.
PublisherUrl: https://github.com/$Repository
PublisherSupportUrl: https://github.com/$Repository/issues
Author: Darnok Technologies, Inc.
PackageName: Watch264
PackageUrl: https://github.com/$Repository
License: MIT
LicenseUrl: https://github.com/$Repository/blob/master/LICENSE
Copyright: Copyright (c) 2026 Darnok Technologies, Inc. All rights reserved.
CopyrightUrl: https://github.com/$Repository/blob/master/LICENSE
ShortDescription: A fast, frame-accurate raw H.264 Annex-B bitstream player and inspector for Windows.
Description: |-
  Watch264 is a Windows desktop player and bitstream inspector for raw H.264 Annex-B elementary streams (.264, .h264, .avc).
  It supports parallel NAL indexing, frame-accurate scrubbing and stepping, IDR keyframe navigation, SPS/slice inspection, zoom/pan, lossless MP4 remuxing, and PNG snapshots.
Moniker: watch264
Tags:
- annex-b
- avc
- bitstream
- ffmpeg
- h264
- media-player
- video
- video-inspector
ReleaseNotesUrl: https://github.com/$Repository/releases/tag/v$Version
ManifestType: defaultLocale
ManifestVersion: 1.10.0
"@

Write-ManifestFile -Path (Join-Path $manifestDir "$packageId.yaml") -Content $versionYaml
Write-ManifestFile -Path (Join-Path $manifestDir "$packageId.installer.yaml") -Content $installerYaml
Write-ManifestFile -Path (Join-Path $manifestDir "$packageId.locale.en-US.yaml") -Content $localeYaml

Write-Host "Generated WinGet manifests at: $manifestDir"
Write-Host "  InstallerUrl : $installerUrl"
Write-Host "  ProductCode  : $productCode"
Write-Host "  UpgradeCode  : $upgradeCode"
Write-Host "  SHA256       : $sha256"
