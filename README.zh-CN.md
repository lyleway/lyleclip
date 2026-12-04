# LyleClip

[![CI](https://github.com/lyleway/lyleclip/actions/workflows/ci.yml/badge.svg)](https://github.com/lyleway/lyleclip/actions/workflows/ci.yml)
[![Windows CI](https://github.com/lyleway/lyleclip/actions/workflows/windows.yml/badge.svg)](https://github.com/lyleway/lyleclip/actions/workflows/windows.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![macOS 14+](https://img.shields.io/badge/macOS-14%2B-lightgrey.svg)](#安装)
[![Windows 10+](https://img.shields.io/badge/Windows-10%2B-blue.svg)](#windows)

[English](README.md) | 简体中文

macOS 与 Windows 原生剪贴板管理器。复制过的内容都保存在本机数据库里,一个快捷键就能找回。

macOS 版用 Swift 编写,界面基于 SwiftUI 与 AppKit,只依赖系统自带的框架。Windows 版用 C# 编写,界面基于 .NET 上的 WPF,自带一个第三方组件,即 SQLite 引擎。两个版本的代码里都没有任何联网功能。

<p align="center">
  <img src="docs/images/panel-cards-light.png" width="260" alt="LyleClip 面板:卡片布局,浅色外观">
  <img src="docs/images/panel-grid-dark.png" width="260" alt="LyleClip 面板:网格布局,深色外观">
</p>

## 功能

macOS 版与 Windows 版共有以下功能。下面的快捷键和少数细节是 macOS 版的;Windows 版的不同之处见 [Windows](#windows)。

- **剪贴板历史。** 文本(富文本保留格式)、链接、代码、颜色、图片和文件,各自用合适的样式展示。再次复制相同的内容,会把它提到最前,而不是重复添加。
- **贴着屏幕边缘的面板。** 用全局快捷键唤出(默认 ⇧⌘V),或用 ⌃⌘V 在鼠标位置唤出,也可以点菜单栏图标。条目可以按卡片、紧凑单行或网格显示。
- **搜索** 覆盖文本、标题,以及图片里的文字(用系统 Vision 框架在本机识别)。
- **列表与智能列表。** 手动收集条目,或让规则自动填充列表:创建日期、来源应用、内容类型、文本、文件扩展名。加入列表的条目不会被自动删除。
- **按你的习惯粘贴。** 双击或按回车粘贴。⇧↩ 以纯文本粘贴(若默认就是纯文本,则保留原格式粘贴)。⌘1 – ⌘9 粘贴第 N 条。可以多选后一起粘贴,还能粘贴成短横线、星号或编号列表。
- **预览与编辑。** 按空格预览,代码带语法高亮。可以编辑文本、添加标题、手动新建文本剪贴,也可以把条目拖到其他应用或拖进列表。
- **隐私规则。** 默认不记录密码管理器,以及被应用标记为机密或临时的内容([nspasteboard.org](https://nspasteboard.org))。可以自行添加应用、剪贴板类型或文本模式(正则表达式),也可以忽略通用剪贴板传来的内容。
- **自动化。** `lyleclip://show`、`show-cursor`、`toggle`、`settings`、`viewer`、`pause`、`resume` 可从快捷指令、Alfred、Raycast 或终端调用(`open lyleclip://pause`)。
- **备份与导入。** 把历史、列表和图片导出为一个 `.lyleclip` 文件。可以从 PasteNow 或 Maccy 导入历史。
- 界面支持英文与简体中文。

## 安装

以下是 macOS 版的安装方法;Windows 版见 [Windows](#windows)。LyleClip 需要 macOS 14(Sonoma)或更高版本,支持 Apple 芯片和 Intel 芯片的 Mac。它常驻菜单栏,可以在设置里打开「登录时启动」。

### 下载安装

1. 从[最新发布](https://github.com/lyleway/lyleclip/releases/latest)下载 `LyleClip-<版本>.zip`,解压后把 `LyleClip.app` 移到 `/Applications`。
2. 打开它。应用没有经过公证(见[现状](#现状)),macOS 会拦下第一次启动:点「完成」,打开「系统设置 → 隐私与安全性」,滚动到「安全性」,点「仍要打开」,再用密码或触控 ID 确认。每下载一个新版本需要操作一次。

想确认下载的安装包确实由本仓库的发布流程构建,可以运行 `gh attestation verify LyleClip-<版本>.zip --repo lyleway/lyleclip`。

### 从源码构建

构建只需要 Swift 工具链:Xcode,或命令行工具(`xcode-select --install`)。项目使用 Swift 6.2 和 6.3 构建和测试。自己构建的应用没有被隔离标记,macOS 不会拦截。

```sh
git clone https://github.com/lyleway/lyleclip.git
cd lyleclip
CONFIG=release scripts/build.sh   # 输出 build/LyleClip.app 的路径
open build/LyleClip.app
```

### 权限

**辅助功能** 只用于自动粘贴:LyleClip 向你正在使用的应用发送 ⌘V。没有这项权限时,选中条目仍会把它拷贝到剪贴板,由你自己按 ⌘V 粘贴。在「设置 → 通用」里点「授予权限…」即可。应用签名时把要求绑定在 bundle identifier 上,所以升级和重新构建后授权都不会失效。

导入其他应用的历史时,macOS 也可能请求相应的访问权限。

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

「以纯文本粘贴最新内容」和「暂停或继续记录」两个可选的全局快捷键,可以在「设置 → 快捷键」里设置。

## 隐私

- 历史只保存在你的 Mac 上,位于 `~/Library/Application Support/LyleClip`:一个 SQLite 数据库和一个 `Images` 文件夹。设置环境变量 `LYLECLIP_DATA_DIR` 可以改放到别处。
- 没有统计、遥测、崩溃上报、检查更新或同步。源码里没有联网代码,可以用 `rg 'URLSession|NWConnection' Sources` 自行核对。只有你打开自己复制的链接,或打开辅助功能设置页时,应用才会把 URL 交给系统。
- 图片里的文字由系统 Vision 框架在本机识别。

## Windows

LyleClip 的 Windows 版是用 C# 和 .NET 10 上的 WPF 编写的原生移植版,源码在 [`windows/`](windows)。它用与 macOS 版相同的 SQLite 格式保存历史,读写相同的 `.lyleclip` 备份,所以在一个系统上做的备份可以导入另一个系统。

### 在 Windows 上安装

LyleClip 需要 Windows 10(2004 版)或更高版本,支持 x64 和 ARM64 的电脑。它常驻通知区域,可以在设置里打开「随 Windows 启动」。

1. 从 [Windows 版发布页](https://github.com/lyleway/lyleclip/releases?q=windows-v)下载 `LyleClip-<版本>-win-x64.zip`(或 `win-arm64`),解压到任意位置,运行 `LyleClip.exe`。运行所需的一切都在 zip 里:没有安装程序,也不需要先安装 .NET。
2. 程序没有代码签名(见[现状](#现状)),所以 Windows SmartScreen 可能会在第一次启动时警告:点「更多信息」,再点「仍要运行」。

想确认下载的安装包确实由本仓库的发布流程构建,可以运行 `gh attestation verify LyleClip-<版本>-win-x64.zip --repo lyleway/lyleclip`。每次发布还附有 SHA-256 校验和文件 `SHA256SUMS.txt`。

### 在 Windows 上使用

按 **Win+Alt+V** 唤出面板,按 **Ctrl+Win+Alt+V** 在鼠标位置唤出,两个快捷键都可以在「设置 → 快捷键」里修改(Win+V 属于 Windows 自带的剪贴板历史)。点击托盘图标也会唤出面板。「以纯文本粘贴最新内容」和「暂停或继续记录」两个可选的全局快捷键也在这里设置。

选中条目后,LyleClip 会把它拷贝到剪贴板,回到你刚才使用的应用,并发送 Ctrl+V。不需要任何权限,但 Windows 不允许普通程序向以管理员身份运行的应用输入:此时条目仍会被拷贝,由你自己按 Ctrl+V 粘贴。

| 按键 | 作用 |
| --- | --- |
| 单击 / 双击 | 选择条目 / 粘贴该条目 |
| Shift+单击 / Ctrl+单击 | 选择多个条目 |
| 上 / 下(网格里还有左 / 右) | 移动选择(按住 Shift 扩展选择) |
| Ctrl+A | 全选条目 |
| Enter | 粘贴所选条目 |
| Shift+Enter | 以纯文本粘贴(或保留原格式粘贴) |
| Ctrl+1 – Ctrl+9 | 粘贴第 N 条 |
| 空格 | 预览所选条目 |
| Ctrl+C | 复制所选条目 |
| Ctrl+F | 搜索 |
| Ctrl+Tab / Ctrl+Shift+Tab | 下一个 / 上一个列表 |
| Ctrl+P | 置顶或取消置顶面板 |
| Ctrl+L | 在卡片、紧凑、网格之间切换 |
| Ctrl+N | 新建文本剪贴 |
| Ctrl+Delete / Ctrl+Z | 删除 / 撤销删除 |
| Ctrl+, | 设置 |
| Esc | 先取消多选、清除搜索,再关闭面板 |

自动化时,给 `LyleClip.exe` 传一个命令:`--show`、`--show-cursor`、`--toggle`、`--settings`、`--viewer`、`--pause` 或 `--resume`。命令会交给正在运行的实例,所以可以从快捷方式、AutoHotkey、任务计划程序或终端调用。

### Windows 上的隐私

- 历史只保存在你的电脑上,位于 `%LOCALAPPDATA%\LyleClip`:一个 SQLite 数据库、一个 `Images` 文件夹、你的设置和一份错误日志。设置环境变量 `LYLECLIP_DATA_DIR` 可以改放到别处。
- 默认不记录密码管理器(1Password、Bitwarden、KeePass、KeePassXC、Dashlane、NordPass、Enpass),也不记录带有 `ExcludeClipboardContentFromMonitorProcessing`、`Clipboard Viewer Ignore` 或 `CanIncludeInClipboardHistory = 0` 标记的剪贴板内容。可以在设置里自行添加应用、剪贴板格式或文本模式(正则表达式)。
- 没有统计、遥测、崩溃上报、检查更新或同步。源码里没有联网代码,可以用 `rg 'HttpClient|WebRequest|WebClient|Socket' windows/src` 自行核对。只有你打开自己复制的链接(`http`、`https`、`ftp`、`ftps` 或 `mailto`)时,应用才会把它交给 Windows。
- 图片里的文字由 Windows 的 OCR 引擎在本机识别,支持「设置 → 时间和语言」里已安装的语言。

### Windows 版与 macOS 版的区别

- 没有 PasteNow、Maccy 的导入功能,它们是 macOS 应用。请改用 `.lyleclip` 备份导入,备份可以来自 macOS 版。
- 自动化用命令行参数,而不是 `lyleclip://` 链接。
- 「在资源管理器中显示」只会选中含多个文件的条目里的第一个文件。
- 没有「忽略通用剪贴板」。
- 界面跟随系统的浅色或深色外观,提供英文与简体中文。

### 在 Windows 上构建与测试

构建需要 [`windows/global.json`](windows/global.json) 里指定的 .NET SDK。

```powershell
git clone https://github.com/lyleway/lyleclip.git
cd lyleclip\windows
dotnet build LyleClip.slnx
dotnet run --project src\LyleClip.App
dotnet test --solution LyleClip.slnx --max-parallel-test-modules 1
```

测试里有真正显示、点击、输入的窗口,需要可交互的桌面。这个解决方案也可以在 macOS 和 Linux 上构建(只适用于 Windows 的项目也能编译,但界面测试无法在那里运行)。

## 开发

项目没有 Xcode 工程,也不是 Swift 包,全部由 `swiftc` 完成。本节讲的是 macOS 版;Windows 版的构建与测试见 [Windows](#在-windows-上构建与测试) 里的 .NET 命令。

| 命令 | 作用 |
| --- | --- |
| `scripts/build.sh` | 调试构建 `build/LyleClip.app`(`CONFIG=release` 为优化构建,`ARCHS="arm64 x86_64"` 构建通用应用) |
| `scripts/test.sh` | 把源码和测试一起编译,用 Swift Testing 运行。加 `--filter <名称>` 只跑一部分;界面快照输出到 `build/snapshots`。`ARCH=x86_64` 经 Rosetta 测试 Intel 架构 |
| `scripts/package.sh` | 把 `build/LyleClip.app` 打成 `build/LyleClip-<版本>.zip`,并按下载后被打开的样子检查解压出来的副本 |
| `scripts/smoke.sh` | 用临时数据目录把 `build/LyleClip.app` 的每个架构各启动一次,确认能启动并保持运行 |
| `scripts/make-icon.sh` | 重新生成 `Resources/AppIcon.icns` |

| 目录 | 内容 |
| --- | --- |
| `Sources/Core` | 模型、SQLite 存储、内容分类、智能列表规则、备份与导入。不含界面 |
| `Sources/Platform` | macOS 集成:剪贴板、全局快捷键、辅助功能、文字识别 |
| `Sources/UI` | SwiftUI 与 AppKit 视图及其视图模型 |
| `Sources/App` | 应用代理、窗口与菜单栏图标,负责把以上各部分装配起来 |
| `Tests` | Swift Testing 测试,包含离屏界面快照 |

欢迎提交问题与拉取请求,提交前请先运行 `scripts/test.sh`。

发布由 GitHub Actions 完成:提高 `Resources/Info.plist` 里的 `CFBundleShortVersionString` 和 `CFBundleVersion`,提交后推送形如 `v1.2.0` 的标签。流程会在两种架构上运行测试、构建通用应用、验证 zip、启动两个架构的切片、生成构建来源证明并发布。

Windows 版的源码按同样的方式组织。`windows/src` 里有 `LyleClip.Core`(模型、SQLite 存储、规则、备份,不含界面)、`LyleClip.Presentation`(视图模型和文案,不依赖任何界面框架)、`LyleClip.Platform`(剪贴板、全局快捷键、粘贴注入、文字识别)和 `LyleClip.App`(WPF 窗口与托盘图标);`windows/tests` 里是测试项目。Windows 版有自己的标签:修改 `windows/Directory.Build.props` 里的 `<Version>`,提交后推送形如 `windows-v0.1.0` 的标签,标签必须与版本一致。*Release (Windows)* 工作流会测试、构建 x64 与 ARM64 两个安装包、把两个都启动一遍、生成构建来源证明并发布。低于 1.0 的版本会标为预发布,Windows 版的发布也不会成为 macOS 下载链接所指向的「最新发布」。

## 现状

LyleClip 还很年轻。发布的安装包使用临时(ad-hoc)签名,没有经过公证,因为公证需要付费的 Apple Developer Program 会员资格;所以 macOS 会要求你确认第一次启动(见[下载安装](#下载安装))。应用也没有启用沙盒。

Windows 版更新,在真实电脑上用得还很少。它的发布没有代码签名,因为那需要付费证书;所以 SmartScreen 可能会要求你确认第一次启动(见[在 Windows 上安装](#在-windows-上安装))。

## 关联声明

LyleClip 起初是一个学习项目,设计上受 PasteNow 启发。它是独立项目,与 PasteNow、Maccy 均无关联,也未获得它们的认可。所有产品名称均为各自所有者的商标。导入功能从临时副本里读取 PasteNow 和 Maccy 的历史,不会改动原始数据。

## 许可证

[MIT](LICENSE) © 2026 Lyle Way
