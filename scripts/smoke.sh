#!/bin/zsh
# 用法: scripts/smoke.sh [LyleClip.app 的路径,默认 build/LyleClip.app]
# 把应用里的每个架构切片各启动一次(数据目录是临时的),确认进程没有启动就崩溃,并且建好了数据库;
# 应用还在运行时,用同一个切片的命令行入口读写这个库(scripts/smoke-cli.sh)。
# 发布版是 -O 构建,单元测试是 -Onone;只有这一步真正运行了要发布的二进制。
set -euo pipefail
ROOT="${0:A:h:h}"
EXECUTABLE="${1:-$ROOT/build/LyleClip.app}/Contents/MacOS/LyleClip"

WORK_DIR=$(mktemp -d)
pid=""
cleanup() {
  if [[ -n "$pid" ]]; then kill "$pid" 2>/dev/null || true; fi
  rm -rf "$WORK_DIR"
}
trap cleanup EXIT

for arch in $(lipo -archs "$EXECUTABLE"); do
  database="$WORK_DIR/$arch/clips.sqlite"
  LYLECLIP_DATA_DIR="$WORK_DIR/$arch" arch "-$arch" "$EXECUTABLE" > "$WORK_DIR/$arch.log" 2>&1 &
  pid=$!

  # 数据库出现说明启动流程已经走到存储初始化;再多等一会儿,抓住启动后马上崩溃的情况
  for _ in {1..40}; do
    [[ -e "$database" ]] && break
    kill -0 "$pid" 2>/dev/null || break
    sleep 0.5
  done
  sleep 2
  if ! kill -0 "$pid" 2>/dev/null || [[ ! -e "$database" ]]; then
    print -u2 "smoke.sh: $arch 切片没有正常启动"
    cat "$WORK_DIR/$arch.log" >&2
    exit 1
  fi

  "$ROOT/scripts/smoke-cli.sh" "$EXECUTABLE" "$arch" "$WORK_DIR/$arch"

  kill "$pid"
  wait "$pid" 2>/dev/null || true
  pid=""
  print "$arch: ok"
done
