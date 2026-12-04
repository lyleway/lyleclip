# LyleClip

[![CI](https://github.com/lyleway/lyleclip/actions/workflows/ci.yml/badge.svg)](https://github.com/lyleway/lyleclip/actions/workflows/ci.yml)
[![Windows CI](https://github.com/lyleway/lyleclip/actions/workflows/windows.yml/badge.svg)](https://github.com/lyleway/lyleclip/actions/workflows/windows.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![macOS 14+](https://img.shields.io/badge/macOS-14%2B-lightgrey.svg)](#install)
[![Windows 10+](https://img.shields.io/badge/Windows-10%2B-blue.svg)](#windows)

English | [简体中文](README.zh-CN.md)

A native clipboard manager for macOS and Windows. Everything you copy is kept in a local database, one shortcut away.

<p align="center">
  <img src="docs/images/panel-cards-light.png" width="260" alt="The LyleClip panel with card layout, light appearance">
  <img src="docs/images/panel-grid-dark.png" width="260" alt="The LyleClip panel with grid layout, dark appearance">
</p>

## Features

- **Clipboard history.** Text (rich text keeps its formatting), links, code, colors, images and files. Copying the same thing again moves it to the top instead of adding a duplicate.
- **A panel on the edge of your screen.** Open it with a global shortcut (⇧⌘V on macOS, Win+Alt+V on Windows) or from the menu bar or tray icon. Show items as cards, compact rows or a grid.
- **Search** across text, titles and the text found inside images (recognized on-device).
- **Lists and smart lists.** Collect clips by hand, or let rules fill a list: creation date, source app, content type, text, file extension. Items in a list are never deleted automatically.
- **Paste your way.** Paste as plain text or with the original formatting, or select several items and paste them together, optionally as a dash, star or numbered list.
- **Preview and edit.** Press Space to preview, with syntax highlighting for code. Edit text, add titles, create text clips by hand, drag clips into other apps or onto a list.
- **Privacy rules.** Password managers and anything an app marks as concealed or transient are skipped by default. Add your own apps, clipboard types or text patterns (regular expressions); on macOS you can also ignore Universal Clipboard content.
- **Automation.** On macOS, `lyleclip://show`, `show-cursor`, `toggle`, `settings`, `viewer`, `pause` and `resume` work from Shortcuts, Alfred, Raycast or the terminal (`open lyleclip://pause`). On Windows, pass `--show`, `--show-cursor`, `--toggle`, `--settings`, `--viewer`, `--pause` or `--resume` to `LyleClip.exe` from a shortcut, AutoHotkey, Task Scheduler or a terminal.
- **Backup and import.** Export history, lists and images as a single `.lyleclip` file; a backup made on one system imports on the other. On macOS you can also import history from PasteNow or Maccy; the original data is never modified.
- English and Simplified Chinese interface.

## Install

### macOS

Requires macOS 14 (Sonoma) or later, on Apple Silicon or Intel. LyleClip lives in the menu bar.

1. Download `LyleClip-<version>.zip` from the [latest release](https://github.com/lyleway/lyleclip/releases/latest), unzip it and move `LyleClip.app` to `/Applications`.
2. Open it. The app is not notarized, so macOS blocks the first launch: click **Done**, open **System Settings → Privacy & Security**, scroll down to **Security**, click **Open Anyway** and confirm with your password or Touch ID. This is needed once for each version you download.

### Windows

Requires Windows 10 (version 2004) or later, on x64 or ARM64. LyleClip lives in the notification area.

1. Download `LyleClip-<version>-win-x64.zip` (or `win-arm64`) from the [Windows releases](https://github.com/lyleway/lyleclip/releases?q=windows-v), unzip it anywhere and run `LyleClip.exe`. There is no installer, and .NET does not have to be installed.
2. The program is not code-signed, so Windows SmartScreen may warn on the first launch: click **More info**, then **Run anyway**.

### Verify a download

To check that a download was built from this repository by its release workflow, run `gh attestation verify <zip> --repo lyleway/lyleclip`. Windows releases also list SHA-256 checksums in `SHA256SUMS.txt`.

### Permissions

- **macOS** needs Accessibility only for automatic pasting: LyleClip sends ⌘V to the app you were using. Without it, choosing an item still copies it and you paste with ⌘V yourself. Grant it from Settings → General → *Grant Access…*. macOS may also ask for permission when you import another app's history.
- **Windows** needs no permission: choosing an item copies it and sends Ctrl+V to the app you were using. Windows does not let a normal program type into an app that runs as administrator; there the item is still copied, and you press Ctrl+V yourself.

## Keyboard shortcuts

| Keys | Action |
| --- | --- |
| ⇧⌘V / ⌃⌘V | Show the panel / show it at the mouse cursor (both can be changed) |
| ↑ ↓ (and ← → in the grid) | Move the selection (⇧ extends it) |
| ↩ or double-click | Paste |
| ⇧↩ | Paste as plain text (or with original formatting) |
| ⌘1 – ⌘9 | Paste the Nth item |
| Space | Preview the selected item |
| ⌘F | Search |
| ⌃⇥ / ⌃⇧⇥ | Next / previous list |
| ⌘P | Keep the panel on top |
| ⌘L | Switch between cards, compact and grid |
| ⌘N | New text clip |
| ⌘⌫ / ⌘Z | Delete / undo delete |
| ⌘, | Settings |
| Esc | Clear selection and search, then close |

On Windows, **Win+Alt+V** shows the panel (Win+V belongs to Windows' own clipboard history); showing it at the mouse cursor has no shortcut until you assign one. In the panel, Ctrl stands in for ⌘ and ⌃, Enter for ↩ and Delete for ⌫. Shift+Click and Ctrl+Click also select several items, Ctrl+A selects all and Ctrl+C copies the selection.

Global shortcuts, including the optional ones for *Paste Latest as Plain Text* and *Pause or Resume Recording*, are set under Settings → Shortcuts.

## Privacy

- Your history stays on your computer, in `~/Library/Application Support/LyleClip` (macOS) or `%LOCALAPPDATA%\LyleClip` (Windows): a SQLite database and an `Images` folder, plus your settings and a log of errors on Windows. Set `LYLECLIP_DATA_DIR` to keep it somewhere else.
- Skipped by default: password managers and anything an app marks as concealed or transient ([nspasteboard.org](https://nspasteboard.org)) on macOS; 1Password, Bitwarden, KeePass, KeePassXC, Dashlane, NordPass and Enpass, and anything that marks its clipboard content with `ExcludeClipboardContentFromMonitorProcessing`, `Clipboard Viewer Ignore` or `CanIncludeInClipboardHistory = 0` on Windows.
- There is no analytics, telemetry, crash reporting, update check or sync. The sources contain no networking code, which you can check with `rg 'URLSession|NWConnection' Sources` (macOS) or `rg 'HttpClient|WebRequest|WebClient|Socket' windows/src` (Windows). The app hands a URL to the system only when you open a link you copied (on Windows `http`, `https`, `ftp`, `ftps` or `mailto`) or, on macOS, the Accessibility settings pane.
- Neither app is sandboxed.

## Contributing

Build and test instructions are in [CONTRIBUTING.md](CONTRIBUTING.md); read it before opening an issue or pull request. Report security issues privately as described in [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE) © 2026 Lyle Way
