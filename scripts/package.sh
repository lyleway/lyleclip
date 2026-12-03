#!/bin/zsh
# 用法: scripts/package.sh
# 把 build/LyleClip.app 打成 build/LyleClip-<版本>.zip,并按用户拿到包之后的样子验证;成功时标准输出只有 zip 的路径。
# 先用 ARCHS="arm64 x86_64" CONFIG=release scripts/build.sh 构建通用应用。
#
# 没有 Developer ID 公证时,包内部的签名必须完整:资源没有被签名封存的包会被系统判为「已损坏」,
# 用户连「仍要打开」的入口都没有。所以验证的是解压出来的副本,而不是 build 目录里的原件;
# 并且用最朴素的 unzip 解压,保证不论用户用什么工具解压,得到的都是同一个有效的包。
set -euo pipefail
ROOT="${0:A:h:h}"
source "$ROOT/scripts/toolchain.sh"

APP="$BUILD_DIR/LyleClip.app"
INFO_PLIST="$APP/Contents/Info.plist"
VERSION=$(/usr/libexec/PlistBuddy -c 'Print :CFBundleShortVersionString' "$INFO_PLIST")
BUNDLE_ID=$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$INFO_PLIST")
ZIP="$BUILD_DIR/LyleClip-$VERSION.zip"

fail() {
  print -u2 "package.sh: $*"
  exit 1
}

# 用 ditto 而不是 zip:它保留可执行权限与符号链接。--norsrc 不把扩展属性存成 ._ 文件,
# 否则命令行 unzip 之类的工具会把它们原样解进包里,破坏签名封存。
rm -f "$ZIP"
ditto -c -k --keepParent --norsrc "$APP" "$ZIP"

CHECK_DIR=$(mktemp -d)
trap 'rm -rf "$CHECK_DIR"' EXIT
unzip -q "$ZIP" -d "$CHECK_DIR"
UNPACKED="$CHECK_DIR/LyleClip.app"

codesign --verify --deep --strict "$UNPACKED" || fail "解压后的签名无效,系统会把它当成已损坏的应用"

ARCHS_FOUND=" $(lipo -archs "$UNPACKED/Contents/MacOS/LyleClip") "
[[ "$ARCHS_FOUND" == *" arm64 "* && "$ARCHS_FOUND" == *" x86_64 "* ]] || fail "不是 arm64 + x86_64 通用应用:$ARCHS_FOUND"

# 辅助功能授权按指定要求匹配;只绑定 bundle id,用户升级后授权才不会失效
REQUIREMENT=$(codesign -d -r- "$UNPACKED" 2>&1)
grep -qxF "designated => identifier \"$BUNDLE_ID\"" <<< "$REQUIREMENT" \
  || fail "指定要求不是只绑定 bundle id,升级后辅助功能授权会失效"

print -r -- "$ZIP"
