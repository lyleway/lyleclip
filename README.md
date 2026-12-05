# LyleClip

[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![macOS 14+](https://img.shields.io/badge/macOS-14%2B-lightgrey.svg)](#install)
[![Windows 10+](https://img.shields.io/badge/Windows-10%2B-blue.svg)](#windows)

English | [简体中文](README.zh-CN.md)

A native clipboard manager for macOS and Windows. Everything you copy is saved on your computer, one shortcut away.

<p align="center">
  <img src="docs/images/panel-cards-light.png" width="260" alt="The LyleClip panel with card layout, light appearance">
  <img src="docs/images/panel-grid-dark.png" width="260" alt="The LyleClip panel with grid layout, dark appearance">
</p>

## Features

- **Clipboard history.** Text (rich text keeps its formatting), links, code, colors, images and files. Copying the same thing again moves it to the top instead of adding a duplicate.
- **A panel on the edge of your screen.** Show items as cards, compact rows or a grid.
- **Search** text, titles and the text inside images (recognized on your computer).
- **Lists and smart lists.** Collect clips by hand, or let smart lists fill themselves by date, app, type, text or file extension. Items in a list are never deleted automatically.
- **Paste your way.** As plain text or with formatting, or select several items and paste them together, even as a bulleted or numbered list.
- **Preview and edit.** Press Space to preview (code is highlighted). Edit text, add titles, write your own clips, or drag clips into other apps or lists.
- **Privacy rules.** Password managers and anything an app marks as private are skipped by default. Add your own apps, clipboard types or text patterns to skip.
- **Backup and import.** Export your history, lists and images to one file and import it on another computer, Mac or Windows. On macOS you can also import from PasteNow or Maccy; the original data is never modified.
- **Automation.** Seven commands (`show`, `show-cursor`, `toggle`, `settings`, `viewer`, `pause`, `resume`) work from Shortcuts, Alfred, Raycast, AutoHotkey and scripts: as links such as `open lyleclip://pause` on macOS, as options such as `LyleClip.exe --pause` on Windows.
- English and Simplified Chinese interface.

## Install

### macOS

Requires macOS 14 (Sonoma) or later, on Apple Silicon or Intel. LyleClip lives in the menu bar.

1. Download `LyleClip-<version>.zip` from the [latest release](https://github.com/lyleway/lyleclip/releases/latest), unzip it and move `LyleClip.app` to `/Applications`.
2. Open it. The app is not notarized, so macOS blocks the first launch: click **Done**, open **System Settings → Privacy & Security**, scroll to **Security**, click **Open Anyway** and confirm with your password or Touch ID. Repeat for each new version.

To let LyleClip paste for you, grant Accessibility access under Settings → General → *Grant Access…*. Without it, choosing an item only copies it and you press ⌘V yourself.

### Windows

Requires Windows 10 (version 2004) or later, on x64 or ARM64. LyleClip lives in the notification area.

1. Download `LyleClip-<version>-win-x64.zip` (or `win-arm64`) from the [Windows releases](https://github.com/lyleway/lyleclip/releases?q=windows-v), unzip it anywhere and run `LyleClip.exe`. There is no installer and nothing else to install.
2. The program is not code-signed, so Windows SmartScreen may warn on the first launch: click **More info**, then **Run anyway**.

No permissions are needed. In apps running as administrator, Windows blocks the automatic paste: the item is still copied, so press Ctrl+V yourself.

## Quick start

1. Copy as usual.
2. Press **⇧⌘V** (**Win+Alt+V** on Windows) or click the menu bar or tray icon to open the panel.
3. Pick an item with the arrow keys or the mouse, then press **Enter** or double-click to paste it.

**Space** previews an item and **Shift+Enter** pastes it as plain text. All shortcuts, including the ones you can change, are listed under Settings → Shortcuts.

## Privacy

- Your history stays on your computer, in `~/Library/Application Support/LyleClip` (macOS) or `%LOCALAPPDATA%\LyleClip` (Windows).
- No analytics, telemetry, crash reporting, update checks or sync. The app contains no networking code.

## Contributing

Bug reports, ideas and pull requests are welcome; read [CONTRIBUTING.md](CONTRIBUTING.md) first. Report security issues privately as described in [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE) © 2026 Lyle Way
