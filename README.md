# LyleClip

[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![macOS 14+](https://img.shields.io/badge/macOS-14%2B-lightgrey.svg)](#install)
[![Windows 10+](https://img.shields.io/badge/Windows-10%2B-blue.svg)](#windows)

English | [简体中文](README.zh-CN.md)

A native clipboard manager for macOS and Windows. Everything you copy is saved on your computer, one shortcut away.

<p align="center">
  <img src="docs/images/panel-cards-light.png" width="26%" alt="The LyleClip panel with card layout, light appearance">
  <img src="docs/images/panel-grid-dark.png" width="26%" alt="The LyleClip panel with grid layout, dark appearance">
  <img src="docs/images/settings-general-light.png" width="41%" alt="The LyleClip settings window, General tab, light appearance">
</p>

## Features

- **Clipboard history.** Text (rich text keeps its formatting), links, code, colors, images and files.
- **A panel on the edge of your screen.** Show items as cards, compact rows or a grid. On macOS, the filter button at the bottom (or ⌥⇥) narrows the panel to one type.
- **Search** text, titles and the text inside images (recognized on your computer). On macOS this includes QR codes and barcodes: search for what they say, copy it, or open the link.
- **Lists and smart lists.** Collect clips by hand, or let smart lists fill themselves by date, app, type, text or file extension. Items in a list are never deleted automatically.
- **Paste your way.** As plain text or with formatting, or select several items and paste them together, even as a bulleted or numbered list.
- **Preview and edit.** Press Space to preview (code is highlighted). Edit text, add titles, write your own clips, or drag clips into other apps or lists.
- **Privacy rules.** Password managers and anything an app marks as private are skipped by default. Add your own apps or text patterns to skip.
- **Backup and import.** Export your history, lists and images to one file and import it on another computer, Mac or Windows. On macOS you can also import from PasteNow or Maccy; the original data is never modified.
- **Automation.** Seven commands (`show`, `show-cursor`, `toggle`, `settings`, `viewer`, `pause`, `resume`) work from Shortcuts, Alfred, Raycast, AutoHotkey and scripts; Settings → Shortcuts shows how.
- **Command line (macOS).** `lyleclip search`, `get`, `add` and `copy` read and write your history from Terminal and scripts, with `--json` for programs. Install it with one click in Settings → Shortcuts.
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

On Windows 11, Smart App Control may block unsigned programs outright, and Windows offers no exception for a single app. If it blocks LyleClip, turn it off under **Windows Security → App & browser control → Smart App Control settings**.

### Updating

LyleClip never updates itself, but it tells you when a newer version is out: a dot appears on the menu bar icon (on Windows, the tray icon's tooltip mentions it), and the first item of the icon's right-click menu becomes **Version X Is Available…**, which opens the release page. Quit LyleClip and install the new version the same way as the first time. Your history and settings are kept. Settings → About also has a **Check for Updates** button.

## Quick start

1. Copy as usual.
2. Press **⇧⌘V** (**Win+Alt+V** on Windows) or click the menu bar or tray icon to open the panel.
3. Pick an item with the arrow keys or the mouse, then press **Enter** or double-click to paste it.

**Space** previews an item (while searching, use **⇧Space**) and **Shift+Enter** pastes it as plain text. All shortcuts, including the ones you can change, are listed under Settings → Shortcuts.

## Command line (macOS)

Settings → Shortcuts → *Command Line Tool* → **Install** adds a `lyleclip` command to `~/.local/bin`. It needs no password and changes nothing else. If Terminal can't find it, add that folder to your `PATH`.

```sh
lyleclip search invoice --type image --since 7d   # newest first
lyleclip get --latest | pbcopy                    # a clip's content, exactly as saved
echo "a note" | lyleclip add                      # save text (or: lyleclip add "a note")
lyleclip copy 42                                  # put a clip on the clipboard
```

- `--type` takes `text`, `link`, `code`, `color`, `image` or `file`. `--since` takes `30m`, `12h`, `7d` or `2w`. `-n` / `--limit` sets how many clips to list (default 20).
- `get` prints an image's file path; with `--json` it also gives the text recognized in the image.
- `add` saves text the way the app does: the same text is never stored twice, it only moves to the top, and your history limits apply.
- `--json` prints one JSON object. A clip has `id`, `kind` and `date` (ISO 8601, UTC) and, when it has them, `title`, `source` and `imagePath`. `search` prints `{"total": every match, "items": [...]}` with a `preview` of up to 200 characters per clip; `get` gives the full `content` instead (`recognizedText` for images). Fields are never renamed or removed. Errors become JSON on standard error.
- Exit codes: 0 success, 1 failure, 2 wrong usage or unusable input, 3 not found, 4 history unavailable.

Open LyleClip once first so the history exists; after that the command works whether or not the app is running. It reads the same history as the app, so any program you run it from can read everything you have copied. Use it with tools you trust. `lyleclip --help` lists everything.

## Privacy

Your history stays on your computer. There is no analytics, telemetry, crash reporting or sync.

Once a day, LyleClip asks GitHub whether a newer version exists (a check that fails is retried an hour later). It is the only network request the app makes and the only networking code in it. Nothing about you or your clipboard is sent; like any website you visit, GitHub sees your IP address and the app's name and version (`LyleClip/<version>`). To turn it off, clear **Check for Updates Automatically** in Settings → About.

## Contributing

To build from source or contribute, see [CONTRIBUTING.md](CONTRIBUTING.md). Report vulnerabilities privately through [GitHub's security advisories](https://github.com/lyleway/lyleclip/security/advisories/new).

## Community support

Share how you use LyleClip, report problems and make suggestions on [LINUX DO](https://linux.do/).

## License

[MIT](LICENSE) © 2026 Lyle Way
