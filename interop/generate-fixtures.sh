#!/bin/zsh
# 用法: interop/generate-fixtures.sh
# 用 macOS 版的真实实现重新生成互通夹具并写回 interop/:
#   content-vectors.json   内容分类、链接判定、身份哈希、颜色解析(输入保留,结果重新计算)
#   smart-list-rules.json  智能列表规则的 JSON 编码
#   macos-backup.lyleclip  macOS 版真实导出的备份
# 新增向量用例:把输入(text / content)追加进 content-vectors.json,其余字段随意填,再运行本脚本。
# windows-backup.lyleclip 由 Windows 版的测试生成,见 windows/tests/LyleClip.Core.Tests/InteropBackupTests.cs。
set -euo pipefail
ROOT="${0:A:h:h}"
source "$ROOT/scripts/toolchain.sh"

GENERATOR="$BUILD_DIR/generate-interop"
swiftc_for_arch "$(uname -m)" -O -parse-as-library -module-name GenerateInterop \
  "$ROOT"/Sources/Core/*.swift "$ROOT/interop/GenerateInterop.swift" -lsqlite3 -o "$GENERATOR"

"$GENERATOR" "$ROOT/interop"
