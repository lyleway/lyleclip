#!/bin/zsh
# 公共编译参数,由 build.sh / test.sh 通过 source 引用,调用方需先定义 ROOT。
#
# 为什么需要 VFS 覆盖:部分机器的 Command Line Tools 残留了一份旧版 module.modulemap,
# 与 bridging.modulemap 同时声明 SwiftBridging 模块,导致任何 import Foundation 的编译
# 在 "redefinition of module" 处失败。编译期用 VFS 把该文件映射为空文件即可绕开,
# 不需要 sudo,也不修改系统目录。

BUILD_DIR="$ROOT/build"
TOOLCHAIN_DIR="$BUILD_DIR/toolchain"
mkdir -p "$TOOLCHAIN_DIR"

SWIFT_FLAGS=(-swift-version 5)

# 正在使用的工具链的 usr 目录(Command Line Tools 或 Xcode 里的 xctoolchain),由 swiftc 的实际位置推出。
TOOLCHAIN_USR="${$(xcrun --find swiftc):h:h}"

STALE_MODULEMAP="$TOOLCHAIN_USR/include/swift/module.modulemap"
if [[ -f "$STALE_MODULEMAP" && -f "${STALE_MODULEMAP:h}/bridging.modulemap" ]]; then
  : > "$TOOLCHAIN_DIR/empty.modulemap"
  cat > "$TOOLCHAIN_DIR/overlay.json" <<JSON
{"version":0,"case-sensitive":"false","roots":[{"name":"$STALE_MODULEMAP","type":"file","external-contents":"$TOOLCHAIN_DIR/empty.modulemap"}]}
JSON
  SWIFT_FLAGS+=(-vfsoverlay "$TOOLCHAIN_DIR/overlay.json" -Xcc -ivfsoverlay -Xcc "$TOOLCHAIN_DIR/overlay.json")
fi

# 用法: swiftc_for_arch <arm64|x86_64> <swiftc 参数...>
# 最低系统版本与 Info.plist 的 LSMinimumSystemVersion 保持一致。
swiftc_for_arch() {
  local arch=$1
  shift
  swiftc -target "$arch-apple-macosx14.0" "${SWIFT_FLAGS[@]}" "$@"
}
