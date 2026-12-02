#!/usr/bin/env bash
# Vela v2 服务端一键部署脚本（Linux：Ubuntu / Debian / CentOS / Rocky / AlmaLinux / 统信 / 麒麟）
#
#   用法：  sudo bash deploy.sh                     # 默认 UDP 9528
#           sudo bash deploy.sh --port 9600         # 换端口
#           sudo bash deploy.sh --group "myteam:密码"   # 顺手写一个组
#           sudo bash deploy.sh --uninstall         # 卸载
#
# 说明：只依赖 python3 标准库，不联网装任何 pip 包。

set -euo pipefail

PORT=9528
GROUP=""
DO_UNINSTALL=0
DIR=/opt/vela

while [ $# -gt 0 ]; do
  case "$1" in
    --port) PORT="$2"; shift 2 ;;
    --group) GROUP="$2"; shift 2 ;;
    --uninstall) DO_UNINSTALL=1; shift ;;
    -h|--help) sed -n '2,12p' "$0"; exit 0 ;;
    *) echo "未知参数：$1"; exit 1 ;;
  esac
done

if [ "$(id -u)" != "0" ]; then
  echo "请用 root 运行：sudo bash $0" >&2
  exit 1
fi

if [ "$DO_UNINSTALL" = "1" ]; then
  systemctl stop vela 2>/dev/null || true
  systemctl disable vela 2>/dev/null || true
  rm -f /etc/systemd/system/vela.service
  systemctl daemon-reload || true
  echo "已停止并移除 vela 服务（$DIR 里的配置和日志保留，可手工删）"
  exit 0
fi

echo "== 1/6 检查 python3 =="
if ! command -v python3 >/dev/null 2>&1; then
  echo "没找到 python3，尝试安装…"
  if command -v apt-get >/dev/null 2>&1; then
    apt-get update -y && apt-get install -y python3
  elif command -v dnf >/dev/null 2>&1; then
    dnf install -y python3
  elif command -v yum >/dev/null 2>&1; then
    yum install -y python3
  else
    echo "请先手工安装 python3（3.7 以上）" >&2
    exit 1
  fi
fi
python3 -V

echo "== 2/6 安装文件到 $DIR =="
mkdir -p "$DIR"
SRC="$(dirname "$0")"
cp -f "$SRC/vela_server.py" "$DIR/vela_server.py"
cp -f "$SRC/manage-groups.py" "$DIR/manage-groups.py" 2>/dev/null || true
if [ ! -f "$DIR/groups.conf" ]; then
  cp -f "$SRC/groups.conf.example" "$DIR/groups.conf" 2>/dev/null || true
  if [ ! -f "$DIR/groups.conf" ]; then
    printf 'myteam=change-me\n' > "$DIR/groups.conf"
  fi
fi

# 更新镜像（可选组件）：装上脚本，用户需要时再 bash /opt/vela/install-mirror.sh 8080
cp -f "$SRC/mirror.py" "$DIR/mirror.py" 2>/dev/null || true
cp -f "$SRC/install-mirror.sh" "$DIR/install-mirror.sh" 2>/dev/null || true
chmod +x "$DIR/install-mirror.sh" 2>/dev/null || true

if [ -n "$GROUP" ]; then
  printf '%s\n' "$GROUP" >> "$DIR/groups.conf"
fi
chmod 600 "$DIR/groups.conf"
echo "组配置：$DIR/groups.conf"
cat "$DIR/groups.conf"
if ! grep -qvE '^[[:space:]]*(#|$)' "$DIR/groups.conf" 2>/dev/null; then
  echo ""
  echo "警告：配置里还没有任何组，客户端会全部被拒绝。添加一个组："
  echo "  python3 $DIR/manage-groups.py add \"组名:密码\" && systemctl restart vela"
  echo ""
fi

echo "== 3/6 自检（服务器逻辑 + 本机 UDP 绑定） =="
python3 "$DIR/vela_server.py" --check || {
  echo "自检没通过，先别启动，看看上面的输出" >&2
  exit 1
}

echo "== 4/6 写 systemd 服务 =="
cat > /etc/systemd/system/vela.service <<EOF
[Unit]
Description=Vela server (UDP $PORT)
After=network-online.target
Wants=network-online.target

[Service]
Type=simple
ExecStart=/usr/bin/env python3 $DIR/vela_server.py --host 0.0.0.0 --port $PORT --conf $DIR/groups.conf --log-file $DIR/vela.log --log-level INFO
Restart=always
RestartSec=3
LimitNOFILE=65535
# 简单加固：只读系统目录
NoNewPrivileges=true
ProtectSystem=full
PrivateTmp=true

[Install]
WantedBy=multi-user.target
EOF

systemctl daemon-reload
systemctl enable vela
systemctl restart vela
sleep 1

echo "== 5/6 放行防火墙 =="
if command -v firewall-cmd >/dev/null 2>&1 && firewall-cmd --state >/dev/null 2>&1; then
  firewall-cmd --add-port=${PORT}/udp --permanent >/dev/null
  firewall-cmd --reload >/dev/null
  echo "firewalld 已放行 ${PORT}/udp"
elif command -v ufw >/dev/null 2>&1; then
  ufw allow ${PORT}/udp >/dev/null 2>&1 || true
  echo "ufw 已放行 ${PORT}/udp"
else
  echo "没检测到 firewalld/ufw；如果你用的是云服务器，记得在【安全组】放行 UDP ${PORT}"
fi

echo "== 6/6 状态 =="
systemctl --no-pager status vela | head -n 12 || true
echo
echo "本机监听："
ss -lunp 2>/dev/null | grep ":$PORT" || netstat -lunp 2>/dev/null | grep ":$PORT" || echo "（ss/netstat 都没输出，请检查服务是否起来）"
echo
echo "完成。记得在云厂商控制台的安全组里放行 UDP $PORT。"
echo "看日志： journalctl -u vela -f    或    tail -f $DIR/vela.log"
echo "服务端日志网页（只本机可看）： 在服务里加 --http-log 127.0.0.1:8081 后浏览 http://127.0.0.1:8081"
