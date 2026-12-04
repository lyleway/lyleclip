# Contributing to LyleClip

Thanks for your interest. Bug reports, ideas and pull requests are all welcome. Issues and pull requests can be written in English or Simplified Chinese.

## Principles

The [README](README.md) makes two promises that every change must keep:

- **Local-first.** No networking code, analytics, telemetry or sync. `rg 'URLSession|NWConnection' Sources` must stay empty.
- **No dependencies.** Only system frameworks, built with plain `swiftc`. There is no Xcode project or Swift package.

## Reporting bugs and requesting features

Use the [issue templates](https://github.com/lyleway/lyleclip/issues/new/choose) and search existing issues first. LyleClip stores what you copy, so never paste real clipboard contents, passwords or screenshots that show private data. Use made-up examples. Report vulnerabilities privately, as described in [SECURITY.md](SECURITY.md).

## Development setup

You need macOS 14 or later and a Swift toolchain: Xcode, or the Command Line Tools (`xcode-select --install`). The project is built and tested with Swift 6.2 and 6.3.

```sh
git clone https://github.com/lyleway/lyleclip.git
cd lyleclip
scripts/build.sh   # debug build at build/LyleClip.app
scripts/test.sh    # all tests; add --filter <name> to run a subset
```

The [README](README.md#development) lists the other scripts and the layout of `Sources`.

## Pull requests

1. For anything bigger than a small fix, open an issue first so we can agree on the approach.
2. Keep each pull request focused on one change.
3. Add or update tests for changed behavior and run `scripts/test.sh` before sending it. CI runs the same script.
4. For UI changes, include screenshots in light and dark appearance. `scripts/test.sh` writes UI snapshots to `build/snapshots`.
5. Interface text is English in the code. Every string also needs a Simplified Chinese translation in `Resources/zh-Hans.lproj/Localizable.strings`, and `LocalizationTests` fails without it. Use `Text(verbatim:)` for technical text that must not be translated.
6. Write commit messages with a short, imperative subject line, for example `Give the polling waits in the tests a generous timeout`.

By contributing, you agree that your contribution is licensed under the [MIT License](LICENSE).
