# Security Policy

## Supported versions

Security fixes are released for the [latest macOS version](https://github.com/lyleway/lyleclip/releases/latest) and the latest [Windows version](https://github.com/lyleway/lyleclip/releases?q=windows-v) only.

## Reporting a vulnerability

Please report vulnerabilities **privately**, not in a public issue or pull request:

1. Open the [Report a vulnerability](https://github.com/lyleway/lyleclip/security/advisories/new) form (Security tab → Report a vulnerability).
2. Describe the problem, the LyleClip version, whether it is macOS or Windows and its version, and the steps to reproduce it. A proof of concept helps.

You can expect an acknowledgement within 7 days. The fix and the advisory are published together, and you are credited unless you prefer otherwise.

## What counts as a vulnerability

LyleClip keeps everything you copy, so these matter most:

- Code execution or a crash triggered by crafted clipboard content, a `.lyleclip` backup, or another app's history database during import.
- Clipboard content leaving the computer. The app has no networking code, so any network access is a bug; check with `rg 'URLSession|NWConnection' Sources` (macOS) or `rg 'HttpClient|WebRequest|WebClient|Socket' windows/src` (Windows).
- Content that should be skipped (password managers, concealed or transient items, your own exclusion rules) being recorded anyway.
- The Accessibility permission being used for anything beyond sending ⌘V to paste, or the Windows app sending any input beyond Ctrl+V (and releasing the modifier keys of your own shortcut).

## Out of scope

- Anything that needs the attacker to already run as your macOS or Windows user. Neither app is sandboxed, and the history is stored unencrypted in `~/Library/Application Support/LyleClip` on macOS and in `%LOCALAPPDATA%\LyleClip` on Windows (or in the folder named by the `LYLECLIP_DATA_DIR` environment variable).
- The first-launch warning from Gatekeeper or Windows SmartScreen. macOS releases are ad-hoc signed and not notarized, see [macOS](README.md#macos); Windows releases are not code-signed, see [Windows](README.md#windows).
