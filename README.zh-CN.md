# LyleClip

[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![macOS 14+](https://img.shields.io/badge/macOS-14%2B-lightgrey.svg)](#安装)
[![Windows 10+](https://img.shields.io/badge/Windows-10%2B-blue.svg)](#windows)

[English](README.md) | 简体中文

macOS 与 Windows 原生剪贴板管理器。复制过的内容都保存在你的电脑上,一个快捷键就能找回。

<p align="center">
  <img src="docs/images/panel-cards-light.png" width="26%" alt="LyleClip 面板:卡片布局,浅色外观">
  <img src="docs/images/panel-grid-dark.png" width="26%" alt="LyleClip 面板:网格布局,深色外观">
  <img src="docs/images/settings-general-light.png" width="41%" alt="LyleClip 设置窗口:通用页,浅色外观">
</p>

## 功能

- **剪贴板历史。** 文本(富文本保留格式)、链接、代码、颜色、图片和文件。
- **贴着屏幕边缘的面板。** 条目可以按卡片、紧凑单行或网格显示。macOS 版可以用底部的筛选按钮(或 ⌥⇥)只看某一种类型。
- **搜索** 文本、标题,以及图片里的文字(在本机识别)。macOS 版还认得二维码和条码:可以按它们的内容搜索、拷贝内容,或打开其中的链接。
- **列表与智能列表。** 手动收集条目,或让智能列表按日期、应用、类型、文本或文件扩展名自动归集。加入列表的条目不会被自动删除。
- **按你的习惯粘贴。** 以纯文本或保留格式粘贴;可以多选后一起粘贴,还能粘贴成项目符号或编号列表。
- **预览与编辑。** 按空格预览(代码带语法高亮)。可以编辑文本、添加标题、自己写新条目,也可以把条目拖到其他应用或列表里。
- **隐私规则。** 默认不记录密码管理器和被应用标记为私密的内容。可以自行添加要忽略的应用或文本模式。
- **备份与导入。** 把历史、列表和图片导出为一个文件,在另一台电脑(Mac 或 Windows)上导入。macOS 版还可以从 PasteNow 或 Maccy 导入,不会改动原始数据。
- **自动化。** 七个命令(`show`、`show-cursor`、`toggle`、`settings`、`viewer`、`pause`、`resume`)可从快捷指令、Alfred、Raycast、AutoHotkey 和脚本调用;写法见「设置 → 快捷键」。
- **命令行(macOS)。** `lyleclip search`、`get`、`add`、`copy` 可以在终端和脚本里读写历史,加 `--json` 方便程序读取。在「设置 → 快捷键」里一键安装。
- 界面支持英文与简体中文。

## 安装

### macOS

需要 macOS 14(Sonoma)或更高版本,支持 Apple 芯片和 Intel 芯片的 Mac。LyleClip 常驻菜单栏。

1. 从[最新发布](https://github.com/lyleway/lyleclip/releases/latest)下载 `LyleClip-<版本>.zip`,解压后把 `LyleClip.app` 移到 `/Applications`。
2. 打开它。应用没有经过公证,macOS 会拦下第一次启动:点「完成」,打开「系统设置 → 隐私与安全性」,滚动到「安全性」,点「仍要打开」,再用密码或触控 ID 确认。每个新版本都要重复一次。

想让 LyleClip 替你粘贴,请在「设置 → 通用」里点「授予权限…」授予辅助功能权限。没有它时,选中条目只会把它拷贝到剪贴板,由你自己按 ⌘V。

### Windows

需要 Windows 10(2004 版)或更高版本,支持 x64 和 ARM64 的电脑。LyleClip 常驻通知区域。

1. 从 [Windows 版发布页](https://github.com/lyleway/lyleclip/releases?q=windows-v)下载 `LyleClip-<版本>-win-x64.zip`(或 `win-arm64`),解压到任意位置,运行 `LyleClip.exe`。没有安装程序,也不需要安装其他东西。
2. 程序没有代码签名,所以 Windows SmartScreen 可能会在第一次启动时警告:点「更多信息」,再点「仍要运行」。

在 Windows 11 上,智能应用控制可能会直接拦截未签名的程序,而且 Windows 不允许只放行单个应用。如果它拦下了 LyleClip,请在「Windows 安全中心 → 应用和浏览器控制 → 智能应用控制设置」里关闭它。

### 更新

LyleClip 不会自己更新,但有新版本时会告诉你:菜单栏图标上会出现一个小圆点(Windows 上托盘图标的提示文字会写明),图标右键菜单的第一项变成「发现新版本 X…」,点它就打开发布页。退出 LyleClip,按第一次安装的方式装上新版本即可,历史和设置都会保留。「设置 → 关于」里也有「检查更新」按钮。

## 快速上手

1. 照常复制。
2. 按 **⇧⌘V**(Windows 上按 **Win+Alt+V**),或点菜单栏、托盘图标,打开面板。
3. 用方向键或鼠标选中条目,按 **Enter** 或双击粘贴。

**空格**预览条目(搜索时用 **⇧空格**),**Shift+Enter** 以纯文本粘贴。所有快捷键(包括可以修改的)都列在「设置 → 快捷键」里。

## 命令行(macOS)

在「设置 → 快捷键」里找到「命令行工具」,点「安装」,就会在 `~/.local/bin` 里放一个 `lyleclip` 命令。安装不需要密码,也不会改动别的东西。如果终端找不到它,请把这个文件夹加入 `PATH`。

```sh
lyleclip search invoice --type image --since 7d   # 最新的在前
lyleclip get --latest | pbcopy                    # 条目内容,与保存时完全一致
echo "a note" | lyleclip add                      # 保存文本(也可以 lyleclip add "a note")
lyleclip copy 42                                  # 把条目放进剪贴板
```

- `--type` 可选 `text`、`link`、`code`、`color`、`image`、`file`。`--since` 写成 `30m`、`12h`、`7d` 或 `2w`。`-n` / `--limit` 设置列出多少条(默认 20)。
- `get` 对图片给出图片文件的路径;加 `--json` 还会给出图里识别出的文字。
- `add` 的保存方式与应用一致:相同文本不会存两份,只会提到最前,并遵守你设置的历史上限。
- `--json` 输出一个 JSON 对象。每条有 `id`、`kind` 和 `date`(ISO 8601,UTC),有的话还有 `title`、`source`、`imagePath`。`search` 输出 `{"total": 符合条件的总数, "items": [...]}`,每条带最多 200 字的 `preview`;`get` 改为给出完整的 `content`(图片则是 `recognizedText`)。字段只会增加,不会改名或删除。出错时以 JSON 写到标准错误。
- 退出码:0 成功,1 失败,2 用法错误或输入无法使用,3 找不到,4 历史无法读取。

先打开一次 LyleClip,让历史建立起来;之后不论应用是否在运行,命令都能用。它读的就是应用里的同一份历史,所以在哪个程序里运行它,那个程序就能读到你复制过的所有内容,请只配合你信任的工具使用。`lyleclip --help` 会列出全部用法。

## 隐私

历史只保存在你的电脑上。没有统计、遥测、崩溃上报或同步。

LyleClip 每天一次向 GitHub 询问是否有新版本(没查成功会过一小时再试)。这是应用发出的唯一一个网络请求,也是应用里唯一的联网代码。不会发送任何关于你或剪贴板的信息;和你访问任何网站一样,GitHub 能看到你的 IP 地址,以及应用的名称和版本(`LyleClip/<版本>`)。想关掉它,请在「设置 → 关于」里取消勾选「自动检查更新」。

## 参与贡献

从源码构建或参与贡献,见 [CONTRIBUTING.md](CONTRIBUTING.md)(英文)。安全问题请通过 [GitHub 的安全公告](https://github.com/lyleway/lyleclip/security/advisories/new)私下报告。

## 社区支持

[LINUX DO](https://linux.do/):交流使用经验、反馈问题与建议。

## 许可证

[MIT](LICENSE) © 2026 Lyle Way
