# Changelog

All notable changes to Picture Viewer are documented in this file.

## 2026-11-29

### Added

- WinUI 3 picture browser with thumbnail grid and German user interface.
- Folder picker with support for BMP, GIF, HEIC, JFIF, JPEG, JPG, PNG, and WEBP images.
- Fullscreen image viewer with previous/next navigation, mouse-wheel navigation, and Escape-key support.
- Reading of embedded positive prompts, negative prompts, and model metadata from PNG and JPEG files.
- Controls for copying embedded positive and negative prompts to the clipboard.
- Right-click context menu for pictures with:
  - Copying the image file to the Windows clipboard.
  - Renaming a file while preserving its existing extension.
  - Deleting a file after confirmation.
- Automatic gallery refresh and alphabetical ordering after file operations.
- Persistence of the last opened folder.
- Unpackaged Windows App SDK configuration for starting the application directly as an EXE.
- Desktop shortcut for the published application.
- MSIX installation scripts, including a Windows Explorer folder-background shortcut.

### Changed

- Last-folder persistence now uses local AppData instead of requiring an MSIX package identity.
- Release publishing now uses the installed .NET runtime while keeping Windows App SDK self-contained.
- Publish configuration is available for x64, x86, and ARM64.
- Trimming and ReadyToRun compilation are disabled to avoid WinRT/WinUI runtime incompatibilities.

### Fixed

- Direct EXE startup failure caused by missing Windows App Runtime COM registration (`0x80040154`).
- Release publish failure caused by an incompatible self-contained .NET runtime and WinRT interop type loading.
- `ApplicationData.Current` startup dependency in unpackaged mode.
- Gallery refresh after rename and delete operations.

### Verified

- Debug build completes without warnings or errors.
- Unpackaged application starts successfully through `dotnet run`.
- Published x64 EXE starts and remains running when launched directly.
- Desktop shortcut points to the current published x64 EXE.
