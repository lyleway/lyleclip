# Contributing to LyleClip

Thanks for your interest. Bug reports, ideas and pull requests are all welcome. Issues and pull requests can be written in English or Simplified Chinese.

## Principles

Two rules every change must keep:

- **Local-first.** No analytics, telemetry or sync, and no networking code except the daily update check, which lives in one file per platform: `Sources/Platform/UpdateChecker.swift` (macOS) and `windows/src/LyleClip.Core/Updates/UpdateChecker.cs` (Windows). `NetworkAccessTests` fails if networking code appears anywhere else.
- **No dependencies.** macOS: only system frameworks, built with plain `swiftc`; there is no Xcode project or Swift package. Windows: only .NET and the Windows APIs, plus the SQLite engine the app already bundles.

## Reporting bugs and requesting features

Use the [issue templates](https://github.com/lyleway/lyleclip/issues/new/choose) and search existing issues first. LyleClip stores what you copy, so never paste real clipboard contents, passwords or screenshots that show private data. Use made-up examples. Report vulnerabilities privately through [GitHub's security advisories](https://github.com/lyleway/lyleclip/security/advisories/new).

## Development setup

**macOS** needs macOS 14 or later and a Swift toolchain: Xcode, or the Command Line Tools (`xcode-select --install`). The project is built and tested with Swift 6.2 and 6.3.

```sh
git clone https://github.com/lyleway/lyleclip.git
cd lyleclip
scripts/build.sh   # debug build at build/LyleClip.app
scripts/test.sh    # all tests; add --filter <name> to run a subset
```

**Windows** needs the .NET SDK named in [`windows/global.json`](windows/global.json). The UI tests open real windows, so they need a Windows desktop; on macOS the solution still builds and the `LyleClip.Core` and `LyleClip.Presentation` tests run, but the UI tests cannot.

```powershell
git clone https://github.com/lyleway/lyleclip.git
cd lyleclip\windows
dotnet build LyleClip.slnx
dotnet run --project src\LyleClip.App   # start the app
dotnet test --solution LyleClip.slnx --max-parallel-test-modules 1   # all tests
```

| Command | What it does |
| --- | --- |
| `scripts/build.sh` | Debug build of `build/LyleClip.app` (`CONFIG=release` for an optimized one, `ARCHS="arm64 x86_64"` for a universal one) |
| `scripts/test.sh` | Compiles the sources together with the tests and runs them with Swift Testing. Pass `--filter <name>` to run a subset; UI snapshots are written to `build/snapshots`. `ARCH=x86_64` tests the Intel build under Rosetta |
| `scripts/package.sh` | Zips `build/LyleClip.app` into `build/LyleClip-<version>.zip` and checks the unzipped copy the way a download gets opened |
| `scripts/smoke.sh` | Launches each architecture of `build/LyleClip.app` once with a throwaway data directory, checks that it starts and stays up, and runs `scripts/smoke-cli.sh` against it |
| `scripts/smoke-cli.sh` | Runs one architecture of the app as `lyleclip` (a symlink) against a data directory: adds, reads, searches and checks the exit codes. The app may be running at the same time |
| `scripts/make-icon.sh` | Regenerates `Resources/AppIcon.icns` |

| Directory | Contents |
| --- | --- |
| `Sources/Core` | Models, SQLite storage, classification, smart-list rules, backup and import. No UI |
| `Sources/Platform` | macOS integration: pasteboard, global shortcuts, Accessibility, text recognition |
| `Sources/UI` | SwiftUI and AppKit views and their view models |
| `Sources/App` | Application delegate, windows and the menu bar item that wire everything together |
| `Tests` | Swift Testing suites, including offscreen UI snapshots |

On Windows, `windows/src` holds `LyleClip.Core` (models, SQLite storage, rules, backup; no UI), `LyleClip.Presentation` (view models and texts, independent of any UI framework), `LyleClip.Platform` (clipboard, global shortcuts, paste injection, text recognition) and `LyleClip.App` (WPF windows and the tray icon); `windows/tests` holds the test projects.

## Pull requests

1. For anything bigger than a small fix, open an issue first so we can agree on the approach.
2. Keep each pull request focused on one change.
3. Add or update tests for changed behavior and run `scripts/test.sh` (macOS) or the `dotnet test` command above (Windows) before sending it. CI runs the same checks.
4. For UI changes, include screenshots in light and dark appearance. `scripts/test.sh` writes UI snapshots to `build/snapshots`; the Windows UI tests write them to the `shots` folder next to the test assembly, or to the folder in `LYLECLIP_SHOTS`.
5. Interface text is English in the code. Every string also needs a Simplified Chinese translation: on macOS in `Resources/zh-Hans.lproj/Localizable.strings` (`LocalizationTests` fails without it), on Windows in `Strings.zh-Hans.resx` next to `Strings.resx` in `windows/src/LyleClip.Presentation/Resources` (`LocalizationTests` fails without it). Use `Text(verbatim:)` on macOS for technical text that must not be translated.
6. Write commit messages with a short, imperative subject line, for example `Give the polling waits in the tests a generous timeout`.

By contributing, you agree that your contribution is licensed under the [MIT License](LICENSE).
