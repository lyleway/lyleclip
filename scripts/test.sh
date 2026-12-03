#!/bin/zsh
# 用法: scripts/test.sh [Swift Testing 参数,如 --filter ClassifierTests]
#       ARCH=x86_64 scripts/test.sh   在 Apple Silicon 上经 Rosetta 测试 Intel 架构(默认测本机架构)
# 不依赖 SwiftPM 和 Xcode 工程:直接用 swiftc 把 Core + Platform + UI + 面板窗口 + Tests 编成可执行文件运行。
# 面板窗口(FloatingPanel / PanelController)是 App 层里唯一不依赖应用装配的部分,
# 编进来才能用真实的窗口测试固定、失焦与粘贴时的键盘焦点交接。
set -euo pipefail
setopt null_glob
ROOT="${0:A:h:h}"
source "$ROOT/scripts/toolchain.sh"
ARCH="${ARCH:-$(uname -m)}"

# Swift Testing 的框架在 Command Line Tools 和 Xcode 里位置不同,逐个探测;宏插件固定在当前工具链的 usr 目录下。
DEVELOPER_ROOT="${DEVELOPER_DIR:-$(xcode-select -p)}"

# 打印第一个存在的路径;都不存在则返回 1。
first_existing() {
  local candidate
  for candidate in "$@"; do
    [[ -e "$candidate" ]] && { print -r -- "$candidate"; return 0 }
  done
  return 1
}

TESTING_FRAMEWORK=$(first_existing \
  "$DEVELOPER_ROOT/Library/Developer/Frameworks/Testing.framework" \
  "$DEVELOPER_ROOT/Platforms/MacOSX.platform/Developer/Library/Frameworks/Testing.framework") || {
  print -u2 "找不到 Testing.framework(开发者目录: $DEVELOPER_ROOT)。请安装 Xcode 16 或更新 Command Line Tools。"
  exit 1
}
TESTING_FRAMEWORKS="${TESTING_FRAMEWORK:h}"
TESTING_PLUGIN="$TOOLCHAIN_USR/lib/swift/host/plugins/testing"
[[ -d "$TESTING_PLUGIN" ]] || {
  print -u2 "找不到 Swift Testing 的宏插件: $TESTING_PLUGIN。请安装 Xcode 16 或更新 Command Line Tools。"
  exit 1
}
RUNNER="$BUILD_DIR/tests"

# -disable-cross-import-overlays:部分 Command Line Tools 的 _Testing_Foundation.framework 缺少 Modules 目录,
# 同时 import Foundation 与 Testing 会因找不到该覆盖模块而失败;它只提供附件辅助,测试用不到。
swiftc_for_arch "$ARCH" -Onone -parse-as-library -module-name LyleClipTests \
  -Xfrontend -disable-cross-import-overlays \
  -F "$TESTING_FRAMEWORKS" -plugin-path "$TESTING_PLUGIN" -framework Testing \
  -Xlinker -rpath -Xlinker "$TESTING_FRAMEWORKS" \
  "$ROOT"/Sources/Core/*.swift "$ROOT"/Sources/Platform/*.swift "$ROOT"/Sources/UI/*.swift \
  "$ROOT"/Sources/App/FloatingPanel.swift "$ROOT"/Sources/App/PanelController.swift "$ROOT"/Tests/*.swift \
  -lsqlite3 -o "$RUNNER"

SNAPSHOT_DIR="$BUILD_DIR/snapshots" arch "-$ARCH" "$RUNNER" "$@"
