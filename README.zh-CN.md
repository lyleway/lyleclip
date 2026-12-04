# LyleClip

[![CI](https://github.com/lyleway/lyleclip/actions/workflows/ci.yml/badge.svg)](https://github.com/lyleway/lyleclip/actions/workflows/ci.yml)
[![Windows CI](https://github.com/lyleway/lyleclip/actions/workflows/windows.yml/badge.svg)](https://github.com/lyleway/lyleclip/actions/workflows/windows.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![macOS 14+](https://img.shields.io/badge/macOS-14%2B-lightgrey.svg)](#安装)
[![Windows 10+](https://img.shields.io/badge/Windows-10%2B-blue.svg)](#windows)

[English](README.md) | 简体中文

macOS 与 Windows 原生剪贴板管理器。复制过的内容都保存在本机数据库里,一个快捷键就能找回。

<p align="center">
  <img src="docs/images/panel-cards-light.png" width="260" alt="LyleClip 面板:卡片布局,浅色外观">
  <img src="docs/images/panel-grid-dark.png" width="260" alt="LyleClip 面板:网格布局,深色外观">
</p>

## 功能

- **剪贴板历史。** 文本(富文本保留格式)、链接、代码、颜色、图片和文件。再次复制相同的内容,会把它提到最前,而不是重复添加。
- **贴着屏幕边缘的面板。** 用全局快捷键唤出(macOS 默认 ⇧⌘V,Windows 默认 Win+Alt+V),也可以点菜单栏或托盘图标。条目可以按卡片、紧凑单行或网格显示。
- **搜索** 覆盖文本、标题,以及图片里的文字(在本机识别)。
- **列表与智能列表。** 手动收集条目,或让规则自动填充列表:创建日期、来源应用、内容类型、文本、文件扩展名。加入列表的条目不会被自动删除。
- **按你的习惯粘贴。** 以纯文本或保留原格式粘贴。可以多选后一起粘贴,还能粘贴成短横线、星号或编号列表。
- **预览与编辑。** 按空格预览,代码带语法高亮。可以编辑文本、添加标题、手动新建文本剪贴,也可以把条目拖到其他应用或拖进列表。
- **隐私规则。** 默认不记录密码管理器,以及被应用标记为机密或临时的内容。可以自行添加应用、剪贴板类型或文本模式(正则表达式);macOS 版还可以忽略通用剪贴板传来的内容。
- **自动化。** 在 macOS 上,`lyleclip://show`、`show-cursor`、`toggle`、`settings`、`viewer`、`pause`、`resume` 可从快捷指令、Alfred、Raycast 或终端调用(`open lyleclip://pause`)。在 Windows 上,把 `--show`、`--show-cursor`、`--toggle`、`--settings`、`--viewer`、`--pause` 或 `--resume` 传给 `LyleClip.exe`,可以从快捷方式、AutoHotkey、任务计划程序或终端调用。
- **备份与导入。** 把历史、列表和图片导出为一个 `.lyleclip` 文件,在一个系统上做的备份可以导入另一个系统。macOS 版还可以从 PasteNow 或 Maccy 导入历史,不会改动原始数据。
- 界面支持英文与简体中文。

## 安装

### macOS

需要 macOS 14(Sonoma)或更高版本,支持 Apple 芯片和 Intel 芯片的 Mac。LyleClip 常驻菜单栏。

1. 从[最新发布](https://github.com/lyleway/lyleclip/releases/latest)下载 `LyleClip-<版本>.zip`,解压后把 `LyleClip.app` 移到 `/Applications`。
2. 打开它。应用没有经过公证,macOS 会拦下第一次启动:点「完成」,打开「系统设置 → 隐私与安全性」,滚动到「安全性」,点「仍要打开」,再用密码或触控 ID 确认。每下载一个新版本需要操作一次。

### Windows

需要 Windows 10(2004 版)或更高版本,支持 x64 和 ARM64 的电脑。LyleClip 常驻通知区域。

1. 从 [Windows 版发布页](https://github.com/lyleway/lyleclip/releases?q=windows-v)下载 `LyleClip-<版本>-win-x64.zip`(或 `win-arm64`),解压到任意位置,运行 `LyleClip.exe`。没有安装程序,也不需要先安装 .NET。
2. 程序没有代码签名,所以 Windows SmartScreen 可能会在第一次启动时警告:点「更多信息」,再点「仍要运行」。

### 验证下载

想确认下载的安装包确实由本仓库的发布流程构建,可以运行 `gh attestation verify <zip> --repo lyleway/lyleclip`。Windows 版每次发布还附有 SHA-256 校验和文件 `SHA256SUMS.txt`。

### 权限

- **macOS** 的辅助功能只用于自动粘贴:LyleClip 向你正在使用的应用发送 ⌘V。没有这项权限时,选中条目仍会把它拷贝到剪贴板,由你自己按 ⌘V 粘贴。在「设置 → 通用」里点「授予权限…」即可。导入其他应用的历史时,macOS 也可能请求相应的访问权限。
- **Windows** 不需要任何权限:选中条目后,LyleClip 会把它拷贝到剪贴板,并向你刚才使用的应用发送 Ctrl+V。Windows 不允许普通程序向以管理员身份运行的应用输入,此时条目仍会被拷贝,由你自己按 Ctrl+V 粘贴。

## 快捷键

| 按键 | 作用 |
| --- | --- |
| ⇧⌘V / ⌃⌘V | 唤出面板 / 在鼠标位置唤出(均可修改) |
| ↑ ↓(网格里还有 ← →) | 移动选择(按住 ⇧ 扩展选择) |
| ↩ 或双击 | 粘贴 |
| ⇧↩ | 以纯文本粘贴(或保留原格式粘贴) |
| ⌘1 – ⌘9 | 粘贴第 N 条 |
| 空格 | 预览所选条目 |
| ⌘F | 搜索 |
| ⌃⇥ / ⌃⇧⇥ | 下一个 / 上一个列表 |
| ⌘P | 保持面板置顶 |
| ⌘L | 在卡片、紧凑、网格之间切换 |
| ⌘N | 新建文本剪贴 |
| ⌘⌫ / ⌘Z | 删除 / 撤销删除 |
| ⌘, | 设置 |
| Esc | 先取消多选、清除搜索,再关闭面板 |

在 Windows 上,**Win+Alt+V** 唤出面板,**Ctrl+Win+Alt+V** 在鼠标位置唤出(Win+V 属于 Windows 自带的剪贴板历史)。面板里用 Ctrl 代替 ⌘ 和 ⌃,用 Enter 代替 ↩,用 Delete 代替 ⌫。另外,Shift+单击、Ctrl+单击可以选择多个条目,Ctrl+A 全选,Ctrl+C 复制所选条目。

全局快捷键(包括可选的「以纯文本粘贴最新内容」和「暂停或继续记录」)都可以在「设置 → 快捷键」里设置。

## 隐私

- 历史只保存在你的电脑上:macOS 位于 `~/Library/Application Support/LyleClip`,Windows 位于 `%LOCALAPPDATA%\LyleClip`,里面是一个 SQLite 数据库和一个 `Images` 文件夹(Windows 上还有你的设置和一份错误日志)。设置环境变量 `LYLECLIP_DATA_DIR` 可以改放到别处。
- 默认不记录的内容:macOS 上是密码管理器,以及被应用标记为机密或临时的内容([nspasteboard.org](https://nspasteboard.org));Windows 上是 1Password、Bitwarden、KeePass、KeePassXC、Dashlane、NordPass、Enpass,以及带有 `ExcludeClipboardContentFromMonitorProcessing`、`Clipboard Viewer Ignore` 或 `CanIncludeInClipboardHistory = 0` 标记的剪贴板内容。
- 没有统计、遥测、崩溃上报、检查更新或同步。源码里没有联网代码,可以用 `rg 'URLSession|NWConnection' Sources`(macOS)或 `rg 'HttpClient|WebRequest|WebClient|Socket' windows/src`(Windows)自行核对。只有你打开自己复制的链接(Windows 上限于 `http`、`https`、`ftp`、`ftps` 或 `mailto`),或在 macOS 上打开辅助功能设置页时,应用才会把 URL 交给系统。
- 两个系统上的应用都没有启用沙盒。

## 参与贡献

构建与测试方法见 [CONTRIBUTING.md](CONTRIBUTING.md)(英文),提交问题或拉取请求前请先阅读。安全问题请按 [SECURITY.md](SECURITY.md) 私下报告。

## 许可证

[MIT](LICENSE) © 2026 Lyle Way
