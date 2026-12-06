# SOAXA2 directory bootstrapper
# Run from an elevated PowerShell session when creating the Program Files tree.
[CmdletBinding()]
param(
    [string]$InstallRoot = (Join-Path $env:ProgramFiles "SOAXA2"),
    [string]$UserDataRoot = (Join-Path $env:LOCALAPPDATA "SOAXA2")
)

$ErrorActionPreference = "Stop"

$installDirectories = @(
    "Modules\DLL\Installed",
    "Modules\DLL\Disabled",
    "Modules\Visuals",
    "Modules\Plugins",
    "Profiles\Games",
    "Configs",
    "Logs"
)

foreach ($relativePath in $installDirectories) {
    $target = Join-Path $InstallRoot $relativePath
    New-Item -ItemType Directory -Path $target -Force | Out-Null
}

$userDirectories = @(
    "Profiles",
    "Configs",
    "Logs",
    "Cache",
    "Backups"
)

foreach ($relativePath in $userDirectories) {
    $target = Join-Path $UserDataRoot $relativePath
    New-Item -ItemType Directory -Path $target -Force | Out-Null
}

Write-Host "SOAXA2 directories are ready."
Write-Host "Install: $InstallRoot"
Write-Host "User data: $UserDataRoot"
