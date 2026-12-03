#!/bin/zsh
# 用法: scripts/build.sh            调试构建(-Onone,编译快)
#       CONFIG=release scripts/build.sh   发布构建(-O,整模块优化)
set -euo pipefail
ROOT="${0:A:h:h}"
source "$ROOT/scripts/toolchain.sh"

APP="$BUILD_DIR/LyleClip.app"
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"

OPTIMIZATION=(-Onone)
[[ "${CONFIG:-debug}" == release ]] && OPTIMIZATION=(-O -wmo)

swiftc "${SWIFT_FLAGS[@]}" "${OPTIMIZATION[@]}" -parse-as-library -module-name LyleClip \
  "$ROOT"/Sources/**/*.swift -lsqlite3 -o "$APP/Contents/MacOS/LyleClip"

cp "$ROOT/Resources/Info.plist" "$APP/Contents/Info.plist"
cp -R "$ROOT"/Resources/*.lproj "$ROOT/Resources/AppIcon.icns" "$APP/Contents/Resources/"
# 辅助功能授权按 designated requirement 匹配。ad-hoc 签名默认的 requirement 是代码哈希,每次构建都变,
# 授权随之失效;显式声明为 bundle id 后,重新构建不必重新授权。对外发布应改用 Developer ID 签名。
BUNDLE_ID=$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$ROOT/Resources/Info.plist")
codesign --force --sign - --identifier "$BUNDLE_ID" -r="designated => identifier \"$BUNDLE_ID\"" "$APP"
echo "$APP"
