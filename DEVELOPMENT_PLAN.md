# TrayDrop Development Plan

## Product Summary

TrayDrop, tentatively named `托一下` in Simplified Chinese, is a native Windows 11 temporary content holding tray. The core workflow is:

1. Drag files, folders, or other content into TrayDrop.
2. Keep the content available while switching tasks or windows.
3. Drag the content back out into File Explorer, Desktop, browser upload fields, chat apps, email, or document editors.

The product should feel like a Windows 11 Fluent utility, inspired by file transfer station concepts and apps such as Yoink or Dropover, while remaining Windows-native rather than a mobile or web clone.

The early MVP should focus on local, temporary, reliable drag-and-drop. It should not include cloud sync, accounts, servers, cross-device transfer, or a database.

## UI Language Strategy

Primary UI language for the first implementation stage is Simplified Chinese.

Initial Chinese copy:

- App name: `托一下`
- Empty state title: `把文件拖到这里`
- Empty state subtitle: `稍后再拖到你想放的地方`
- Temporary section: `临时托盘`
- Favorites section: `常用收藏`
- Actions: `清空`, `固定`, `取消固定`, `设置`, `添加收藏`, `从收藏移除`, `打开所在位置`, `复制路径`, `移除`
- Invalid source state: `源文件已移动或删除`

Future English equivalents:

- App name: `TrayDrop`
- Empty state title: `Drop files here`
- Empty state subtitle: `Drag them out later when you need them`
- Temporary section: `Temporary Tray`
- Favorites section: `Favorites`
- Invalid source state: `Source file was moved or deleted`

Implementation guidance:

- Do not scatter user-facing strings randomly through code-behind.
- Stage 1 may use a minimal resource structure if it stays small and buildable.
- Full localization can come later through `.resw` resources once the UI surface is stable.

## Technical Constraints

- Keep the app as C# + XAML + WinUI 3 + Windows App SDK.
- Keep MSIX packaging and Microsoft Store friendliness.
- Do not migrate to WPF, WinForms, UWP, Electron, WebView, MAUI, Avalonia, React Native, or any web technology.
- Avoid unnecessary third-party dependencies.
- Prefer Windows-native APIs and Windows App SDK patterns.
- Target Windows 11 first.
- Prioritize x64 first while preserving x86 and ARM64 compatibility.
- Use clean, small MVVM steps rather than a large speculative architecture rewrite.
- Do not introduce a database in the MVP.
- Use JSON or app settings for early persistence only when persistence is actually implemented.
- Every stage must compile and run independently.

## Current Project Assessment

### Files Inspected

- `TrayDrop.slnx`
- `TrayDrop.csproj`
- `App.xaml`
- `App.xaml.cs`
- `MainWindow.xaml`
- `MainWindow.xaml.cs`
- `Package.appxmanifest`
- `app.manifest`
- `Assets/`
- `Properties/launchSettings.json`
- `Properties/PublishProfiles/win-x64.pubxml`
- `Properties/PublishProfiles/win-x86.pubxml`
- `Properties/PublishProfiles/win-arm64.pubxml`
- Generated build outputs under `obj/x64/Debug/net8.0-windows10.0.19041.0/win-x64/`

### Project Type Verification

This is a C# WinUI 3 Windows App SDK project using single-project MSIX tooling.

Evidence:

- `TrayDrop.csproj` uses `Microsoft.NET.Sdk`.
- `OutputType` is `WinExe`.
- `TargetFramework` is `net8.0-windows10.0.19041.0`.
- `UseWinUI` is `true`.
- `EnableMsixTooling` is `true`.
- `PackageReference` includes `Microsoft.WindowsAppSDK` version `2.2.0`.
- `Package.appxmanifest` defines an MSIX package identity and application entry.
- `Properties/launchSettings.json` contains a `TrayDrop (Package)` profile with `commandName` set to `MsixPackage`.

### Build Health

Initial build command:

```powershell
dotnet build TrayDrop.csproj -c Debug -p:Platform=x64
```

Result:

- Build succeeded.
- Warnings: 0
- Errors: 0

### Current Structure

- `TrayDrop.slnx`: Solution file with x86, x64, and ARM64 platforms mapped to `TrayDrop.csproj`.
- `TrayDrop.csproj`: Main WinUI 3 project file. Enables WinUI and MSIX tooling, targets .NET 8 on Windows, references Windows App SDK, includes app assets, and defines publish behavior.
- `App.xaml`: Application-level XAML resources. Currently only merges `XamlControlsResources`.
- `App.xaml.cs`: Application startup class. Creates and activates `MainWindow` in `OnLaunched`.
- `MainWindow.xaml`: Blank WinUI `Window` titled `TrayDrop`, with `MicaBackdrop` and an empty `Grid`.
- `MainWindow.xaml.cs`: Empty window code-behind that calls `InitializeComponent`.
- `Package.appxmanifest`: MSIX package manifest with identity, visual assets, target device families, and capabilities.
- `app.manifest`: Native app manifest declaring Windows 10 compatibility and per-monitor DPI awareness.
- `Assets/`: Default Visual Studio template logo and splash assets.
- `Properties/launchSettings.json`: Provides packaged and unpackaged debug profiles.
- `Properties/PublishProfiles/*.pubxml`: File-system publish profiles for x86, x64, and ARM64, all self-contained.
- `obj/...`: Generated XAML, PRI, project, and build helper files. These are build artifacts and should not be edited by hand.

### Manifest Notes

`Package.appxmanifest` currently declares:

- `runFullTrust`
- `systemAIModels`

`runFullTrust` is common for packaged desktop WinUI apps and may be needed for future shell-adjacent window behavior.

`systemAIModels` should be reviewed before Store submission. TrayDrop's current product direction does not require system AI model access, so this capability may become a Store review risk unless a future feature clearly needs it.

## Technical Risk Analysis

### Accepting Multiple Files and Folders from File Explorer

Risk: Low to medium.

WinUI drag events can read storage items through `DataPackageView.GetStorageItemsAsync`. File and folder drops from File Explorer should be feasible. Folder drops require careful type detection, path access handling, and invalid source handling. Large multi-item drops should be processed asynchronously so the UI does not freeze.

Recommended approach:

- Start with files and folders only.
- Store references, not copies.
- Normalize metadata creation behind a `FileMetadataService`.
- Treat every file-system access as fallible.

### Dragging Files Back Out to File Explorer and Desktop

Risk: Medium.

Using a `DataPackage` with storage items should work for many shell destinations. The key risk is preserving external compatibility while the app is MSIX packaged and the source file may be outside app storage.

Recommended approach:

- Use `DataPackage.SetStorageItems` for file and folder references.
- Test with File Explorer and Desktop early.
- Do not invent a custom transfer format for the MVP.
- Add clear missing-source UI before allowing drag-out.

### Dragging Files to Browser Upload Areas

Risk: Medium to high.

Browser upload controls usually expect shell-style file drops. `DataPackage` storage items may work in Chromium-based browsers, but behavior can vary by browser, security context, and web page implementation.

Recommended approach:

- Test Microsoft Edge and Chrome manually in Stage 4.
- Keep file references real and local.
- Avoid virtual file promises in the MVP unless basic file drops fail.

### Dragging Files to WeChat and QQ

Risk: High.

WeChat and QQ may use custom drag-and-drop handling and may expect classic shell formats such as `CF_HDROP`. Compatibility can vary by app version and privilege level.

Recommended approach:

- Treat WeChat and QQ as compatibility targets, not guaranteed MVP blockers.
- First implement standard Windows data packages.
- Later investigate Win32/OLE interop only if standard WinUI drag-out is insufficient.
- Avoid elevated-process requirements because they harm Store friendliness.

### Edge-Triggered Tray Reveal

Risk: Medium to high.

A hidden app cannot simply receive global drag hover events at the screen edge. Reliable edge reveal may require a small always-present edge hit target window, pointer polling, or Win32 interop. Low-level global hooks can create Store review and reliability concerns.

Recommended approach:

- Start with a visible/floating tray and pin behavior.
- Later add a narrow edge trigger window if acceptable.
- Avoid mouse shaking and avoid invasive global hooks for the MVP.

### Always-On-Top Tray Window

Risk: Medium.

WinUI 3 window management can use Windows App SDK `AppWindow` APIs and, where needed, HWND interop with `SetWindowPos`. Always-on-top is feasible but must be tested for focus behavior, multi-monitor behavior, and interaction with full-screen apps.

Recommended approach:

- Encapsulate in `WindowPlacementService`.
- Keep behavior user-controlled with pin/unpin.
- Test with normal desktop windows, File Explorer, and multiple monitors.

### Auto-Hide Behavior

Risk: Medium.

Auto-hide needs careful pointer, focus, drag, and timer handling. Hiding too aggressively can interrupt a drag operation.

Recommended approach:

- Implement after basic drag-in and drag-out are stable.
- Use conservative delays.
- Never hide while an internal or external drag is active.

### Pinned/Favorite Item Persistence

Risk: Low to medium.

Persisting references as JSON or simple settings is straightforward. The main risk is stale paths, permission changes, removable drives, and renamed files.

Recommended approach:

- Persist only favorites first.
- Store original path plus lightweight metadata.
- Validate existence on load and before drag-out.
- Do not copy files into app storage by default.

### Missing or Invalid Source File Handling

Risk: Low if designed early.

The app must never assume a path still exists. Files can be moved, deleted, locked, offline, or inaccessible.

Recommended approach:

- Add `TrayItemSourceState` before persistence.
- Check existence lazily and before user actions.
- Display `源文件已移动或删除`.
- Disable or clearly mark actions that cannot succeed.

### MSIX and Microsoft Store Restrictions

Risk: Medium.

MSIX packaged desktop apps can use full-trust desktop capabilities, but Store submission reviews capabilities and behavior. Broad capabilities, shell-like behavior, background monitoring, global hooks, startup tasks, and unusual window behavior should be justified.

Recommended approach:

- Keep capabilities minimal.
- Review and likely remove `systemAIModels` before Store submission unless required.
- Avoid unsupported shell extensions in the MVP.
- Prefer foreground user-driven drag-and-drop.
- Keep privacy posture simple: local-only, no accounts, no cloud sync.

## Staged Roadmap

### Stage 0: Project Review and Planning

Goal:

- Verify the project foundation and create this plan.

Files modified or added:

- Add `DEVELOPMENT_PLAN.md`.

Manual tests:

- Build `Debug|x64`.
- Confirm no product UI or drag-and-drop code was added.

Status:

- Completed by this document.

### Stage 1: Static Tray UI Shell

Goal:

- Replace the blank window with a static, non-functional tray shell that communicates the product shape.

Likely files:

- `MainWindow.xaml`
- `MainWindow.xaml.cs` only if needed for basic window sizing/title.
- Optional small resource file if localization scaffolding is introduced.

Scope:

- App title and visual identity using `托一下`.
- Empty state: `把文件拖到这里` and `稍后再拖到你想放的地方`.
- Static section labels: `临时托盘` and `常用收藏`.
- Static command surfaces for `清空`, `固定`, `设置`, but not wired to behavior.
- Keep Mica and Windows 11 styling.

Manual tests:

- Build `Debug|x64`.
- Launch packaged profile.
- Confirm the window opens and scales correctly at 100%, 150%, and 200% DPI.
- Confirm no drag-and-drop behavior exists yet.

### Stage 2: Basic Tray Item Model and Sample Data

Goal:

- Introduce the minimum data model and view model needed to render sample tray items.

Likely files:

- Add `Models/TrayItem.cs`
- Add `Models/TrayItemType.cs`
- Add `Models/TrayItemSourceState.cs`
- Add `ViewModels/MainTrayViewModel.cs`
- Update `MainWindow.xaml`
- Update `MainWindow.xaml.cs`

Scope:

- Temporary items and favorites represented separately.
- Sample file, folder, image, and missing-source items.
- No real drag-and-drop yet.

Manual tests:

- Build and launch.
- Confirm sample temporary and favorite sections render.
- Confirm missing-source visual state is visible.

### Stage 3: Accept Files and Folders Dropped into the Tray

Goal:

- Support drag-in from File Explorer and Desktop for files and folders.

Likely files:

- Add `Services/DragDropService.cs`
- Add `Services/FileMetadataService.cs`
- Update `MainTrayViewModel.cs`
- Update `MainWindow.xaml`
- Update `MainWindow.xaml.cs`

Scope:

- Accept multiple files and folders.
- Create tray item references.
- Detect basic type: file, folder, image by extension or metadata.
- Do not persist items yet.

Manual tests:

- Drag one file from File Explorer.
- Drag multiple files.
- Drag one folder.
- Drag mixed files and folders.
- Drop unsupported content and confirm no crash.

### Stage 4: Drag Files Back Out from the Tray

Goal:

- Let users drag file and folder items from TrayDrop to external destinations.

Likely files:

- Update `DragDropService.cs`
- Update item template in `MainWindow.xaml` or a new `Controls/TrayItemCard.xaml` if the UI justifies it.
- Update view model commands if needed.

Scope:

- Drag files and folders back to File Explorer and Desktop.
- Begin compatibility testing with browser upload fields.
- Mark invalid items as not draggable.

Manual tests:

- Drag one file to File Explorer.
- Drag multiple selected files if selection exists by then.
- Drag a folder to File Explorer.
- Drag a file to Desktop.
- Drag a file to Edge upload input.
- Try WeChat and QQ as exploratory compatibility tests.

### Stage 5: Right-Edge Floating Tray Window, Pin, and Auto-Hide

Goal:

- Move from a normal window toward a tray-like utility window.

Likely files:

- Add `Services/WindowPlacementService.cs`
- Update `MainWindow.xaml.cs`
- Update `MainTrayViewModel.cs`
- Update `MainWindow.xaml`

Scope:

- Right-edge placement.
- Pin/unpin state in memory.
- Conservative auto-hide behavior.
- Optional always-on-top behavior.

Manual tests:

- Launch on single monitor.
- Launch on multi-monitor setup.
- Pin and unpin.
- Switch between apps.
- Confirm the window does not hide during active drag.

### Stage 6: Temporary Tray vs Favorites

Goal:

- Make temporary and favorite item behavior clearly separate.

Likely files:

- Update `TrayItem.cs`
- Update `MainTrayViewModel.cs`
- Update `MainWindow.xaml`

Scope:

- Add to favorites.
- Remove from favorites.
- Clear temporary tray.
- Keep persistence deferred unless needed for the UX to make sense.

Manual tests:

- Add an item to favorites.
- Remove an item from favorites.
- Clear temporary items.
- Confirm favorites are visually distinct.

### Stage 7: File Metadata, Icons, Thumbnails, and Invalid Source States

Goal:

- Make items informative and robust.

Likely files:

- Expand `FileMetadataService.cs`
- Add `Services/ThumbnailService.cs` if required.
- Update item UI.
- Update models for size, path, file type, dimensions, and source state.

Scope:

- File name, type, size, source path.
- Folder name and path.
- Image thumbnails and optional dimensions.
- Missing-source detection.

Manual tests:

- Add common document, PDF, image, and folder.
- Delete or move a source file and confirm invalid state.
- Test large image files without UI freeze.

### Stage 8: Text and URL Support

Goal:

- Extend beyond files after the file workflow is stable.

Likely files:

- Update `TrayItemType.cs`
- Update `TrayItem.cs`
- Update `DragDropService.cs`
- Update item UI.

Scope:

- Accept text drops or clipboard-like text payloads where available.
- Detect URLs.
- Display previews.
- Copy text or URL back out before attempting advanced drag-out.

Manual tests:

- Drop selected text from a supported app.
- Drop a URL from a browser address bar.
- Copy item content back to clipboard.

### Stage 9: Settings and Persistence

Goal:

- Persist user preferences and favorites.

Likely files:

- Add `Services/PersistenceService.cs`
- Add settings model if needed.
- Add `Views/SettingsPage.xaml` only if the settings surface needs a full page.
- Update app startup/load flow.

Scope:

- Persist favorites as references.
- Persist pin/auto-hide preferences.
- Optional setting for clearing temporary items on app exit.
- No database.

Manual tests:

- Add favorite, close app, relaunch, confirm favorite returns.
- Move favorite source file, relaunch, confirm invalid state.
- Toggle pin or auto-hide, relaunch, confirm setting.

### Stage 10: Packaging, Store Readiness, and Release Checklist

Goal:

- Prepare the app for realistic distribution and Store review.

Likely files:

- `Package.appxmanifest`
- `Assets/`
- Publish profiles
- README/release notes if added later

Scope:

- Review capabilities.
- Replace template assets.
- Verify display names and descriptions.
- Validate privacy posture.
- Test packaged install and uninstall.
- Confirm x64 release build first, then ARM64.

Manual tests:

- Build Release x64.
- Package and install locally.
- Launch from Start menu.
- Drag files in and out.
- Uninstall and verify cleanup expectations.

## Stage 1 Implementation Proposal

Stage 1 should be intentionally small. The goal is to create a believable static shell without introducing real product behavior yet.

Recommended Stage 1 work:

1. Keep the existing WinUI 3 window and Mica backdrop.
2. Add a simple responsive layout in `MainWindow.xaml`.
3. Use Chinese primary copy:
   - `托一下`
   - `临时托盘`
   - `常用收藏`
   - `把文件拖到这里`
   - `稍后再拖到你想放的地方`
4. Add visible but disabled or unwired command buttons for `清空`, `固定`, and `设置`.
5. Keep code-behind minimal. Only set initial window size/title if needed.
6. Do not add drag-and-drop events in Stage 1.
7. Do not add view models until Stage 2 unless the XAML becomes awkward without one.

Suggested acceptance criteria:

- The app still builds with 0 errors.
- The main window opens as a native WinUI 3 packaged app.
- The UI communicates the tray concept.
- There are no fake behaviors that imply drag-and-drop already works.

## Manual Testing Checklist

General build checks:

- Build `Debug|x64`.
- Launch packaged profile from Visual Studio.
- Launch unpackaged profile only as a secondary check.
- Confirm no startup crash.

Stage 1 checks:

- Window opens with Mica backdrop.
- Chinese text is legible.
- Layout works at common DPI scales.
- Empty state is visible.
- Static command buttons do not crash when clicked if enabled, or are clearly disabled.

Drag-and-drop checks for later stages:

- File Explorer to TrayDrop.
- Desktop to TrayDrop.
- Multiple files to TrayDrop.
- Folder to TrayDrop.
- TrayDrop to File Explorer.
- TrayDrop to Desktop.
- TrayDrop to Edge upload field.
- TrayDrop to Chrome upload field.
- TrayDrop to WeChat.
- TrayDrop to QQ.
- Missing source file behavior.
- Removable drive file behavior.
- Large file and many-file behavior.

Packaging checks:

- Packaged launch.
- Start menu launch.
- App icon and display name.
- Release x64 package.
- Capability review.
- Install/uninstall behavior.

## Microsoft Store Readiness Notes

- Keep the app local-only for MVP.
- Avoid account, cloud, server, telemetry, or sync features unless explicitly planned later.
- Review all restricted capabilities before submission.
- `systemAIModels` is currently declared but does not match the MVP feature set; remove it before Store submission unless a real AI feature is added and justified.
- Keep `runFullTrust` only if required by WinUI packaged desktop behavior and future shell/window features.
- Avoid low-level global hooks for edge reveal unless there is no acceptable Store-friendly alternative.
- Prefer user-initiated foreground drag-and-drop.
- Replace default Visual Studio template assets before release.
- Add privacy policy language if any telemetry or external communication is introduced later.

## Things Explicitly Not to Do in the MVP

- Do not convert the app away from WinUI 3 or Windows App SDK.
- Do not use Electron, WebView, MAUI, Avalonia, WPF, WinForms, UWP, or React Native.
- Do not add cloud sync.
- Do not add accounts or login.
- Do not add server infrastructure.
- Do not implement cross-device transfer.
- Do not introduce a database.
- Do not copy user files into app storage by default.
- Do not rely on mouse shaking as the only reveal trigger.
- Do not add broad global hooks before simpler window approaches are tested.
- Do not overbuild the MVVM structure before there is real state to manage.
- Do not hide missing-file errors behind crashes or silent failures.
- Do not change package identity, target framework, or project structure without a concrete reason.
