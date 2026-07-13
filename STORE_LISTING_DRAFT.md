# TrayDrop 暂寄 — Microsoft Store Listing Draft

> Draft for Partner Center. Verify character limits, reserved name, pricing, markets, age rating, support contact, and privacy-policy URL before submission.

## App name

**TrayDrop 暂寄**

## Short Chinese description

把文件临时放在屏幕边缘，随时搜索、预览并拖出到需要的位置。

## Long Chinese description

TrayDrop 暂寄是一款轻量的 Windows 文件暂存与拖放中转工具。

把文件或文件夹拖到屏幕边缘的浮标，即可把它们作为本地引用临时收进 TrayDrop。需要使用时，悬停展开托盘，搜索、筛选或预览项目，再将一个或多个文件拖出到桌面、文件资源管理器或支持标准文件拖放的应用。

TrayDrop 不会把文件上传到云端，也不会移动或删除原文件。移除卡片只会从 TrayDrop 列表中移除该引用。列表和设置保存在当前设备的应用本地数据中；如果原文件被移动或删除，TrayDrop 会保留卡片并提示源文件不可用。

应用以安静的边缘浮标和通知区域图标运行，可停靠在屏幕左侧、右侧或顶部，并提供主显示器或鼠标所在显示器的基础显示策略。可选的开机启动功能使用 Windows 启动任务机制，并始终以系统报告的实际状态为准。

适合需要在文件资源管理器、浏览器上传区、聊天工具和工作应用之间频繁中转文件的用户。

## Short English description

A lightweight Windows edge tray for temporarily holding, finding, previewing, and dragging local files.

## Long English description

TrayDrop is a lightweight local file transfer tray for Windows.

Drag files or folders to the floating handle at the edge of your screen to keep temporary references in one convenient place. When you need them, hover to open TrayDrop, search, filter, or preview your items, then drag one or several files to the Desktop, File Explorer, or another app that accepts standard Windows file drops.

TrayDrop does not upload your files, move them, or delete the originals. Removing a card only removes its reference from TrayDrop. Your tray list and settings are stored locally in the app's data on your device. If a source file is moved or deleted, TrayDrop keeps the card and clearly marks the source as unavailable.

TrayDrop runs quietly as an edge handle and notification-area utility. It supports left, right, and top docking, plus a basic choice between the primary display and the display under the mouse pointer. Optional startup-on-login uses the Windows StartupTask mechanism and reports the real status provided by Windows.

TrayDrop is designed for people who frequently move files between File Explorer, browser upload areas, chat tools, and work apps.

## Feature bullet list

- Temporarily hold local file and folder references without copying the original data
- Persistent tray list with missing-source detection
- Search, type filtering, and sorting
- Image and text preview, plus metadata for other file types
- Multi-selection with select-all and clear-selection actions
- Copy-based drag-out using standard Windows storage items
- Automatic tray collapse during drag-out
- Left, right, and top edge docking
- Notification-area menu and optional startup on login
- Basic primary-display and pointer-display strategies
- Local-only operation with no account, cloud sync, analytics, or advertising

## Suggested keywords

### Chinese

`文件暂存`, `文件中转`, `拖拽`, `效率工具`, `文件托盘`, `临时文件`, `多选`, `文件管理`, `TrayDrop`, `暂寄`

### English

`file tray`, `drag and drop`, `file transfer`, `temporary files`, `productivity`, `edge tray`, `file staging`, `multi-select`, `local files`, `TrayDrop`

## Suggested screenshots list

1. First-run welcome window with TrayDrop branding.
2. Empty expanded edge tray with the product logo.
3. Tray containing image, document, PDF, audio, text, and folder cards.
4. Multi-selection state with selected count and actions.
5. Search and type-filter experience.
6. Image or text preview panel.
7. Dragging selected files toward File Explorer, with copy behavior explained in the caption.
8. Settings page showing docking, size, display strategy, startup, and help.
9. A composed left/right/top docking overview using real screenshots only.

## Suggested category

**Productivity**  
Alternative if Partner Center taxonomy differs: **Utilities & tools**.

## Notes for certification reviewers

- TrayDrop is a packaged WinUI 3 desktop utility and declares `runFullTrust` for its desktop process.
- On launch, the app normally appears as a narrow handle at the selected screen edge and as a notification-area icon; this is expected behavior, not a failed launch.
- Hover over the edge handle or choose **显示 TrayDrop** from the notification-area menu to open the tray.
- Use the notification-area menu item **退出** to terminate the app completely.
- The optional startup task is disabled by default. Its internal TaskId is retained for upgrade compatibility; the visible name is `TrayDrop 暂寄`.
- Drag-in and drag-out tests require accessible local test files. Drag-out requests **Copy**, never Move, and does not remove cards.
- TrayDrop accesses file contents locally only when the user requests preview or participates in drag/drop operations.
- No account, network service, telemetry, advertising SDK, or third-party tracking is included.
- Advanced PDF/Office rendering, cloud sync, and one-handle-per-monitor behavior are not claimed for version 1.0.

## Partner Center fields still required

- Support contact email: **TBD**
- Support URL: **TBD**
- Public privacy-policy URL: **TBD — publish `PRIVACY_POLICY_DRAFT.md` on a stable HTTPS page**
- Pricing and availability markets: **TBD**
- Age rating questionnaire: **TBD**
- Copyright/trademark declaration: **TBD**

