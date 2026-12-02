#!/usr/bin/env bash
# ---------------------------------------------------------------------------
# Vela 更新镜像一键安装（Linux）
#
#   sudo bash install-mirror.sh                     端口 8080，缓存 /opt/vela-mirror/cache
#   sudo bash install-mirror.sh 8080                指定端口
#   sudo bash install-mirror.sh 8080 --uninstall    卸载
#
# 装完客户端在 vela.prefs 里加一行即可：
#   mirror=http://<你的服务器IP>:8080
# ---------------------------------------------------------------------------
set -eu

PORT="${1:-8080}"
ACTION="${2:-install}"

DIR="/opt/vela-mirror"
UNIT="/etc/systemd/system/vela-mirror.service"
SRC_DIR="$(cd "$(dirname "$0")" && pwd)"

say() { printf '%s\n' "$*"; }
die() { printf '错误：%s\n' "$*" >&2; exit 1; }

[ "$(id -u)" -eq 0 ] || die "请用 sudo 运行"

if [ "$ACTION" = "--uninstall" ]; then
  systemctl stop vela-mirror 2>/dev/null || true
  systemctl disable vela-mirror 2>/dev/null || true
  rm -f "$UNIT"
  systemctl daemon-reload
  say "已停止并移除服务。程序与缓存保留在 $DIR（如需删除：rm -rf $DIR）"
  exit 0
fi

command -v python3 >/dev/null 2>&1 || die "需要 python3"

say "== 安装到 $DIR"
mkdir -p "$DIR/cache"
cp -f "$SRC_DIR/mirror.py" "$DIR/mirror.py"

say "== 自检"
python3 "$DIR/mirror.py" --selftest >/tmp/vela-mirror-selftest.log 2>&1 || {
  tail -n 20 /tmp/vela-mirror-selftest.log
  die "自检未通过，已中止"
}
tail -n 3 /tmp/vela-mirror-selftest.log

say "== 写入 systemd 单元"
cat > "$UNIT" <<EOF
[Unit]
Description=Vela update mirror (UDP not used; HTTP ${PORT})
After=network-online.target
Wants=network-online.target

[Service]
Type=simple
ExecStart=/usr/bin/env python3 ${DIR}/mirror.py --host 0.0.0.0 --port ${PORT} --cache-dir ${DIR}/cache
Restart=always
RestartSec=3
NoNewPrivileges=true
ProtectSystem=full
ProtectHome=true
PrivateTmp=true

[Install]
WantedBy=multi-user.target
EOF

systemctl daemon-reload
systemctl enable vela-mirror >/dev/null
systemctl restart vela-mirror

sleep 1
systemctl --no-pager --lines=6 status vela-mirror || true

say ""
say "== 放通端口 ${PORT}（云厂商安全组需另行放行 TCP ${PORT}）"
if command -v firewall-cmd >/dev/null 2>&1 && firewall-cmd --state >/dev/null 2>&1; then
  firewall-cmd --permanent --add-port=${PORT}/tcp >/dev/null && firewall-cmd --reload >/dev/null
  say "   firewalld 已放通"
elif command -v ufw >/dev/null 2>&1; then
  ufw allow ${PORT}/tcp >/dev/null 2>&1 || true
  say "   ufw 已放通（如未生效请检查 ufw status）"
else
  say "   未检测到 firewalld/ufw，跳过"
fi

say ""
say "== 验收（三条都应成功）"
say "  curl -s http://127.0.0.1:${PORT}/health"
say "  curl -s http://127.0.0.1:${PORT}/update.json"
say "  curl -sI http://127.0.0.1:${PORT}/dl/v1.2.2/Vela-win64.zip"
say ""
say "客户端配置（vela.prefs 加一行）："
say "  mirror=http://<公网IP>:${PORT}"
