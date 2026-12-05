#!/bin/zsh
# 用法: scripts/smoke-cli.sh <LyleClip 可执行文件> <架构> <数据目录>
# 把可执行文件链接成 lyleclip 再运行,走一遍命令行的读写,确认发布版的命令行入口可用。
# 数据目录里要已有应用建好的历史库;应用此时可以正在运行,命令行与它共用这个库。
set -euo pipefail

EXECUTABLE="$1"
ARCH="$2"
DATA_DIR="$3"

BIN_DIR=$(mktemp -d)
trap 'rm -rf "$BIN_DIR"' EXIT
ln -s "$EXECUTABLE" "$BIN_DIR/lyleclip"

lyleclip() {
  LYLECLIP_DATA_DIR="$DATA_DIR" arch "-$ARCH" "$BIN_DIR/lyleclip" "$@"
}

fail() {
  print -u2 "smoke-cli.sh: $ARCH 切片的命令行$1"
  exit 1
}

# 命令应当以指定的退出码失败。
expect_exit() {
  local expected="$1" code=0
  shift
  "$@" > /dev/null 2>&1 || code=$?
  [[ "$code" == "$expected" ]] || fail "「$*」的退出码是 $code,应为 $expected"
}

text="smoke-test-$ARCH-$$"

[[ "$(lyleclip --version)" == lyleclip\ [0-9]* ]] || fail "没有给出版本号"

id=$(lyleclip add "$text") || fail "添加失败"
[[ "$id" == <-> ]] || fail "添加后给出的编号不对: $id"
[[ "$(lyleclip get "$id")" == "$text" ]] || fail "读不回刚添加的内容"
[[ "$(lyleclip search "$text")" == *"$text"* ]] || fail "搜不到刚添加的内容"
[[ "$(lyleclip search "$text" --json)" == *"\"id\":$id,"* ]] || fail "JSON 搜索结果里没有刚添加的内容"
[[ "$(print -r -- "$text" | lyleclip add)" == "$id" ]] || fail "相同内容应只提到最前,不该多出一条"

expect_exit 3 lyleclip get 2147483647
expect_exit 2 lyleclip frobnicate
expect_exit 4 env LYLECLIP_DATA_DIR="$BIN_DIR/none" arch "-$ARCH" "$BIN_DIR/lyleclip" search
