<p align="center"><img src="images/traydrop-logo.png" width="120" alt="TrayDrop logo"></p>
<h1 align="center">TrayDrop</h1>
<p align="center">A Windows file staging tray for drag and drop between apps.</p>
<p align="center"><a href="https://github.com/OwenAjitama/TrayDrop/releases/latest"><strong>Download for Windows</strong></a> · <a href="https://apps.microsoft.com/detail/9nv3dfq8d914">Microsoft Store</a> · <a href="../README.md">简体中文</a></p>

<p align="center"><img src="images/tray-states.png" width="760" alt="TrayDrop before and after staging a batch of files"></p>

[Appearance settings](images/settings-appearance.png) · [File staging workflow](images/workflow.png)

## Install

Requires Windows 10 version 1809 (build 17763) or later, including Windows 11. Under **Settings → System → About**, check your system type and choose **x64**, **ARM64**, or **x86** in [GitHub Releases](https://github.com/OwenAjitama/TrayDrop/releases/latest).

- **Setup EXE** adds a Start menu shortcut and can be uninstalled from Windows Settings.
- **ZIP** can be extracted anywhere. Extract the entire archive, then launch `TrayDrop.exe`.
- Both include the .NET and Windows App SDK runtimes. GitHub binaries are unsigned and Windows may show a SmartScreen prompt. The release provides SHA-256 checksums.
- Use the Microsoft Store edition for the in-app startup switch.

## Use TrayDrop

Open the edge tray or press **Ctrl + Alt + T**. Drag in files and folders or paste items copied in File Explorer. Drag items into another window, copy a selection, or export a batch to a folder or ZIP. Removing a tray entry leaves the original file in place.

Pin frequently used items, search or sort the list, and configure automatic cleanup for temporary entries. Customize the edge, panel size, shortcuts, and monitor behavior. The app supports English and Simplified Chinese, plus light and dark themes.

Read-only LAN access via WebDAV is optional and disabled by default. It uses password authentication over HTTP and is intended for trusted local networks.

## Build and contribute

TrayDrop uses C#, .NET 8, and WinUI 3. The [build script](../scripts/Build-Release.ps1) runs on Windows with a .NET SDK (8 or later). Install [Inno Setup 6.5+](https://jrsoftware.org/isinfo.php) for setup EXEs, or pass `-ZipOnly` for ZIPs.

```powershell
.\scripts\Build-Release.ps1 -Architecture x64 -ZipOnly
```

See [Views](../Views/), [Services](../Services/), and [Models](../Models/) for the implementation. When filing [an issue](https://github.com/OwenAjitama/TrayDrop/issues), include your Windows version, TrayDrop version, installation type, and reproduction steps.

Copyright 2026 Owen Junwei Wen. [MIT License](../LICENSE).
