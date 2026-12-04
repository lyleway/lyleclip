# LyleClip

[![CI](https://github.com/lyleway/lyleclip/actions/workflows/ci.yml/badge.svg)](https://github.com/lyleway/lyleclip/actions/workflows/ci.yml)
[![Windows CI](https://github.com/lyleway/lyleclip/actions/workflows/windows.yml/badge.svg)](https://github.com/lyleway/lyleclip/actions/workflows/windows.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![macOS 14+](https://img.shields.io/badge/macOS-14%2B-lightgrey.svg)](#install)
[![Windows 10+](https://img.shields.io/badge/Windows-10%2B-blue.svg)](#windows)

English | [简体中文](README.zh-CN.md)

A native clipboard manager for macOS and Windows. Everything you copy is kept in a local database, one shortcut away.

The macOS app is written in Swift with SwiftUI and AppKit and depends on nothing but system frameworks. The Windows app is written in C# with WPF on .NET and bundles one third-party component, the SQLite engine. Neither contains networking code.

<p align="center">
  <img src="docs/images/panel-cards-light.png" width="260" alt="The LyleClip panel with card layout, light appearance">
  <img src="docs/images/panel-grid-dark.png" width="260" alt="The LyleClip panel with grid layout, dark appearance">
</p>

## Features

The macOS and Windows apps share these features. The shortcuts and a few details below are the macOS ones; [Windows](#windows) lists how the Windows app differs.

- **Clipboard history.** Text (rich text keeps its formatting), links, code, colors, images and files, each shown in its own style. Copying the same thing again moves it to the top instead of adding a duplicate.
- **A panel on the edge of your screen.** Open it with a global shortcut (⇧⌘V by default), or with ⌃⌘V at the mouse cursor, or from the menu bar. Show items as cards, compact rows or a grid.
- **Search** across text, titles and the text found inside images (recognized on-device with the Vision framework).
- **Lists and smart lists.** Collect clips by hand, or let rules fill a list: creation date, source app, content type, text, file extension. Items in a list are never deleted automatically.
- **Paste your way.** Double-click or press Return to paste. ⇧↩ pastes as plain text (or with the original formatting, if plain text is your default). ⌘1 – ⌘9 paste the Nth item. Select several items to paste them together, optionally as a dash, star or numbered list.
- **Preview and edit.** Press Space to preview, with syntax highlighting for code. Edit text, add titles, create text clips by hand, drag clips into other apps or onto a list.
- **Privacy rules.** Password managers, and anything an app marks as concealed or transient ([nspasteboard.org](https://nspasteboard.org)), are skipped by default. Add your own apps, pasteboard types or text patterns (regular expressions), or ignore Universal Clipboard content.
- **Automation.** `lyleclip://show`, `show-cursor`, `toggle`, `settings`, `viewer`, `pause` and `resume` work from Shortcuts, Alfred, Raycast or the terminal (`open lyleclip://pause`).
- **Backup and import.** Export history, lists and images as a single `.lyleclip` file. Import history from PasteNow or Maccy.
- English and Simplified Chinese interface.

## Install

These instructions are for macOS; for Windows see [Windows](#windows). LyleClip runs on macOS 14 (Sonoma) or later, on Apple Silicon and Intel Macs. It lives in the menu bar; turn on **Launch at Login** in Settings if you like.

### Download

1. Download `LyleClip-<version>.zip` from the [latest release](https://github.com/lyleway/lyleclip/releases/latest), unzip it and move `LyleClip.app` to `/Applications`.
2. Open it. The app is not notarized (see [Status](#status)), so macOS blocks the first launch: click **Done**, open **System Settings → Privacy & Security**, scroll down to **Security**, click **Open Anyway** and confirm with your password or Touch ID. This is needed once for each version you download.

To check that a download was built from this repository by its release workflow, run `gh attestation verify LyleClip-<version>.zip --repo lyleway/lyleclip`.

### Build from source

Building needs only a Swift toolchain: Xcode, or the Command Line Tools (`xcode-select --install`). It is built and tested with Swift 6.2 and 6.3. An app you build yourself is not quarantined, so macOS does not block it.

```sh
git clone https://github.com/lyleway/lyleclip.git
cd lyleclip
CONFIG=release scripts/build.sh   # prints the path of build/LyleClip.app
open build/LyleClip.app
```

### Permissions

**Accessibility** is needed only for automatic pasting: LyleClip sends ⌘V to the app you were using. Without it, choosing an item still copies it and you paste with ⌘V yourself. Grant it from Settings → General → *Grant Access…*. The app is signed with a requirement tied to its bundle identifier, so the grant survives updates and rebuilds.

macOS may also ask for permission when you import another app's history.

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

Optional global shortcuts for *Paste Latest as Plain Text* and *Pause or Resume Recording* can be set under Settings → Shortcuts.

## Privacy

- Your history stays on your Mac, in `~/Library/Application Support/LyleClip`: a SQLite database and an `Images` folder. Set `LYLECLIP_DATA_DIR` to keep it somewhere else.
- There is no analytics, telemetry, crash reporting, update check or sync. The sources contain no networking code, which you can check with `rg 'URLSession|NWConnection' Sources`. The app hands a URL to the system only when you open a link you copied, or the Accessibility settings pane.
- Text in images is recognized on-device with the system Vision framework.

## Windows

LyleClip for Windows is a native port written in C# with WPF on .NET 10; its sources are in [`windows/`](windows). It keeps history in the same SQLite format and reads and writes the same `.lyleclip` backups as the macOS app, so a backup made on one system imports on the other.

### Install on Windows

LyleClip runs on Windows 10 (version 2004) or later, on x64 and ARM64 PCs. It lives in the notification area; turn on **Start with Windows** in Settings if you like.

1. Download `LyleClip-<version>-win-x64.zip` (or `win-arm64`) from the [Windows releases](https://github.com/lyleway/lyleclip/releases?q=windows-v), unzip it anywhere and run `LyleClip.exe`. Everything it needs is in the zip: there is no installer, and .NET does not have to be installed.
2. The program is not code-signed (see [Status](#status)), so Windows SmartScreen may warn on the first launch: click **More info**, then **Run anyway**.

To check that a download was built from this repository by its release workflow, run `gh attestation verify LyleClip-<version>-win-x64.zip --repo lyleway/lyleclip`. Each release also lists SHA-256 checksums in `SHA256SUMS.txt`.

### Using it on Windows

Press **Win+Alt+V** to open the panel, or **Ctrl+Win+Alt+V** to open it at the mouse cursor; both can be changed under Settings → Shortcuts (Win+V belongs to Windows' own clipboard history). Clicking the tray icon opens the panel too. Optional global shortcuts for *Paste Latest as Plain Text* and *Pause or Resume Recording* are in the same place.

Choosing an item copies it, returns to the app you were using and sends Ctrl+V. No permission is needed, but Windows does not let a normal program type into an app that runs as administrator: the item is still copied, and you press Ctrl+V yourself.

| Keys | Action |
| --- | --- |
| Click / double-click | Select an item / paste it |
| Shift+Click / Ctrl+Click | Select several items |
| Up / Down (and Left / Right in the grid) | Move the selection (Shift extends it) |
| Ctrl+A | Select all items |
| Enter | Paste the selected items |
| Shift+Enter | Paste as plain text (or with original formatting) |
| Ctrl+1 – Ctrl+9 | Paste the Nth item |
| Space | Preview the selected item |
| Ctrl+C | Copy the selected items |
| Ctrl+F | Search |
| Ctrl+Tab / Ctrl+Shift+Tab | Next / previous list |
| Ctrl+P | Pin or unpin the panel |
| Ctrl+L | Switch between cards, compact and grid |
| Ctrl+N | New text clip |
| Ctrl+Delete / Ctrl+Z | Delete / undo delete |
| Ctrl+, | Settings |
| Esc | Clear selection and search, then close |

For automation, pass a command to `LyleClip.exe`: `--show`, `--show-cursor`, `--toggle`, `--settings`, `--viewer`, `--pause` or `--resume`. It is handed to the running instance, so it works from a shortcut, AutoHotkey, Task Scheduler or a terminal.

### Privacy on Windows

- Your history stays on your PC, in `%LOCALAPPDATA%\LyleClip`: a SQLite database, an `Images` folder, your settings and a log of errors. Set `LYLECLIP_DATA_DIR` to keep it somewhere else.
- Password managers (1Password, Bitwarden, KeePass, KeePassXC, Dashlane, NordPass, Enpass) and anything that marks its clipboard content with `ExcludeClipboardContentFromMonitorProcessing`, `Clipboard Viewer Ignore` or `CanIncludeInClipboardHistory = 0` are skipped by default. Add your own apps, clipboard formats or text patterns (regular expressions) in Settings.
- There is no analytics, telemetry, crash reporting, update check or sync. The sources contain no networking code, which you can check with `rg 'HttpClient|WebRequest|WebClient|Socket' windows/src`. The app hands a link to Windows only when you open one you copied (`http`, `https`, `ftp`, `ftps` or `mailto`).
- Text in images is recognized on-device with the Windows OCR engine, in the languages installed under Settings → Time & language.

### How Windows differs from macOS

- There is no importer for PasteNow or Maccy, which are macOS apps. Import a `.lyleclip` backup instead; it can come from the macOS app.
- Automation uses command-line arguments instead of `lyleclip://` URLs.
- *Show in File Explorer* selects the first file of an item that holds several.
- *Ignore Universal Clipboard* does not exist.
- The interface follows the system's light or dark appearance and is available in English and Simplified Chinese.

### Build and test on Windows

Building needs the .NET SDK pinned in [`windows/global.json`](windows/global.json).

```powershell
git clone https://github.com/lyleway/lyleclip.git
cd lyleclip\windows
dotnet build LyleClip.slnx
dotnet run --project src\LyleClip.App
dotnet test --solution LyleClip.slnx --max-parallel-test-modules 1
```

The tests include windows that are shown, clicked and typed into; they need an interactive desktop. The solution also builds on macOS and Linux (the Windows-only projects compile, but the interface tests cannot run there).

## Development

There is no Xcode project or Swift package; plain `swiftc` does the work. This section covers the macOS app; the Windows app is built and tested with the .NET commands under [Windows](#build-and-test-on-windows).

| Command | What it does |
| --- | --- |
| `scripts/build.sh` | Debug build of `build/LyleClip.app` (`CONFIG=release` for an optimized one, `ARCHS="arm64 x86_64"` for a universal one) |
| `scripts/test.sh` | Compiles the sources together with the tests and runs them with Swift Testing. Pass `--filter <name>` to run a subset; UI snapshots are written to `build/snapshots`. `ARCH=x86_64` tests the Intel build under Rosetta |
| `scripts/package.sh` | Zips `build/LyleClip.app` into `build/LyleClip-<version>.zip` and checks the unzipped copy the way a download gets opened |
| `scripts/smoke.sh` | Launches each architecture of `build/LyleClip.app` once with a throwaway data directory and checks that it starts and stays up |
| `scripts/make-icon.sh` | Regenerates `Resources/AppIcon.icns` |

| Directory | Contents |
| --- | --- |
| `Sources/Core` | Models, SQLite storage, classification, smart-list rules, backup and import. No UI |
| `Sources/Platform` | macOS integration: pasteboard, global shortcuts, Accessibility, text recognition |
| `Sources/UI` | SwiftUI and AppKit views and their view models |
| `Sources/App` | Application delegate, windows and the menu bar item that wire everything together |
| `Tests` | Swift Testing suites, including offscreen UI snapshots |

Bug reports and pull requests are welcome. Please run `scripts/test.sh` before sending one.

Releases are built by GitHub Actions. Raise `CFBundleShortVersionString` and `CFBundleVersion` in `Resources/Info.plist`, commit, then push a tag such as `v1.2.0`. The workflow tests both architectures, builds the universal app, verifies the zip, launches both slices, attests its provenance and publishes the release.

The Windows sources are laid out the same way. `windows/src` holds `LyleClip.Core` (models, SQLite storage, rules, backup; no UI), `LyleClip.Presentation` (view models and texts, independent of any UI framework), `LyleClip.Platform` (clipboard, global shortcuts, paste injection, text recognition) and `LyleClip.App` (WPF windows and the tray icon); `windows/tests` holds the test projects. Windows releases have their own tags: set `<Version>` in `windows/Directory.Build.props`, commit, then push a tag such as `windows-v0.1.0`, which must match it. The *Release (Windows)* workflow tests, builds the x64 and ARM64 packages, launches both, attests their provenance and publishes the release. Versions below 1.0 are marked as pre-releases, and a Windows release never becomes the "latest" release that the macOS download link points to.

## Status

LyleClip is young. Releases are ad-hoc signed rather than notarized, because notarization needs a paid Apple Developer Program membership; that is why macOS asks you to confirm the first launch (see [Download](#download)). The app is not sandboxed.

The Windows app is newer still and has had little use on real machines. Its releases are not code-signed, because that needs a paid certificate; that is why SmartScreen may ask you to confirm the first launch (see [Install on Windows](#install-on-windows)).

## Affiliation

LyleClip began as a learning project and takes design inspiration from PasteNow. It is an independent project and is not affiliated with or endorsed by PasteNow or Maccy. All product names are trademarks of their respective owners. The importers read PasteNow's and Maccy's history from a temporary copy; the original data is never modified.

## License

[MIT](LICENSE) © 2026 Lyle Way
