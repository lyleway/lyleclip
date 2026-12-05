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
- **Automation.** Seven commands (`show`, `show-cursor`, `toggle`, `settings`, `viewer`, `pause`, `resume`) can be triggered from outside: on macOS with a URL such as `open lyleclip://pause` (also from Shortcuts, Alfred or Raycast), on Windows with an argument such as `LyleClip.exe --pause` (from a shortcut, AutoHotkey or Task Scheduler).
- **Backup and import.** Export history, lists and images as a single `.lyleclip` file; a backup made on one system imports on the other. On macOS you can also import history from PasteNow or Maccy; the original data is never modified.
- English and Simplified Chinese interface.

## Install

### macOS

Requires macOS 14 (Sonoma) or later, on Apple Silicon or Intel. LyleClip lives in the menu bar.

1. Download `LyleClip-<version>.zip` from the [latest release](https://github.com/lyleway/lyleclip/releases/latest), unzip it and move `LyleClip.app` to `/Applications`.
2. Open it. The app is not notarized, so macOS blocks the first launch: click **Done**, open **System Settings → Privacy & Security**, scroll to **Security**, click **Open Anyway** and confirm with your password or Touch ID. Repeat for each new version.

Accessibility access is optional: it lets LyleClip paste for you by sending ⌘V to the app you were using. Without it, choosing an item only copies it and you press ⌘V yourself. Grant it under Settings → General → *Grant Access…*. macOS may also ask for access when you import another app's history.

### Windows

Requires Windows 10 (version 2004) or later, on x64 or ARM64. LyleClip lives in the notification area.

1. Download `LyleClip-<version>-win-x64.zip` (or `win-arm64`) from the [Windows releases](https://github.com/lyleway/lyleclip/releases?q=windows-v), unzip it anywhere and run `LyleClip.exe`. There is no installer, and .NET is not required.
2. The program is not code-signed, so Windows SmartScreen may warn on the first launch: click **More info**, then **Run anyway**.

No permissions are needed: LyleClip pastes by sending Ctrl+V to the app you were using. Windows blocks this for apps running as administrator; there the item is still copied and you press Ctrl+V yourself.

### Verify a download

`gh attestation verify <zip> --repo lyleway/lyleclip` checks that a download was built from this repository by its release workflow. Windows releases also list SHA-256 checksums in `SHA256SUMS.txt`.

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

On Windows, **Win+Alt+V** shows the panel (Win+V belongs to Windows' own clipboard history); showing it at the mouse cursor has no shortcut until you assign one. In the panel, Ctrl replaces ⌘ and ⌃, Enter replaces ↩ and Delete replaces ⌫. Shift+Click and Ctrl+Click select several items, Ctrl+A selects all and Ctrl+C copies the selection.

Global shortcuts, including the optional *Paste Latest as Plain Text* and *Pause or Resume Recording*, are set under Settings → Shortcuts.

## Privacy

- Your history stays on your computer, in `~/Library/Application Support/LyleClip` (macOS) or `%LOCALAPPDATA%\LyleClip` (Windows). Set `LYLECLIP_DATA_DIR` to keep it elsewhere.
- Skipped by default: on macOS, password managers and anything an app marks as concealed or transient ([nspasteboard.org](https://nspasteboard.org)); on Windows, 1Password, Bitwarden, KeePass, KeePassXC, Dashlane, NordPass and Enpass, and anything an app marks as confidential or excluded from clipboard history.
- No analytics, telemetry, crash reporting, update check or sync. The sources contain no networking code; check with `rg 'URLSession|NWConnection' Sources` (macOS) or `rg 'HttpClient|WebRequest|WebClient|Socket' windows/src` (Windows).
- Neither app is sandboxed.

## Contributing

Build and test instructions are in [CONTRIBUTING.md](CONTRIBUTING.md); read it before opening an issue or pull request. Report security issues privately as described in [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE) © 2026 Lyle Way
