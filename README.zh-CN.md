# LyleClip

[![CI](https://github.com/lyleway/lyleclip/actions/workflows/ci.yml/badge.svg)](https://github.com/lyleway/lyleclip/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![macOS 14+](https://img.shields.io/badge/macOS-14%2B-lightgrey.svg)](#安装)

[English](README.md) | 简体中文

macOS 原生剪贴板管理器。复制过的内容都保存在本机数据库里,一个快捷键就能找回。

LyleClip 用 Swift 编写,界面基于 SwiftUI 与 AppKit。只依赖系统自带的框架,代码里没有任何联网功能。

<p align="center">
  <img src="docs/images/panel-cards-light.png" width="260" alt="LyleClip 面板:卡片布局,浅色外观">
  <img src="docs/images/panel-grid-dark.png" width="260" alt="LyleClip 面板:网格布局,深色外观">
</p>

## 功能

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

LyleClip 需要 macOS 14(Sonoma)或更高版本,支持 Apple 芯片和 Intel 芯片的 Mac。它常驻菜单栏,可以在设置里打开「登录时启动」。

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

## 开发

项目没有 Xcode 工程,也不是 Swift 包,全部由 `swiftc` 完成。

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

欢迎提交问题与拉取请求,提交前请先阅读 [CONTRIBUTING.md](CONTRIBUTING.md)(英文)。安全问题请按 [SECURITY.md](SECURITY.md) 私下报告。

发布由 GitHub Actions 完成:提高 `Resources/Info.plist` 里的 `CFBundleShortVersionString` 和 `CFBundleVersion`,提交后推送形如 `v1.2.0` 的标签。流程会在两种架构上运行测试、构建通用应用、验证 zip、启动两个架构的切片、生成构建来源证明并发布。

## 现状

LyleClip 还很年轻。发布的安装包使用临时(ad-hoc)签名,没有经过公证,因为公证需要付费的 Apple Developer Program 会员资格;所以 macOS 会要求你确认第一次启动(见[下载安装](#下载安装))。应用也没有启用沙盒。

## 关联声明

LyleClip 起初是一个学习项目,设计上受 PasteNow 启发。它是独立项目,与 PasteNow、Maccy 均无关联,也未获得它们的认可。所有产品名称均为各自所有者的商标。导入功能从临时副本里读取 PasteNow 和 Maccy 的历史,不会改动原始数据。

## 许可证

[MIT](LICENSE) © 2026 Lyle Way
