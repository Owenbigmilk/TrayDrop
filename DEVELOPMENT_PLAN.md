# TrayDrop Development Plan

## Product Summary

TrayDrop 暂寄 is a native Windows 11 temporary content holding layer. It is not intended to behave like a traditional app that opens a main homepage window when launched.

## Final Branding Decision

- Final visible English product name: `TrayDrop`.
- Final visible Chinese product name: `暂寄`.
- Combined visible brand: `TrayDrop 暂寄`.
- The previous visible name FileTray has been retired.
- Internal project, namespace, executable, and package identifiers remain unchanged.

The corrected product model is:

- TrayDrop runs primarily as a lightweight background resident utility.
- A notification area icon gives access to settings and app-level commands.
- A small floating edge indicator remains visible on screen.
- The user interacts with the edge indicator to reveal an expandable tray.
- The expanded tray accepts files and folders, then later lets the user drag stored items back out.

Core UX principle:

> Use it when needed, disappear when not needed.

Chinese product principle:

> 即用即走，不打扰。

TrayDrop should feel like a system-level temporary holding layer, not a file manager, not a launcher, and not a traditional document-style app.

## Visual Product Direction

The expanded tray should visually feel like a hybrid of:

- OPPO / Huawei mobile file transfer station patterns: clean, calm, sparse, lightweight, with simple content cards and a quiet empty state.
- Windows 11 Snap Layouts flyout patterns: translucent floating panel, large rounded corners, subtle border, soft shadow where practical, and system-overlay behavior.

The expanded tray must not look like:

- A normal app homepage.
- A file manager.
- A settings window.
- A dense desktop productivity panel.
- A browser sidebar.

Visible product naming:

- The project, namespace, executable, and package identity remain `TrayDrop`.
- The compact floating tray should use the visible title `TrayDrop 暂寄`.
- Chinese brand language uses `暂寄` and `即用即走，不打扰`.

Expanded tray visual rules:

- Borderless floating panel.
- No title bar and no standard window controls.
- Top bar with search, filter/sort, TrayDrop branding, and settings icon.
- Empty state first: `无内容` and `将文件拖拽至此处保存到 TrayDrop`.
- No dense instructional text.
- No large action button when empty.
- Future content cards should be large, rounded, quiet cards inspired by mobile transfer station cards rather than File Explorer rows.

## Future Filter and Sort Behavior

The Stage 3.5B filter/sort button is visual-only. It should later open a compact menu with:

- `按添加时间排序`
- `最新在前`
- `最早在前`
- `按文件类型分组`

Future behavior:

- Sort by added time, newest first.
- Sort by added time, oldest first.
- Group by file type.

Do not implement real sorting until the tray has actual item models and stored content.

## Future Multi-Monitor Requirements

Multi-monitor logic is not part of the current implementation stage, but it should be planned as an advanced display/settings stage.

Future position selection:

- Left edge.
- Right edge.
- Top edge later.

Future monitor ordering:

- When multiple displays are connected, settings should display monitors according to their actual screen arrangement, not only adapter enumeration order.

Future display strategy options:

- Show an edge indicator on every monitor.
- Treat all monitors as one combined virtual desktop and show the indicator only on the outermost left, right, or top edge.

Do not implement multi-monitor behavior until the single-monitor right-edge workflow is stable.

## Future Settings Structure

Settings must open from the notification area icon menu, not from the floating tray itself. The floating tray is a quick-access panel, not a settings page.

Future settings sections:

1. Basic settings
   - Indicator side: left, right, top later.
   - Indicator size.
   - Indicator opacity.
   - Indicator vertical position.
   - Auto-hide vs always visible.
   - Per-monitor display strategy.

2. Tray display settings
   - Default sorting mode: newest first, oldest first, file type grouping.
   - Show thumbnails.
   - Show file content preview.
   - Show file names.
   - Show source app icon.
   - Compact / comfortable card density.

3. Advanced features
   - Temporary tray.
   - Favorites.
   - Missing file detection.
   - Text support.
   - Link support.
   - Drag-out compatibility mode.

4. About
   - TrayDrop 暂寄.
   - Version.
   - Privacy note.

## Runtime States

### 1. Background Resident State

- The app is running.
- No traditional main window is shown by default.
- A notification area icon is visible.
- A small edge indicator is visible.
- Settings are available from the notification area icon menu.

### 2. Edge Indicator State

- The indicator is a thin, subtle, semi-transparent floating bar.
- It can eventually be placed on the right edge, left edge, or top edge of the screen.
- User-customizable properties should include edge position, length, opacity, visual style, pinned state, and auto-hide behavior.
- The indicator should feel lightweight and non-intrusive.

### 3. Drag-Hover Expand State

- When a user drags a file or folder from File Explorer, Desktop, WeChat, QQ, or another app and moves near the edge indicator, the indicator expands into a tray.
- The expanded tray should feel similar in spirit to Windows 11 Snap Layouts appearing at the edge of an interaction, but adapted for file transfer.
- The tray shows a clear drop target.
- Releasing the mouse over the tray stores the files in TrayDrop.

### 4. Recall / Retrieval State

- When the user moves the mouse near the edge indicator without dragging, the tray expands and shows stored items.
- The user can drag stored files back out to File Explorer, Desktop, browser upload fields, WeChat, QQ, email clients, document editors, or other apps that accept file drops.
- The tray can collapse automatically when the mouse leaves.

### 5. Settings State

- Settings open from the notification area icon menu.
- Settings should include edge position, indicator length, indicator opacity, auto-hide behavior, startup behavior, and temporary tray clearing behavior.

## UI Language Strategy

Primary visible UI language for early implementation is Simplified Chinese.

Key Chinese copy:

- App name: `TrayDrop 暂寄`
- Floating tray visible title: `TrayDrop 暂寄`
- Product principle: `即用即走，不打扰。`
- Empty state title: `无内容`
- Empty state subtitle: `将文件拖拽至此处保存到 TrayDrop`
- Future drop target: `把文件拖到这里`
- Temporary section: `临时托盘`
- Favorites section: `常用收藏`
- Invalid source state: `源文件已移动或删除`
- Settings entry: `设置`

Future English equivalents:

- App name: `TrayDrop`
- Product principle: `Use it when needed, disappear when not needed.`
- Empty drop target: `Drop files here`
- Empty drop target subtitle: `Drag them out later when you need them`
- Temporary section: `Temporary Tray`
- Favorites section: `Favorites`
- Invalid source state: `Source file was moved or deleted`

Implementation guidance:

- Do not scatter long-lived user-facing strings randomly through code-behind.
- Early static prototypes may use simple XAML literals.
- Move to `.resw` resources once settings and repeated UI surfaces appear.

## Technical Constraints

- Keep the app as C# + XAML + WinUI 3 + Windows App SDK.
- Keep MSIX packaging and Microsoft Store friendliness.
- Do not migrate to WPF, WinForms, UWP, Electron, WebView, MAUI, Avalonia, React Native, or any web technology.
- Avoid unnecessary third-party dependencies.
- Prefer Windows-native APIs and Windows App SDK patterns.
- Target Windows 11 first.
- Prioritize x64 first while preserving future ARM64 support.
- Use clean, small MVVM steps only when real state appears.
- Do not introduce a database in the MVP.
- Use JSON or simple app settings only when persistence is implemented.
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
- Generated WinUI/XAML build outputs under `obj/`

### Project Type Verification

This is a C# WinUI 3 Windows App SDK project using single-project MSIX tooling.

Evidence:

- `TrayDrop.csproj` uses `Microsoft.NET.Sdk`.
- `OutputType` is `WinExe`.
- `TargetFramework` is `net8.0-windows10.0.19041.0`.
- `UseWinUI` is `true`.
- `EnableMsixTooling` is `true`.
- `PackageReference` includes `Microsoft.WindowsAppSDK`.
- `Package.appxmanifest` defines an MSIX package identity and application entry.
- `Properties/launchSettings.json` contains a packaged launch profile.

### Current Stage 1 UI Interpretation

The current Stage 1 static UI shell is useful, but it should be reinterpreted.

It is not the default startup UI for the final product. It is an expanded tray visual prototype that can later become the UI shown after the edge indicator expands.

Near-term implication:

- Do not delete the Stage 1 UI yet.
- Do not keep treating `MainWindow` as the app's long-term default homepage.
- Stage 1B should change startup behavior so the app can run resident in the background, while preserving the existing expanded tray UI for later reuse.

### Manifest Notes

`Package.appxmanifest` currently declares:

- `runFullTrust`
- `systemAIModels`

`runFullTrust` may be relevant for packaged desktop behavior and future shell-adjacent window management.

`systemAIModels` does not match the MVP feature set and should be reviewed before Store submission. If TrayDrop does not add a real AI feature, this capability should likely be removed later.

## Revised MVP Definition

The MVP should include:

- Notification area / system tray icon.
- Background resident startup behavior.
- Right-edge indicator.
- Hover-to-expand static tray.
- Accept file and folder drops.
- Show stored file references.
- Drag stored files back out.
- Simple settings for edge position and opacity.

The MVP should stay local-only and file-reference-first. It should not copy files into app storage by default.

## Technical Risk Analysis

### Notification Area Icon in a WinUI 3 Packaged App

Risk: Medium.

WinUI 3 does not provide a first-class XAML notification area icon control. A tray icon usually requires Win32 interop such as `Shell_NotifyIcon`, or a small helper abstraction around it. In a packaged app, this must be tested carefully with app lifecycle, icon assets, context menus, DPI, and packaged resource paths.

Recommended approach:

- Implement a minimal tray icon first.
- Prefer direct Win32 interop over adding a dependency unless the interop burden becomes excessive.
- Keep the tray menu small: show tray, settings, exit.
- Verify packaged and unpackaged behavior separately.

### Hiding the Main Window on Startup

Risk: Medium.

The current template creates and activates `MainWindow` in `App.OnLaunched`. For the corrected model, startup should initialize background services, tray icon, and edge indicator without showing a normal homepage window.

Recommended approach:

- Keep an application-owned window object only if required for dispatcher, XAML islands, or tray/edge UI lifetime.
- Avoid flashing the main window at launch.
- Preserve an explicit way to show the expanded tray or settings for debugging.

### Small Always-On-Top Edge Window

Risk: Medium.

A thin edge indicator likely needs a borderless, non-taskbar, topmost window. WinUI `AppWindow` APIs may cover part of this, while HWND interop may be needed for topmost, tool window, activation, and hit-test behavior.

Recommended approach:

- Encapsulate window placement in a focused service later.
- Start with right edge only.
- Make the edge window non-intrusive and easy to close from the tray menu.
- Test multi-monitor and DPI scaling early.

### Detecting Mouse Hover Near the Screen Edge

Risk: Medium.

If the edge indicator is an actual narrow window, pointer enter/exit can be handled normally. If the indicator auto-hides to zero or near-zero size, reliable hover detection may require polling cursor position or a small persistent hit target.

Recommended approach:

- Keep a small visible hit target in MVP.
- Avoid global mouse hooks unless there is no acceptable alternative.
- Add left/top edge positions only after right edge is stable.

### Detecting Drag-Hover from Outside the App

Risk: High.

When a drag starts in another process, TrayDrop may not receive drag information until the pointer enters a window that accepts drops. Detecting "a drag is approaching" before it reaches the edge indicator is difficult without shell/OLE-level behavior or global input heuristics.

Recommended approach:

- First make the edge indicator itself a drop-aware hit target.
- Expand when drag enters the indicator window.
- Later evaluate whether near-edge drag detection is possible without invasive hooks.

### Accepting Drops into a Window That Appears During External Drag

Risk: High.

Showing or resizing a window during an active external drag can affect hit testing and drop target registration. The source app, Windows drag manager, and TrayDrop all need to agree that the expanded tray is a valid drop target.

Recommended approach:

- Keep a persistent small drop target registered from startup.
- Expand that same window instead of creating a brand-new drop window mid-drag.
- Test File Explorer and Desktop first before WeChat, QQ, or browsers.

### Accepting Multiple Files and Folders

Risk: Low to medium.

WinUI drag events can read storage items through `DataPackageView.GetStorageItemsAsync`. File and folder drops from File Explorer should be feasible. Folder drops require careful type detection, path access handling, and invalid source handling.

Recommended approach:

- Store references, not copies.
- Process large drops asynchronously.
- Treat all file-system access as fallible.

### Dragging Stored Files Back Out

Risk: Medium to high.

Using `DataPackage.SetStorageItems` should work for many destinations, including File Explorer and Desktop. Browser upload fields, WeChat, and QQ may vary because some targets expect classic shell formats or custom drag handling.

Recommended approach:

- Start with standard WinUI data packages.
- Test File Explorer and Desktop first.
- Treat browser, WeChat, and QQ compatibility as explicit test targets.
- Consider Win32/OLE interop only if standard drag-out is insufficient.

### MSIX / Microsoft Store Background Behavior and Startup Tasks

Risk: Medium.

Store review can scrutinize background behavior, startup registration, restricted capabilities, global hooks, and shell-like integrations. A resident tray utility must be transparent and user-controlled.

Recommended approach:

- Keep startup behavior optional and user-controlled.
- Keep background activity lightweight.
- Avoid broad restricted capabilities.
- Review `systemAIModels` before release.
- Provide clear exit and settings options from the notification area menu.

### Missing or Invalid Source File Handling

Risk: Low if designed early.

Files can be moved, renamed, deleted, locked, offline, or inaccessible. TrayDrop must show an invalid state instead of crashing.

Recommended approach:

- Add source-state modeling before persistence.
- Validate existence before drag-out.
- Display `源文件已移动或删除`.

## Staged Roadmap

### Stage 0: Project Review and Planning

Goal:

- Verify the initial WinUI/MSIX project foundation and create a development plan.

Status:

- Completed.

### Stage 1: Static Expanded Tray UI Shell

Goal:

- Create a polished static visual prototype of the expanded tray.

Status:

- Completed as a useful visual prototype.

Important interpretation:

- This UI is not the final default startup experience.
- It should later be reused or refactored into the expanded tray shown from the edge indicator.

### Stage 1A: Product Direction Correction and Plan Update

Goal:

- Update the development plan to reflect TrayDrop as a background resident edge-indicator utility.

Files modified:

- `DEVELOPMENT_PLAN.md`

Manual tests:

- Build `Debug|x64`.

### Stage 1B: Minimal System Tray Icon and Background Startup Behavior

Goal:

- Make TrayDrop launch as a resident utility rather than a normal homepage-window app.

Likely files:

- `App.xaml.cs`
- `MainWindow.xaml.cs`
- Possibly add a small `Services/TrayIconService.cs`
- Possibly update `Assets/` only if an existing icon is unsuitable

Scope:

- Create a notification area icon.
- Add a minimal context menu with settings placeholder, show tray prototype, and exit.
- Prevent the normal tray prototype window from showing by default.
- Keep the existing Stage 1 UI available through a debug/show command.

Manual tests:

- Launch packaged app.
- Confirm no normal main window appears by default.
- Confirm notification area icon appears.
- Open and close the tray prototype from the tray menu.
- Exit from tray menu.
- Build `Debug|x64`.

### Stage 2: Edge Indicator Floating Window

Goal:

- Add a small right-edge floating indicator window.

Likely files:

- Add `Services/EdgeIndicatorWindowService.cs` or similar.
- Update `App.xaml.cs`
- Possibly add a dedicated `EdgeIndicatorWindow.xaml`

Scope:

- Right-edge only.
- Thin visible indicator.
- Always-on-top behavior if feasible.
- No drag expansion yet.

Manual tests:

- Launch app and confirm tray icon plus edge indicator.
- Verify indicator placement at common DPI scales.
- Verify it does not appear in the taskbar if possible.

### Stage 3: Hover-to-Expand Static Tray

Goal:

- Expand the edge indicator into the static tray UI when the mouse hovers over it.

Likely files:

- Edge indicator window files.
- Existing `MainWindow.xaml` may be reused or split into an expanded tray view.

Scope:

- Hover enter expands.
- Mouse leave collapses.
- Static tray content only.
- No drag-drop yet.

Manual tests:

- Hover indicator and confirm expansion.
- Move away and confirm collapse.
- Confirm no flicker or accidental focus stealing.

### Stage 3.5: Borderless Floating Tray Correction

Goal:

- Convert the hover-expanded tray from a normal desktop window into a borderless floating overlay.

Scope:

- Hide standard title bar and window buttons.
- Keep the tray always on top.
- Hide the taskbar entry where possible.
- Use rounded corners and a Windows 11-style translucent surface.
- Preserve hover show/hide behavior.

Status:

- Completed.

### Stage 3.5B: TrayDrop Visual Redesign

Goal:

- Redesign the floating tray to feel like a clean OPPO/Huawei-style transfer station combined with a Windows 11 Snap Layouts flyout.

Scope:

- Use visible tray title `TrayDrop 暂寄`.
- Use top-bar icons for search, filter/sort, and settings.
- Prefer a quiet empty state by default.
- Remove sample file cards from the empty-state view.
- Keep filter/search/settings visual-only.
- Update planning notes for future sorting, multi-monitor behavior, and settings structure.

Manual tests:

- Hover indicator and confirm the floating tray appears.
- Confirm the tray has no title bar or standard window controls.
- Confirm top bar shows search, filter/sort, TrayDrop branding, and settings icons.
- Confirm empty state says `无内容` and `将文件拖拽至此处保存到 TrayDrop`.
- Confirm auto-hide still works.

### Stage 3.5C: Adaptive Layout, Single Surface, and Borderless Resize

Goal:

- Polish the floating tray before animation and drag/drop work.

Scope:

- Fix empty-state text clipping with adaptive wrapping.
- Remove the double-border visual feeling so the tray reads as one glass surface.
- Keep the window borderless while supporting edge and corner resize.
- Add visual-only placeholder feedback for search, filter/sort, and settings buttons.

Manual tests:

- Resize narrower and confirm empty-state text remains inside the tray.
- Confirm no standard title bar or window controls appear.
- Confirm left, right, top, bottom, and corner resize hit areas work.
- Confirm search/settings placeholder flyouts appear.
- Confirm filter/sort flyout shows future options without changing item order.

### Stage 3.5D: Native Top-Bar Polish and Transition Behavior

Goal:

- Make the TrayDrop flyout feel more native and less abrupt before adding drag-hover behavior.

Scope:

- Move the drag handle to the top of the panel above the icon row.
- Keep the top row icon-only with search and filter/sort on the left and settings on the right.
- Move persistent `TrayDrop 暂寄` branding to a quiet footer.
- Use native WinUI flyouts for search, filter/sort, and settings placeholders.
- Place the filter/sort flyout below the filter button.
- Suppress tray auto-hide while a tray flyout is open.
- Add a short ease-out opacity/scale/translate transition for show and hide.

Manual tests:

- Confirm the top bar has no crowded centered title.
- Confirm `TrayDrop 暂寄` appears subtly at the bottom.
- Open the filter/sort flyout and keep the pointer over it for more than two seconds.
- Confirm the tray remains open while a flyout is open.
- Confirm the tray resumes auto-hide after the flyout closes and the pointer leaves.

### Stage 3.5E: Unified Morphing Edge Surface

Goal:

- Replace the perceived two-window interaction with one continuous edge surface that morphs from handle to TrayDrop panel.

Scope:

- Use one `EdgeTrayWindow` for both collapsed handle and expanded tray states.
- Animate the same window between collapsed and expanded bounds.
- Fade the panel content in while the handle fades out.
- Keep native WinUI flyouts for top-bar placeholders.
- Suppress collapse while any tray flyout is open.
- Preserve tray icon menu commands by mapping show/hide preview to expand/collapse.

Manual tests:

- Confirm the small right-edge handle expands into the TrayDrop panel as one object.
- Confirm there is no separate preview window appearing beside the handle.
- Confirm filter/sort flyout keeps the panel open for more than two seconds.
- Confirm the panel collapses back to the edge handle after the pointer leaves.

### Stage 3.6: Smooth Indicator / Tray Transition Animation

Goal:

- Add subtle animation so the indicator-to-tray transition feels fluid rather than stiff.

Scope:

- Small opacity and/or translate animation.
- No drag-and-drop.
- No file storage.
- No settings UI.

Manual tests:

- Hover indicator and confirm the tray appears smoothly.
- Leave tray and confirm it hides smoothly.
- Confirm no flicker between indicator and tray.

### Stage 4: Drag-Hover Detection and Expanded Drop Target

Goal:

- Make the edge indicator react during external drags and show a drop target.

Likely files:

- Edge indicator window/view.
- Add a small `Services/DragHoverService.cs` only if needed.

Scope:

- Register the indicator/expanded tray as a drop target.
- Expand when a file drag enters the indicator area.
- Show visual drop target.
- Do not store files yet.
- Use visual states only: normal empty, drag-over, and temporary drop-received confirmation.

Manual tests:

- Drag file from File Explorer over indicator.
- Confirm tray expands.
- Move away and confirm it collapses safely after drag ends.
- Drop a file and confirm no crash and no permanent storage.

### Stage 4.5: Basic Settings and In-Memory Drop Display

Goal:

- Make drops visibly useful without implementing persistent tray items or drag-out yet.

Scope:

- Add `设置` to the notification area menu.
- Add a small native WinUI settings window.
- Persist handle geometry, opacity, edge offset, and expanded panel size as JSON.
- Keep the visible edge handle subtle while using a larger transparent hit area.
- Let the top handle adjust edge position along the current edge.
- Accept dropped files and folders into an in-memory list.
- Display dropped items as clean TrayDrop cards.
- Prevent duplicate paths in the in-memory list.
- Keep dropped item list non-persistent.

Manual tests:

- Drop files and folders and confirm cards appear immediately.
- Drop the same path twice and confirm it is not duplicated.
- Resize the panel, restart, and confirm size is restored.
- Change handle settings and confirm they apply and persist.
- Use `清空` to clear only the in-memory list.

### Stabilization Sprint A

Goal:

- Stabilize the TrayDrop panel before drag-out or persistent item storage.

Scope:

- Guard settings-window initialization so XAML value-change events cannot access missing controls.
- Reset visual opacity/state during resize and morph to avoid blank-panel states.
- Improve empty and drag-over text wrapping at narrow widths.
- Add per-card `移除`.
- Add simple `上移` / `下移` controls for manual order.
- Update filter/sort menu with `自定义顺序`, `最新在前`, `最早在前`, and `按文件类型分组`.
- Keep sorting in-memory only.

Manual tests:

- Open settings repeatedly from the tray icon.
- Resize, collapse, and expand repeatedly with empty and non-empty states.
- Add multiple items, remove one, move items up/down, sort, and clear all.

### Product Acceleration Sprint C1: Unified Shell, Docking, and Search

Goal:

- Replace repeated visual patching with one coherent TrayDrop shell model.
- Use native DWM rounded-window shaping for the expanded tray while the XAML acrylic client fills the complete HWND.
- Keep the collapsed indicator as a single pill-sized edge window.
- Provide symmetric compositor-driven expand/collapse behavior.
- Let the top handle dock TrayDrop to the left, right, or top edge.
- Add real-time in-memory search that composes with file-type filters and sort modes.

Implementation rules:

- Do not reintroduce an inset rounded tray shell inside a visible rectangular host.
- Do not combine DWM rounded expanded-window corners with a second rounded XAML shell border.
- Persist the selected dock edge and normalized edge offset only after stable interactions complete.
- Keep search, filter, sort, and manual order derived from one in-memory item collection.
- Disable manual reorder while a search or file-type filter is active.

Manual tests:

- Confirm the expanded TrayDrop panel has no visible rectangular host or inset double surface.
- Confirm expansion and collapse both animate visibly and survive interrupted hover.
- Drag the top handle to left, right, and top edges and confirm the edge persists after restart.
- Search Chinese and English filenames, combine search with file-type filters, clear search, and confirm order is preserved.

### Product Stabilization Sprint C1.1: Collapsed Geometry and Magnetic Docking

Goal:

- Make collapsed HWND geometry independent from expanded panel dimensions.
- Keep only the edge pill visible for left, right, and top docking.
- Make native track constraints and resize-frame styling follow the active surface state.
- Keep top-handle docking magnetic and edge-only instead of persisting a floating position.

Implementation rules:

- Calculate every collapsed bound from handle length, handle thickness, transparent hit padding, dock edge, and normalized offset in one method.
- Convert effective dimensions to physical pixels once at the AppWindow boundary.
- Reapply stable bounds after the WinUI window's first activation.
- Disable expanded native track limits and presenter resizing while collapsed; restore both before expansion.
- Keep the XAML root and hit area transparent, with the acrylic panel hidden in collapsed state.
- Detect docking from edge proximity or directional drag intent, ease the HWND toward the selected edge, and persist only the final dock edge and normalized offset.

Manual tests:

- Cold-start on right, left, and top and confirm only the correctly oriented edge pill is visible.
- Expand and collapse on every edge and confirm the HWND returns to identical collapsed bounds.
- Drag the top handle toward all supported edges and confirm preview, snap, and restart persistence.
- Confirm search, filter, sorting, reorder, external drop, settings, and tray exit remain available.

### Product Stabilization Sprint C1.2: Surface, Handle, Resize, and Dock Motion

Goal:

- Animate the acrylic `TraySurface` and all expanded content as one composition visual.
- Render the collapsed indicator as one accent pill with no visible host padding or inherited transform.
- Give the top dock handle priority over resize hit testing from the first expansion.
- Commit final resize bounds once after native or custom resizing settles.
- Ease magnetic dock previews and final snaps without adding a floating-window mode.

Implementation rules:

- Do not attach acrylic or another visible material to the complete HWND; `TraySurface` owns the expanded material.
- Scale the complete expanded surface during morph animation and hide it only after collapse completes.
- Reset the collapsed pill's composition scale, offset, center point, rotation, clip, transform, and opacity before showing it.
- Use a dedicated `TopDockHandle` hit target and exclude its screen rectangle from `WM_NCHITTEST` resize results.
- Track initial/current resize bounds and active resize kind; convert final physical bounds to effective pixels exactly once and save once.
- Use the render-frame callback for 140 ms dock previews and a 200 ms final snap; persist the dock edge only after the snap completes.

Manual tests:

- Confirm collapse has no delayed window-wide glass layer and the handle has no blue/white split.
- Drag the top handle immediately after cold-start expansion and confirm docking wins over resizing.
- Resize repeatedly through edges and corners and confirm each interaction starts from the last final size.
- Dock right, top, and left and confirm candidate changes and final snaps are smooth and deterministic.

### Stage 5: Accept Files and Folders into the Tray

Goal:

- Store file and folder references dropped into the expanded tray.

Likely files:

- Add `Models/TrayItem.cs`
- Add `Models/TrayItemType.cs`
- Add `Models/TrayItemSourceState.cs`
- Add `Services/FileMetadataService.cs`
- Update expanded tray UI code-behind or a minimal view model.

Scope:

- Accept files and folders from File Explorer/Desktop.
- Store references in memory.
- Display dropped items.
- No persistence yet.

Manual tests:

- Drop one file.
- Drop multiple files.
- Drop one folder.
- Drop mixed files and folders.
- Drop unsupported content and confirm no crash.

### Stage 6: Show Stored Items on Hover

Goal:

- Support recall behavior: hovering the indicator without dragging reveals stored items.

Likely files:

- Expanded tray UI.
- Minimal in-memory tray state.

Scope:

- Show stored items.
- Collapse when mouse leaves.
- Clear temporary items through a simple command if already present.

Manual tests:

- Add items.
- Collapse tray.
- Hover indicator and confirm stored items reappear.

### Stage 7: Drag Stored Files Back Out

Goal:

- Let users drag stored file and folder references from TrayDrop to external destinations.

Likely files:

- Add or expand `Services/DragDropService.cs`.
- Update expanded tray item UI.

Scope:

- Drag files to File Explorer and Desktop.
- Mark invalid items as not draggable.
- Begin compatibility testing with browser upload fields, WeChat, and QQ.

Manual tests:

- Drag stored file to File Explorer.
- Drag stored folder to Desktop.
- Drag stored file to Edge upload input.
- Try WeChat and QQ as compatibility targets.

### Stage 8: Settings Window from Tray Icon

Goal:

- Add a small settings window opened from the notification area icon.

Likely files:

- Add `Views/SettingsWindow.xaml` or `SettingsPage.xaml`.
- Add simple settings model if needed.
- Update tray icon menu.

Scope:

- Open settings from tray menu.
- Show edge position and opacity controls.
- Settings may still be in-memory at first.

Manual tests:

- Open settings from tray icon.
- Change controls and confirm no crash.
- Close settings without shutting down resident app.

### Stage 9: Indicator Customization

Goal:

- Make indicator position and opacity actually configurable.

Likely files:

- Add `Services/SettingsService.cs` or `PersistenceService.cs`.
- Update edge indicator service.
- Update settings UI.

Scope:

- Right, left, and top edge positions.
- Indicator opacity.
- Optional length.
- Persist simple settings.

Manual tests:

- Change edge position.
- Change opacity.
- Restart app and confirm settings persist.

### Stage 10: Favorites, Text, URL, Image Thumbnails, and Polish

Goal:

- Broaden content support and improve fit-and-finish after the core tray workflow works.

Likely files:

- Expand models and services.
- Add thumbnail service if needed.
- Add favorites persistence.

Scope:

- Favorites / pinned file references.
- Text and URL support.
- Image thumbnails.
- Invalid source state polish.
- Store readiness review.

Manual tests:

- Add and remove favorites.
- Drop text and URLs where supported.
- Drop images and verify thumbnails.
- Move/delete source files and verify invalid states.

## Manual Testing Checklist

Build checks:

- Build `Debug|x64`.
- Launch packaged profile.
- Confirm no startup crash.

Resident utility checks:

- App launches without showing a normal homepage window.
- Notification area icon appears.
- Tray menu can open settings or expanded tray prototype.
- Tray menu can exit the app.

Edge indicator checks:

- Indicator appears on the right edge.
- Indicator is subtle and non-intrusive.
- Hover expands and mouse leave collapses.
- Multi-DPI behavior is acceptable.

Drag workflow checks:

- File Explorer to TrayDrop.
- Desktop to TrayDrop.
- Multiple files to TrayDrop.
- Folder to TrayDrop.
- TrayDrop to File Explorer.
- TrayDrop to Desktop.
- TrayDrop to Edge and Chrome upload fields.
- TrayDrop to WeChat and QQ.
- Missing source file behavior.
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
- Make resident/background behavior user-visible and user-controllable.
- Provide an obvious exit command from the notification area menu.
- Avoid accounts, cloud sync, telemetry, or servers unless explicitly planned later.
- Review restricted capabilities before submission.
- `systemAIModels` does not match the current MVP and should likely be removed before Store submission unless justified.
- Avoid low-level global hooks unless simpler edge-window approaches fail.
- Prefer user-initiated foreground drag-and-drop.
- Replace default Visual Studio template assets before release.
- Add privacy policy language if telemetry or external communication is introduced later.

## Explicit MVP Non-Goals

- No cloud sync.
- No accounts.
- No mobile companion app.
- No database.
- No complex file preview.
- No cross-device transfer in MVP.
- No server infrastructure.
- No copying files into app storage by default.
- No shell extension in the MVP unless absolutely required.
- No dependence on mouse shaking as the primary trigger.
- No broad global hooks unless a later technical investigation proves they are necessary and Store-acceptable.

## Things Not to Change Without a Concrete Reason

- Do not convert the app away from WinUI 3 or Windows App SDK.
- Do not use Electron, WebView, MAUI, Avalonia, WPF, WinForms, UWP, or React Native.
- Do not add third-party packages before first trying native APIs.
- Do not change package identity casually.
- Do not change target framework casually.
- Do not remove the Stage 1 expanded tray prototype until a replacement expanded tray view exists.
