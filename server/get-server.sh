#!/usr/bin/env bash
# ---------------------------------------------------------------------------
# Vela 服务端一键下载安装脚本（Linux）
#
#   bash get-server.sh                          # 装到 /opt/vela，端口 9528
#   bash get-server.sh /opt/vela 9528 "Rolinn:密码"
#   VELA_VERSION=v1.2.0 bash get-server.sh      # 装指定版本
#
# 也可直接一行搞定（无需先下载本文件）：
#   curl -fsSL https://raw.githubusercontent.com/NSmuying/Vela/main/server/get-server.sh | sudo bash -s -- /opt/vela 9528 "Rolinn:密码"
# ---------------------------------------------------------------------------
set -eu

REPO="https://github.com/NSmuying/Vela"
ASSET="Vela-server.zip"
VER="${VELA_VERSION:-latest}"
DEST="${1:-/opt/vela}"
PORT="${2:-9528}"
GROUP="${3:-}"

say() { printf '%s\n' "$*"; }
die() { printf '错误：%s\n' "$*" >&2; exit 1; }

if [ "$VER" = "latest" ]; then
  BASE="$REPO/releases/latest/download"
else
  BASE="$REPO/releases/download/$VER"
fi

# 下载器
if command -v curl >/dev/null 2>&1; then
  dl() { curl -fL --retry 2 --connect-timeout 15 -o "$2" "$1"; }
elif command -v wget >/dev/null 2>&1; then
  dl() { wget -q -O "$2" "$1"; }
else
  die "系统里没有 curl 也没有 wget，请先安装其一"
fi

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

say "== 下载 ${ASSET}（${VER}）"
dl "$BASE/$ASSET" "$TMP/$ASSET" || die "下载失败，请检查网络或版本号是否正确：$BASE/$ASSET"

say "== 校验 SHA-256"
if dl "$BASE/SHA256SUMS.txt" "$TMP/SHA256SUMS.txt" 2>/dev/null; then
  WANT="$(awk -v f="$ASSET" '$2 == f || $2 == "*"f { print $1 }' "$TMP/SHA256SUMS.txt" | head -n1)"
  if [ -n "$WANT" ]; then
    if command -v sha256sum >/dev/null 2>&1; then
      GOT="$(sha256sum "$TMP/$ASSET" | awk '{print $1}')"
    else
      GOT="$(shasum -a 256 "$TMP/$ASSET" | awk '{print $1}')"
    fi
    [ "$GOT" = "$WANT" ] || die "校验不通过（期望 $WANT，实际 $GOT），已中止"
    say "   通过：$GOT"
  else
    say "   警告：SHA256SUMS.txt 里没有 $ASSET，跳过校验"
  fi
else
  say "   警告：拿不到 SHA256SUMS.txt，跳过校验"
fi

say "== 解压到 $DEST"
mkdir -p "$DEST"
if command -v unzip >/dev/null 2>&1; then
  unzip -oq "$TMP/$ASSET" -d "$DEST"
elif command -v python3 >/dev/null 2>&1; then
  python3 -m zipfile -e "$TMP/$ASSET" "$DEST"
else
  die "系统里没有 unzip，也没有 python3"
fi

# zip 里可能是扁平结构，也可能包一层目录，两种都兼容
if [ -f "$DEST/deploy.sh" ]; then
  SRC="$DEST"
elif [ -f "$DEST/server/deploy.sh" ]; then
  SRC="$DEST/server"
else
  die "解压后没找到 deploy.sh，请检查压缩包"
fi

say ""
say "== 下载完成：$SRC"
if [ -n "$GROUP" ]; then
  say "== 开始安装（端口 $PORT）"
  bash "$SRC/deploy.sh" --port "$PORT" --group "$GROUP"
else
  say "下一步（把 组名 和 密码 换成你自己的）："
  say "  sudo bash $SRC/deploy.sh --port $PORT --group \"组名:密码\""
  say ""
  say "装完自检："
  say "  systemctl status vela"
  say "  ss -lunp | grep $PORT"
  say "  tail -n 20 /opt/vela/vela.log"
fi
