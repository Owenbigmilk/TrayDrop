# TrayDrop 暂寄 Privacy Policy / 隐私政策（草案）

Effective date / 生效日期：2026-07-13  
Status / 状态：Draft — must be reviewed and published at a stable public HTTPS URL before Microsoft Store submission.

## 中文

### 1. 概述

TrayDrop 暂寄是一款在 Windows 设备本地运行的文件暂存与拖放中转工具。本政策说明应用如何处理用户选择加入 TrayDrop 的文件、文件夹和相关信息。

### 2. 不上传用户文件

TrayDrop 暂寄不会把用户文件或文件内容上传到开发者服务器或任何云端服务。应用不提供云同步功能，也不要求用户注册或登录账户。

### 3. 本地保存的数据

为了在应用重启后恢复暂存列表，TrayDrop 会在当前 Windows 用户的应用本地数据目录中保存：

- 用户加入 TrayDrop 的文件或文件夹路径；
- 显示名称、文件/文件夹类型、加入时间和自定义顺序等列表元数据；
- 缺失源文件状态等可重新检测的信息；
- 应用设置，例如浮标位置、面板大小、显示器策略、设置窗口位置和首次使用说明状态。

这些数据保存在用户设备本地，不会由 TrayDrop 上传。TrayDrop 不会把原文件复制到自己的应用数据目录。

### 4. 文件内容访问

TrayDrop 只会在完成用户请求的本地功能时访问文件内容，例如：

- 为支持的图片或文本文件生成本地预览；
- 获取 Windows 提供的本地缩略图；
- 将用户选择的文件或文件夹作为标准 Windows 拖放项目提供给目标应用；
- 检查源路径是否仍然存在。

上述处理均在用户设备本地进行。拖放目标应用收到文件后如何处理数据，由该目标应用自己的隐私政策决定。

### 5. 账户、分析和广告

TrayDrop 暂寄：

- 不需要用户账户；
- 不收集分析数据或使用遥测服务；
- 不包含广告；
- 不使用第三方跟踪 SDK；
- 不出售或共享个人数据。

如果未来版本加入任何会改变上述情况的功能，本政策将在该功能发布前更新。

### 6. 开机启动

当用户主动启用“开机时自动启动 TrayDrop”时，应用使用 Windows packaged app 的 StartupTask 机制请求启动权限。Windows 可能允许、拒绝或由组织策略禁用该设置。TrayDrop 不使用注册表启动项绕过 Windows 的控制。

### 7. 用户控制和删除

用户可以随时：

- 从 TrayDrop 移除单个项目；
- 清空整个暂存列表；
- 关闭开机启动；
- 通过 Windows 设置卸载应用。

从 TrayDrop 移除项目只会删除 TrayDrop 保存的引用，不会删除、移动或修改原文件。卸载应用通常会由 Windows 清除应用本地数据；具体行为受 Windows 和组织设备管理策略控制。

### 8. 数据安全和保留

TrayDrop 的列表和设置存储在 Windows 为当前应用和用户提供的本地应用数据位置。数据会保留到用户清除列表、卸载应用，或 Windows 清理应用数据为止。用户应继续使用适当的 Windows 账户、磁盘加密和设备访问控制保护本地文件。

### 9. 儿童隐私

TrayDrop 不会有意收集儿童或其他用户的个人数据，也不提供账户、社交或在线通信功能。

### 10. 联系方式

隐私问题联系邮箱：**TBD — must be supplied before publication**  
支持网站：**TBD**

## English

### 1. Overview

TrayDrop is a local Windows file staging and drag-and-drop utility. This policy explains how the app handles files, folders, and related information that a user chooses to place in TrayDrop.

### 2. No file uploads or cloud sync

TrayDrop does not upload user files or file contents to the developer's servers or to any cloud service. The app does not provide cloud synchronization and does not require a user account or sign-in.

### 3. Data stored locally

To restore the tray after the app restarts, TrayDrop stores the following in the current Windows user's local app data:

- Paths of files and folders added to TrayDrop;
- Display names, file/folder type, added time, custom order, and similar tray metadata;
- Missing-source status and other information that can be checked again locally;
- App settings such as handle position, panel size, display strategy, settings-window position, and first-run state.

This information remains on the user's device and is not uploaded by TrayDrop. TrayDrop does not copy the original files into its own app data folder.

### 4. Local access to file contents

TrayDrop accesses file contents only when needed to perform a user-requested local feature, including:

- Creating a local preview for supported image or text files;
- Requesting local thumbnails provided by Windows;
- Providing selected files or folders as standard Windows drag-and-drop storage items;
- Checking whether a source path still exists.

These operations occur locally on the user's device. If a user drops files into another application, that application's privacy policy governs how the destination handles the files.

### 5. Accounts, analytics, advertising, and tracking

TrayDrop:

- Does not require a user account;
- Does not collect analytics or use a telemetry service;
- Does not display advertising;
- Does not include third-party tracking SDKs;
- Does not sell or share personal data.

If a future version introduces behavior that changes these statements, this policy will be updated before that feature is released.

### 6. Startup on login

If the user enables **Start TrayDrop automatically when Windows starts**, TrayDrop uses the Windows StartupTask mechanism for packaged apps to request permission. Windows may allow, deny, or disable this setting through organization policy. TrayDrop does not use a registry startup entry to bypass Windows controls.

### 7. User controls and deletion

Users can:

- Remove individual items from TrayDrop;
- Clear the complete tray list;
- Disable startup on login;
- Uninstall the app through Windows Settings.

Removing an item from TrayDrop removes only the locally stored reference. It does not delete, move, or modify the original file. Windows normally removes app-local data when the app is uninstalled, subject to Windows and organization device-management behavior.

### 8. Security and retention

TrayDrop stores its list and settings in the Windows app-local data location for the current app and user. Data remains until the user clears the list, uninstalls the app, or Windows clears the app data. Users should continue to protect local files with appropriate Windows account security, disk encryption, and device access controls.

### 9. Children's privacy

TrayDrop does not knowingly collect personal data from children or other users and does not provide accounts, social features, or online communication.

### 10. Contact

Privacy contact email: **TBD — must be supplied before publication**  
Support website: **TBD**
