[CmdletBinding()]
param(
    [string]$PackagePath = (Join-Path $PSScriptRoot "Package\PictureViewer_1.0.0.0_x64_Test\PictureViewer_1.0.0.0_x64.msix")
)

$ErrorActionPreference = "Stop"

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if (-not $principal.IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process PowerShell -Verb RunAs -ArgumentList @(
        "-NoProfile",
        "-ExecutionPolicy", "Bypass",
        "-File", "`"$PSCommandPath`"",
        "-PackagePath", "`"$PackagePath`""
    )
    exit
}

$PackagePath = (Resolve-Path $PackagePath).Path
$certificatePath = Join-Path $PSScriptRoot "PictureViewer.cer"
$rootCertificatePath = Join-Path $PSScriptRoot "PictureViewerRoot.cer"
if (-not (Test-Path $certificatePath)) {
    throw "Signing certificate was not found at '$certificatePath'."
}
if (-not (Test-Path $rootCertificatePath)) {
    throw "Root certificate was not found at '$rootCertificatePath'."
}

Import-Certificate `
    -FilePath $certificatePath `
    -CertStoreLocation "Cert:\LocalMachine\TrustedPeople" | Out-Null

$certificate = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new(
    $rootCertificatePath)
$rootStore = [System.Security.Cryptography.X509Certificates.X509Store]::new(
    "Root",
    [System.Security.Cryptography.X509Certificates.StoreLocation]::LocalMachine)
$rootStore.Open(
    [System.Security.Cryptography.X509Certificates.OpenFlags]::ReadWrite)
try {
    $rootStore.Add($certificate)
}
finally {
    $rootStore.Close()
}

Add-AppxPackage -Path $PackagePath -ForceApplicationShutdown

$package = Get-AppxPackage -Name "93432C05-BB9B-4F3E-BA09-B2BF6788A82A"
if (-not $package) {
    throw "Picture Viewer was installed, but its package could not be found."
}

$executable = Join-Path $package.InstallLocation "PictureViewer.exe"
if (-not (Test-Path $executable)) {
    throw "Picture Viewer executable was not found at '$executable'."
}

$menuKey = "HKCU:\Software\Classes\Directory\Background\shell\PictureViewer"
New-Item -Path $menuKey -Force | Out-Null
Set-Item -Path $menuKey -Value "Open with Picture Viewer"
New-ItemProperty -Path $menuKey -Name "Icon" -PropertyType String -Value $executable -Force | Out-Null

$commandKey = Join-Path $menuKey "command"
New-Item -Path $commandKey -Force | Out-Null
Set-Item -Path $commandKey -Value "`"$executable`" `"%V`""

Write-Host "Picture Viewer installed with a folder-background context-menu shortcut."
