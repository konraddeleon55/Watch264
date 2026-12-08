[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$Version = "",
    [switch]$FrameworkDependent
)

$ErrorActionPreference = "Stop"

$repoRoot = $PSScriptRoot
$wixProj = Join-Path $repoRoot "Watch264.Installer\Watch264.Installer.wixproj"
$selfContained = if ($FrameworkDependent) { "false" } else { "true" }

$buildArgs = @(
    "build"
    $wixProj
    "-c", $Configuration
    "-p:SelfContained=$selfContained"
)

if (-not [string]::IsNullOrWhiteSpace($Version)) {
    $buildArgs += "-p:Version=$Version"
}

Write-Host "Building Watch264 installer ($Configuration, SelfContained=$selfContained)..."
& dotnet @buildArgs
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$binDir = Join-Path $repoRoot "Watch264.Installer\bin\x64\$Configuration"
if (-not (Test-Path $binDir)) {
    $binDir = Join-Path $repoRoot "Watch264.Installer\bin\$Configuration"
}

$msi = Get-ChildItem -Path $binDir -Filter "*.msi" -Recurse -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1

if ($null -eq $msi) {
    throw "Build succeeded but no .msi file was found under '$binDir'."
}

$sizeMb = [Math]::Round($msi.Length / 1MB, 2)
Write-Host "Installer built successfully: $($msi.FullName) ($sizeMb MB)"
