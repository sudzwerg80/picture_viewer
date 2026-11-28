# Security Policy

## Reporting a vulnerability

Please do not publish sensitive vulnerability details in a public issue before
a fix is available. Use GitHub's private vulnerability reporting feature for
this repository when available, or contact the repository owner privately.

Include the affected version, reproduction steps, expected behavior, and actual
behavior. Do not include passwords, tokens, personal files, or other sensitive
data.

## Supported versions

Only the latest published release is supported with security fixes.

## Release signing

The source tree must never contain private signing keys or certificate
passwords. Before distributing a release, sign both the application executable
and `PictureViewer-*.Setup.exe` using an appropriate Authenticode code-signing
certificate and a protected CI secret or hardware-backed key.

Verify a downloaded installer with Windows' file properties or PowerShell:

```powershell
Get-AuthenticodeSignature .\PictureViewer-v1.0.0-Setup-win-x64.exe
```

A status of `NotSigned` or `UnknownError` means that the file lacks a trusted
signature and should be treated with caution.

## Supply chain

Dependencies are declared in [PictureViewer.csproj](PictureViewer.csproj).
Review NuGet package licenses, enable GitHub Dependabot alerts, and update
packages regularly before creating a new release.
