#!/bin/zsh
# 重新生成 Resources/AppIcon.icns。图标的版式只在 make-icon.swift 里定义:
# 修改后运行本脚本,再把生成的 icns 一并提交。
set -euo pipefail
ROOT="${0:A:h:h}"
source "$ROOT/scripts/toolchain.sh"

WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT

swiftc "${SWIFT_FLAGS[@]}" -O "$ROOT/scripts/make-icon.swift" -o "$WORK/make-icon"
"$WORK/make-icon" "$WORK/AppIcon.iconset"
iconutil -c icns "$WORK/AppIcon.iconset" -o "$ROOT/Resources/AppIcon.icns"
echo "$ROOT/Resources/AppIcon.icns"
