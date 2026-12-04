<p align="center"><img src="docs/images/traydrop-logo.png" width="120" alt="TrayDrop logo"></p>
<h1 align="center">TrayDrop 暂寄</h1>
<p align="center">拖进屏幕边缘，随时取用。为跨窗口拖放准备的 Windows 文件暂存栏。</p>
<p align="center">
  <a href="https://github.com/Owenbigmilk/TrayDrop/releases/latest"><strong>下载 Windows 版</strong></a> ·
  <a href="https://apps.microsoft.com/detail/9nv3dfq8d914">Microsoft Store</a> ·
  <a href="docs/README.en.md">English</a> ·
  <a href="LICENSE">MIT</a>
</p>

## 截图

<p align="center"><img src="docs/images/tray-states.png" width="760" alt="TrayDrop 界面截图，左侧为空托盘，右侧已暂存文件"></p>

[查看外观设置截图](docs/images/settings-appearance.png) · [查看文件暂存流程图](docs/images/workflow.png)

## 安装

支持 Windows 10 1809（内部版本 17763）及更新版本，包括 Windows 11。在 **设置 → 系统 → 关于 → 系统类型** 中查看处理器架构，再到 [GitHub Releases](https://github.com/Owenbigmilk/TrayDrop/releases/latest) 选取相应文件。

| 架构 | 适用电脑 | 下载文件 |
| --- | --- | --- |
| x64 | 常见的 64 位 Intel / AMD 电脑 | `windows-x64-setup.exe` 或 `windows-x64-zip.zip` |
| ARM64 | Windows on Arm 电脑 | `windows-arm64-setup.exe` 或 `windows-arm64-zip.zip` |
| x86 | 32 位 Windows | `windows-x86-setup.exe` 或 `windows-x86-zip.zip` |

双击 **EXE** 安装。安装器会添加开始菜单快捷方式，可从 Windows 的已安装应用列表卸载。**ZIP** 版需要完整解压，再运行目录中的 `TrayDrop.exe`。两种 GitHub 发行包都内置 .NET 和 Windows App SDK 运行时。

GitHub 安装包尚未做 Authenticode 签名，Windows 可能显示 SmartScreen 提示。Release 附有 `SHA256SUMS.txt`，可用 PowerShell 的 `Get-FileHash` 核对完整性。需要应用内自启动开关时，请使用 Microsoft Store 版。

## 使用

1. 点击屏幕边缘的浮标，或按 **Ctrl + Alt + T** 打开托盘。
2. 将文件或文件夹拖入托盘，也可在资源管理器复制后粘贴到托盘。暂存记录引用原始路径，移除记录时原文件仍留在原位。
3. 把文件拖进其他窗口，或选中项目后复制。需要另存整批文件时，可以导出到文件夹或 ZIP。

- **固定与检索**。将常用文件固定在列表顶部，临时项目可配合自动清理使用。支持搜索、多选和排序。
- **适配桌面**。可调整浮标边缘、展开尺寸、快捷键和多显示器定位，支持简体中文、英语及浅色和深色外观。
- **在局域网取用**。可手动开启只读 WebDAV，以密码从同一网络的浏览器或文件管理器访问暂存项。服务默认关闭，使用 HTTP，请仅在信任的局域网启用。

## 源码与构建

TrayDrop 使用 **C#、.NET 8 和 WinUI 3**。界面在 [Views](Views/)，设置、托盘、持久化和局域网服务在 [Services](Services/)，数据类型在 [Models](Models/)，应用图标在 [Assets](Assets/)。

在 Windows 上安装 .NET 8 或更新版本的 SDK，以及 [Inno Setup 6.5+](https://jrsoftware.org/isinfo.php)。克隆后在 PowerShell 中运行：

```powershell
git clone https://github.com/Owenbigmilk/TrayDrop.git
cd TrayDrop
.\scripts\Build-Release.ps1 -Architecture x64 -InnoCompiler 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe'
```

生成的文件位于 `artifacts/github/<版本>/`。省略 `-Architecture` 可构建全部架构，使用 `-ZipOnly` 可跳过安装器编译。GitHub Release 也提供与版本标签对应的源码 ZIP 和 TAR。

## 反馈

可通过 [GitHub Issues](https://github.com/Owenbigmilk/TrayDrop/issues) 报告问题。请附上 Windows 版本、TrayDrop 版本、安装类型和复现步骤，提交截图前请检查文件名和路径。

TrayDrop 由 Owen Junwei Wen 开发，采用 [MIT 许可证](LICENSE)。
