#!/bin/zsh
# 用法: interop/generate-vectors.sh
# 用 macOS 版的真实实现重新计算互通向量(内容分类、身份哈希、颜色解析、智能列表规则 JSON)并写回 interop/。
# 新增用例:把输入(text / content)追加进 content-vectors.json,其余字段随意填,再运行本脚本。
set -euo pipefail
ROOT="${0:A:h:h}"
source "$ROOT/scripts/toolchain.sh"

GENERATOR="$BUILD_DIR/generate-vectors"
swiftc_for_arch "$(uname -m)" -O -parse-as-library -module-name GenerateVectors \
  "$ROOT"/Sources/Core/{ClipModels,ContentClassifier,ColorParser,ClipBuilder,ExclusionPolicy,SmartListRules,SQLiteDatabase}.swift \
  "$ROOT/interop/GenerateVectors.swift" -lsqlite3 -o "$GENERATOR"

"$GENERATOR" "$ROOT/interop/content-vectors.json" "$ROOT/interop/content-vectors.json" "$ROOT/interop/smart-list-rules.json"
