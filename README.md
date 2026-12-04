# LyleClip

[![CI](https://github.com/lyleway/lyleclip/actions/workflows/ci.yml/badge.svg)](https://github.com/lyleway/lyleclip/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![macOS 14+](https://img.shields.io/badge/macOS-14%2B-lightgrey.svg)](#install)

English | [简体中文](README.zh-CN.md)

A native clipboard manager for macOS. Everything you copy is kept in a local database, one shortcut away.

LyleClip is written in Swift with SwiftUI and AppKit. It depends on nothing but system frameworks and contains no networking code.

<p align="center">
  <img src="docs/images/panel-cards-light.png" width="260" alt="The LyleClip panel with card layout, light appearance">
  <img src="docs/images/panel-grid-dark.png" width="260" alt="The LyleClip panel with grid layout, dark appearance">
</p>

## Features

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

LyleClip runs on macOS 14 (Sonoma) or later, on Apple Silicon and Intel Macs. It lives in the menu bar; turn on **Launch at Login** in Settings if you like.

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

## Development

There is no Xcode project or Swift package; plain `swiftc` does the work.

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

Bug reports and pull requests are welcome. Please read [CONTRIBUTING.md](CONTRIBUTING.md) before sending one, and report security issues privately as described in [SECURITY.md](SECURITY.md).

Releases are built by GitHub Actions. Raise `CFBundleShortVersionString` and `CFBundleVersion` in `Resources/Info.plist`, commit, then push a tag such as `v1.2.0`. The workflow tests both architectures, builds the universal app, verifies the zip, launches both slices, attests its provenance and publishes the release.

## Status

LyleClip is young. Releases are ad-hoc signed rather than notarized, because notarization needs a paid Apple Developer Program membership; that is why macOS asks you to confirm the first launch (see [Download](#download)). The app is not sandboxed.

## Affiliation

LyleClip began as a learning project and takes design inspiration from PasteNow. It is an independent project and is not affiliated with or endorsed by PasteNow or Maccy. All product names are trademarks of their respective owners. The importers read PasteNow's and Maccy's history from a temporary copy; the original data is never modified.

## License

[MIT](LICENSE) © 2026 Lyle Way
