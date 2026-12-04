# Security Policy

## Supported versions

Security fixes are released for the [latest version](https://github.com/lyleway/lyleclip/releases/latest) only.

## Reporting a vulnerability

Please report vulnerabilities **privately**, not in a public issue or pull request:

1. Open the [Report a vulnerability](https://github.com/lyleway/lyleclip/security/advisories/new) form (Security tab → Report a vulnerability).
2. Describe the problem, the LyleClip and macOS versions, and the steps to reproduce it. A proof of concept helps.

You can expect an acknowledgement within 7 days. The fix and the advisory are published together, and you are credited unless you prefer otherwise.

## What counts as a vulnerability

LyleClip keeps everything you copy, so these matter most:

- Code execution or a crash triggered by crafted clipboard content, a `.lyleclip` backup, or another app's history database during import.
- Clipboard content leaving the Mac. The app has no networking code, so any network access is a bug.
- Content that should be skipped (password managers, concealed or transient items, your own exclusion rules) being recorded anyway.
- The Accessibility permission being used for anything beyond sending ⌘V to paste.

## Out of scope

- Anything that needs the attacker to already run as your macOS user. The history is stored unencrypted in `~/Library/Application Support/LyleClip` (or in `LYLECLIP_DATA_DIR`), as the [README](README.md#privacy) describes.
- The first-launch warning from Gatekeeper. Releases are ad-hoc signed and not notarized, see [Download](README.md#download).
