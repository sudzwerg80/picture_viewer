[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if (-not $principal.IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process PowerShell -Verb RunAs -ArgumentList @(
        "-NoProfile",
        "-ExecutionPolicy", "Bypass",
        "-File", "`"$PSCommandPath`""
    )
    exit
}

$menuKey = "HKCU:\Software\Classes\Directory\Background\shell\PictureViewer"
if (Test-Path $menuKey) {
    Remove-Item -Path $menuKey -Recurse -Force
}

$package = Get-AppxPackage -Name "93432C05-BB9B-4F3E-BA09-B2BF6788A82A"
if ($package) {
    Remove-AppxPackage -Package $package.PackageFullName
}

Write-Host "Picture Viewer and its context-menu shortcut were removed."
