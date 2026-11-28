# Picture Viewer

A Windows picture viewer built with WinUI 3 and the Windows App SDK. It provides a
thumbnail gallery, fullscreen navigation, image metadata display, and common file actions.

## Features

- Open a folder and browse BMP, GIF, HEIC, JFIF, JPEG, JPG, PNG, and WEBP images.
- Restore the most recently opened folder when the app starts.
- View images fullscreen and navigate with buttons or the mouse wheel.
- Close the fullscreen view with `Esc`.
- Read embedded AI positive prompts, negative prompts, and model metadata from PNG and JPEG files.
- Copy embedded prompts to the clipboard.
- Right-click an image to copy, rename, or delete the file.
- Confirm deletion and validate renamed file extensions.
- Run unpackaged as a standalone Windows executable.

## Requirements

- Windows 10 version 1809 (build 17763) or newer.
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) for development.
- .NET 10 runtime for running a published EXE.
- Windows App SDK 2.7 dependencies are self-contained in the published output.

## Build

From the project directory:

```powershell
dotnet restore
dotnet build -p:Platform=x64
```

To launch the unpackaged Debug build:

```powershell
dotnet run -c Debug -p:Platform=x64 --launch-profile "WinUITest (Unpackaged)"
```

## Publish

Create the x64 Release output:

```powershell
dotnet publish -c Release -p:Platform=x64 -p:PublishProfile=win-x64
```

The executable is generated at:

```text
bin\Release\net10.0-windows10.0.26100.0\win-x64\publish\PictureViewer.exe
```

Publish profiles are also included for `win-x86` and `win-arm64`.

## Desktop shortcut

After publishing, a Windows shortcut can be pointed to:

```text
PictureViewer.exe
```

in the publish directory. The shortcut's working directory should be the same publish
directory because the application ships with adjacent runtime files and assets.

## Usage

1. Start `PictureViewer.exe`.
2. Select **Ordner öffnen** and choose an image folder.
3. Click a thumbnail to open it fullscreen.
4. Use the navigation buttons or mouse wheel to move between images.
5. Right-click a thumbnail to copy, rename, or delete the corresponding file.

## Configuration and data

The last opened folder is stored locally at:

```text
%LOCALAPPDATA%\PictureViewer\LastOpenedFolder.txt
```

No external service or account is required.

## Changelog

See [CHANGELOG.md](CHANGELOG.md) for implemented features and fixes.

## Development

This project uses the Windows App SDK and WinUI 3. See [AGENTS.md](AGENTS.md) for the
recommended WinApp CLI development and UI-testing workflow.

## License

The project code is available under the [MIT License](LICENSE). Third-party
components retain their own licenses; see
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

Security reporting and release-signing guidance are documented in
[SECURITY.md](SECURITY.md).
