#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Vela 集合点/中转服务器  v2.0

设计目标
  * 纯标准库：Linux / CentOS / Ubuntu / Windows 都能跑（Python 3.6+，不需要 pip）
  * 认证先行：客户端必须用「组密码」算出 HMAC 证明，服务器验证通过才建状态
  * 无状态防洪水：HELLO 阶段只发 cookie，不落表；伪造源地址打不出放大流量
  * 数据端到端：中转只转发密文，服务器不参与游戏流量的解密
  * 可诊断：--check 环境自检、--selftest 协议自检、--http-log 本机日志页

用法
  python vela_server.py --conf groups.conf --port 9528 -v
  python vela_server.py --check
  python vela_server.py --selftest
"""

import argparse
import asyncio
import hashlib
import hmac
import json
import logging
import logging.handlers
import os
import platform
import secrets
import signal
import socket
import struct
import sys
import threading
import time

# ---- 控制台编码兜底（Windows 的 cp936/cp1252 控制台打印中文会 UnicodeEncodeError）----
try:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    if hasattr(sys.stderr, "reconfigure"):
        sys.stderr.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass

VERSION = "1.7.7"
MAGIC = b"VELA"
PROTO = 2
HDR = struct.Struct("<4sBBH6s6sIQH")   # magic ver type flags src dst seq ts plen
HDR_LEN = HDR.size                     # 34
BROADCAST = b"\xff" * 6
MAX_PAYLOAD = 1400
MAX_PEERS = 32
PEER_TTL = 60.0
COOKIE_BUCKET = 30.0

# 消息类型
T_HELLO = 1
T_CHALLENGE = 2
T_AUTH = 3
T_AUTH_OK = 4
T_AUTH_FAIL = 5
T_ECHO = 6
T_ECHO_ACK = 7
T_MEMBERS = 8
T_PROBE = 11
T_PROBE_ACK = 12
T_NAT_PROBE = 13
T_NAT_REPLY = 14
T_DATA = 9
T_BYE = 10
T_NAME = 15     # client -> server: nickname (utf-8)
T_NAMES = 16    # server -> client: nickname table (mac6 + len1 + name)*

# 状态码
S_OK = 0
S_VIP_CONFLICT = 2
S_BAD_PROOF = 3
S_NO_GROUP = 4
S_NEED_AUTH = 5
S_RATE_LIMIT = 6
S_BAD_VERSION = 7
S_SERVER_FULL = 8

STATE_NAMES = {
    S_OK: "ok", S_VIP_CONFLICT: "vip-conflict", S_BAD_PROOF: "bad-proof",
    S_NO_GROUP: "no-group", S_NEED_AUTH: "need-auth", S_RATE_LIMIT: "rate-limit",
    S_BAD_VERSION: "bad-version", S_SERVER_FULL: "server-full",
}

log = logging.getLogger("vela")


# --------------------------------------------------------------------------- #
# 工具
# --------------------------------------------------------------------------- #
def mac_str(m):
    return ":".join("%02x" % b for b in m)


def ip_str(b):
    return ".".join(str(x) for x in b)


def derive_master(group, password):
    """与客户端逐字节一致：SHA256("vela|v2|" + group + "|" + password)"""
    return hashlib.sha256(("vela|v2|" + group + "|" + password).encode("utf-8")).digest()


def kdf(master, label, *parts):
    h = hmac.new(master, digestmod=hashlib.sha256)
    h.update(label.encode("ascii"))
    for p in parts:
        h.update(b"|")
        h.update(p)
    return h.digest()


class ReplayWindow(object):
    """64 位滑动窗口，拒绝重放与过期序号"""

    def __init__(self, size=64):
        self.size = size
        self.maxseq = -1
        self.bits = 0

    def accept(self, seq):
        if seq > self.maxseq:
            shift = seq - self.maxseq
            if shift >= self.size:
                self.bits = 1
            else:
                self.bits = ((self.bits << shift) | 1) & ((1 << self.size) - 1)
            self.maxseq = seq
            return True
        diff = self.maxseq - seq
        if diff >= self.size:
            return False
        mask = 1 << diff
        if self.bits & mask:
            return False
        self.bits |= mask
        return True


class RateLimiter(object):
    """按源 IP 的令牌桶，防止 HELLO 洪水"""

    def __init__(self, rate=60.0, burst=120.0):
        self.rate = rate
        self.burst = burst
        self.tab = {}

    def allow(self, ip):
        now = time.monotonic()
        tok, last = self.tab.get(ip, (self.burst, now))
        tok = min(self.burst, tok + (now - last) * self.rate)
        if tok < 1.0:
            self.tab[ip] = (tok, now)
            return False
        self.tab[ip] = (tok - 1.0, now)
        if len(self.tab) > 4096:
            for k in [k for k, v in self.tab.items() if now - v[1] > 60]:
                self.tab.pop(k, None)
        return True


# --------------------------------------------------------------------------- #
# 会话 / 组
# --------------------------------------------------------------------------- #
class Session(object):
    def __init__(self, mac, vip, group, addr):
        self.mac = mac
        self.vip = vip
        self.group = group
        self.addr = addr
        self.last = time.monotonic()
        self.win = ReplayWindow()
        self.echo = 0
        self.relayed = 0
        self.dropped = 0
        self.since = time.time()
        self.name = ''

    def describe(self):
        return "%s vip=%s addr=%s:%d" % (mac_str(self.mac), ip_str(self.vip),
                                         self.addr[0], self.addr[1])


class NatEcho(asyncio.DatagramProtocol):
    """只回显观察地址的极简端点，绑在 --nat-port 上，用于对称 NAT 判定。"""

    def connection_made(self, transport):          # asyncio 不会自动挂 transport，必须自己存
        self.transport = transport

    def datagram_received(self, data, addr):
        try:
            if len(data) < HDR_LEN:
                return
            magic, ver, typ, _f, _s, _d, _q, _t, plen = HDR.unpack_from(data, 0)
            if magic != MAGIC or typ != T_NAT_PROBE:
                return
            nonce = data[HDR_LEN:HDR_LEN + 8] if plen >= 8 else b"\x00" * 8
            body = nonce + socket.inet_aton(addr[0]) + struct.pack("<H", addr[1])
            pkt = HDR.pack(MAGIC, PROTO, T_NAT_REPLY, 0, b"\x00" * 6, b"\x00" * 6,
                           0, int(time.time() * 1000) & 0xFFFFFFFFFFFFFFFF, len(body)) + body
            self.transport.sendto(pkt, addr)
        except Exception:
            pass


class Server(asyncio.DatagramProtocol):
    def __init__(self, conf, args):
        self.conf = conf                 # group -> master key
        self.args = args
        self.transport = None
        self.groups = {}                 # group -> {mac: Session}
        self.by_addr = {}                # (ip,port) -> Session
        self.limiter = RateLimiter(args.rate, args.burst)
        self.cookie_secret = secrets.token_bytes(32)
        self.stat = dict(hello=0, challenge=0, auth_ok=0, auth_fail=0, echo=0,
                         data=0, relay=0, drop=0, parse_err=0, rate=0, bye=0)
        self.started = time.time()

    # ---------------- asyncio ----------------
    def connection_made(self, transport):
        self.transport = transport
        sock = transport.get_extra_info("sockname")
        log.info("listening on %s:%d/udp  proto=%d  groups=%d",
                 sock[0], sock[1], PROTO, len(self.conf))

    def error_received(self, exc):
        log.debug("socket error: %s", exc)

    # ---------------- 收包入口：绝不抛异常 ----------------
    def datagram_received(self, data, addr):
        try:
            self._on_datagram(data, addr)
        except Exception as e:                                  # 防御：任何畸形包都不许打崩服务
            self.stat["parse_err"] += 1
            log.warning("parse error from %s:%d: %s", addr[0], addr[1], e)

    def _on_datagram(self, data, addr):
        n = len(data)
        if n < HDR_LEN:
            self.stat["drop"] += 1
            return
        magic, ver, typ, flags, src, dst, seq, ts, plen = HDR.unpack_from(data, 0)
        if magic != MAGIC:
            self.stat["drop"] += 1
            return
        if ver != PROTO:
            self._send(addr, T_AUTH_FAIL, b"\x00" * 6, b"\x00" * 6, 0, bytes([S_BAD_VERSION, 0]))
            self.stat["drop"] += 1
            return
        if plen > n - HDR_LEN:
            plen = n - HDR_LEN
        payload = data[HDR_LEN:HDR_LEN + plen]

        if typ == T_NAT_PROBE:
            self.on_nat_probe(addr, payload)
        elif typ == T_HELLO:
            self.on_hello(addr, payload)
        elif typ == T_AUTH:
            self.on_auth(addr, payload, src)
        elif typ == T_ECHO:
            self.on_echo(addr, payload, src)
        elif typ == T_DATA:
            self.on_data(addr, src, dst, seq, payload, T_DATA, ts)
        elif typ in (T_PROBE, T_PROBE_ACK):
            # probe frames take the same relay path; keep the original type
            self.on_data(addr, src, dst, seq, payload, typ, ts)
        elif typ == T_BYE:
            self.on_bye(addr, src)
        elif typ == T_NAME:
            self.on_name(addr, payload)
        else:
            self.stat["drop"] += 1

    # ---------------- NAT 类型探测 ----------------
    def on_nat_probe(self, addr, payload):
        """回显服务器看到的来源地址，供客户端判断映射行为。"""
        nonce = payload[:8] if len(payload) >= 8 else b"\x00" * 8
        body = nonce + socket.inet_aton(addr[0]) + struct.pack("<H", addr[1])
        self._send(addr, T_NAT_REPLY, b"\x00" * 6, b"\x00" * 6, 0, body)
        self.stat["nat_probe"] = self.stat.get("nat_probe", 0) + 1

    # ---------------- 发送 ----------------
    def _send(self, addr, typ, src, dst, seq, payload, flags=0, ts=None):
        if payload is None:
            payload = b""
        if ts is None:
            ts = int(time.time() * 1000) & 0xFFFFFFFFFFFFFFFF
        pkt = HDR.pack(MAGIC, PROTO, typ, flags, src, dst, seq & 0xFFFFFFFF,
                       ts, len(payload)) + payload
        self.transport.sendto(pkt, addr)

    # ---------------- cookie ----------------
    def _cookie_for(self, ip, bucket=None):
        b = int(time.monotonic() // COOKIE_BUCKET) if bucket is None else bucket
        return hmac.new(self.cookie_secret, ip.encode() + b"|" + str(b).encode(),
                        hashlib.sha256).digest()[:8]

    def _cookie_ok(self, ip, cookie):
        b = int(time.monotonic() // COOKIE_BUCKET)
        return cookie in (self._cookie_for(ip, b), self._cookie_for(ip, b - 1))

    # ---------------- HELLO → CHALLENGE ----------------
    def on_hello(self, addr, payload):
        self.stat["hello"] += 1
        if not self.limiter.allow(addr[0]):
            self.stat["rate"] += 1
            log.debug("rate limited %s", addr[0])
            return
        if len(payload) < 17:
            self.stat["drop"] += 1
            return
        nonce_c = payload[:16]
        glen = payload[16]
        if len(payload) < 17 + glen or glen == 0:
            self.stat["drop"] += 1
            return
        try:
            group = payload[17:17 + glen].decode("utf-8")
        except UnicodeDecodeError:
            self.stat["drop"] += 1
            return

        if group not in self.conf:
            log.info("HELLO for unknown group %r from %s", group, addr[0])
            self._send(addr, T_AUTH_FAIL, b"\x00" * 6, b"\x00" * 6, 0,
                       bytes([S_NO_GROUP, 0]))
            return

        nonce_s = secrets.token_bytes(16)
        cookie = self._cookie_for(addr[0])
        self.stat["challenge"] += 1
        self._send(addr, T_CHALLENGE, b"\x00" * 6, b"\x00" * 6, 0,
                   nonce_c + nonce_s + cookie)

    # ---------------- AUTH ----------------
    def on_auth(self, addr, payload, src):
        # mac6 + vip4 + glen1 + group + proof32
        if len(payload) < 6 + 4 + 1 + 32:
            self.stat["drop"] += 1
            return
        mac = payload[0:6]
        vip = payload[6:10]
        glen = payload[10]
        if len(payload) < 11 + glen + 32:
            self.stat["drop"] += 1
            return
        try:
            group = payload[11:11 + glen].decode("utf-8")
        except UnicodeDecodeError:
            self.stat["drop"] += 1
            return
        proof = payload[11 + glen:11 + glen + 32]

        master = self.conf.get(group)
        if master is None:
            self._send(addr, T_AUTH_FAIL, mac, mac, 0, bytes([S_NO_GROUP, 0]))
            self.stat["auth_fail"] += 1
            return

        # 客户端把 nonce_c/nonce_s/cookie 一并回传（防重放：cookie 绑定源 IP，且 30s 过期）
        rest = payload[11 + glen + 32:]
        if len(rest) < 40:
            self.stat["drop"] += 1
            return
        nonce_c, nonce_s, cookie = rest[0:16], rest[16:32], rest[32:40]
        if not self._cookie_ok(addr[0], cookie):
            log.info("AUTH with stale cookie from %s", addr[0])
            self._send(addr, T_AUTH_FAIL, mac, mac, 0, bytes([S_BAD_PROOF, 1]))
            self.stat["auth_fail"] += 1
            return

        want = hmac.new(master, digestmod=hashlib.sha256)
        want.update(b"auth|2|")
        want.update(nonce_c + nonce_s + cookie + mac + vip + group.encode("utf-8"))
        if not hmac.compare_digest(want.digest(), proof):
            log.warning("AUTH bad proof from %s:%d mac=%s group=%r",
                        addr[0], addr[1], mac_str(mac), group)
            self._send(addr, T_AUTH_FAIL, mac, mac, 0, bytes([S_BAD_PROOF, 0]))
            self.stat["auth_fail"] += 1
            return

        grp = self.groups.setdefault(group, {})
        old = grp.get(mac)
        if old is not None:
            self.by_addr.pop(old.addr, None)
        if len(grp) >= MAX_PEERS:
            self._send(addr, T_AUTH_FAIL, mac, mac, 0, bytes([S_SERVER_FULL, 0]))
            self.stat["auth_fail"] += 1
            return

        # 虚拟 IP 冲突
        for other in grp.values():
            if other.mac != mac and other.vip == vip and time.monotonic() - other.last < PEER_TTL:
                log.warning("VIP conflict group=%s mac=%s vip=%s (owner %s)",
                            group, mac_str(mac), ip_str(vip), mac_str(other.mac))
                self._send(addr, T_AUTH_FAIL, mac, mac, 0, bytes([S_VIP_CONFLICT, 0]))
                self.stat["auth_fail"] += 1
                return

        sess = Session(mac, vip, group, addr)
        grp[mac] = sess
        self.by_addr[addr] = sess
        self.stat["auth_ok"] += 1
        log.info("+ join group=%s %s", group, sess.describe())

        ipb = bytes(int(x) for x in addr[0].split("."))
        self._send(addr, T_AUTH_OK, mac, mac, 0,
                   bytes([S_OK, 0]) + ipb + struct.pack("<H", addr[1]))
        self.push_members(group)

    # ---------------- ECHO ----------------
    def on_echo(self, addr, payload, src):
        sess = self.by_addr.get(addr)
        if sess is None:
            self._send(addr, T_AUTH_FAIL, src, src, 0, bytes([S_NEED_AUTH, 0]))
            return
        sess.last = time.monotonic()
        sess.echo += 1
        self.stat["echo"] += 1
        self._send(addr, T_ECHO_ACK, src, src, 0, payload[:16])

    # ---------------- 数据中转 ----------------
    def on_data(self, addr, src, dst, seq, payload, typ=T_DATA, ts=None):
        sess = self.by_addr.get(addr)
        if sess is None:
            self.stat["drop"] += 1
            return
        if sess.mac != src:
            self.stat["drop"] += 1
            return
        if not sess.win.accept(seq):
            sess.dropped += 1
            self.stat["drop"] += 1
            log.debug("replay/old seq=%d from %s", seq, mac_str(src))
            return
        if len(payload) > MAX_PAYLOAD:
            sess.dropped += 1
            self.stat["drop"] += 1
            return
        sess.last = time.monotonic()
        self.stat["data"] += 1
        grp = self.groups.get(sess.group, {})

        if dst == BROADCAST:
            for other in grp.values():
                if other.mac == src:
                    continue
                self._send(other.addr, typ, src, dst, seq, payload, 0, ts)
                self.stat["relay"] += 1
                other.relayed += 1
            return

        target = grp.get(dst)
        if target is None:
            sess.dropped += 1
            self.stat["drop"] += 1
            return
        self._send(target.addr, typ, src, dst, seq, payload, 0, ts)
        self.stat["relay"] += 1
        sess.relayed += 1

    # ---------------- BYE ----------------
    def on_bye(self, addr, src):
        sess = self.by_addr.pop(addr, None)
        if sess is not None:
            self.stat["bye"] += 1
            log.info("- leave group=%s %s", sess.group, sess.describe())
            self.groups.get(sess.group, {}).pop(sess.mac, None)
            self.push_members(sess.group)

    # ---------------- 成员推送 ----------------
    def push_members(self, group):
        grp = self.groups.get(group)
        if not grp:
            return
        now = time.monotonic()
        live = [s for s in grp.values() if now - s.last < PEER_TTL]
        for s in live:
            body = bytearray()
            others = [o for o in live if o.mac != s.mac]
            body.append(len(others))
            for o in others:
                body += o.mac + o.vip
                body += bytes(int(x) for x in o.addr[0].split("."))
                body += struct.pack("<H", o.addr[1])
            self._send(s.addr, T_MEMBERS, s.mac, s.mac, 0, bytes(body))
        self.push_names(group)

    def push_names(self, group):
        # 昵称表单独推：旧客户端不认识 T_NAMES 会直接忽略，不破坏成员表解析
        grp = self.groups.get(group)
        if not grp:
            return
        now = time.monotonic()
        live = [s for s in grp.values() if now - s.last < PEER_TTL]
        for s in grp.values():
            if now - s.last >= PEER_TTL:
                continue
            body = bytearray()
            body.append(min(255, len(live)))
            for o in live:
                nb = o.name.encode("utf-8")[:24]
                body += o.mac + bytes([len(nb)]) + nb
            self._send(s.addr, T_NAMES, s.mac, s.mac, 0, bytes(body))

    def on_name(self, addr, payload):
        sess = self.by_addr.get(addr)
        if sess is None:
            self.stat["drop"] += 1
            return
        try:
            name = payload[:24].decode("utf-8", "ignore")
        except Exception:
            return
        # 去掉控制字符与首尾空白，只留可显示的昵称
        name = "".join(ch for ch in name if ch >= " " and ch != "").strip()
        sess.name = name
        log.info("nickname group=%s mac=%s name=%r", sess.group, mac_str(sess.mac), name)
        self.push_names(sess.group)

    # ---------------- 清理 ----------------
    def janitor(self):
        now = time.monotonic()
        expired = []
        for group, grp in list(self.groups.items()):
            for mac, s in list(grp.items()):
                if now - s.last > PEER_TTL:
                    expired.append((group, mac, s))
        for group, mac, s in expired:
            self.groups.get(group, {}).pop(mac, None)
            self.by_addr.pop(s.addr, None)
            log.info("- expire group=%s %s", group, s.describe())
        if expired:
            for group in set(g for g, _, _ in expired):
                self.push_members(group)

    def stats_line(self):
        up = time.time() - self.started
        npeers = sum(len(g) for g in self.groups.values())
        return ("stats up=%ds groups=%d peers=%d hello=%d auth_ok=%d auth_fail=%d "
                "echo=%d data=%d relay=%d drop=%d rate=%d err=%d" % (
                    int(up), len(self.groups), npeers, self.stat["hello"],
                    self.stat["auth_ok"], self.stat["auth_fail"], self.stat["echo"],
                    self.stat["data"], self.stat["relay"], self.stat["drop"],
                    self.stat["rate"], self.stat["parse_err"]))


# --------------------------------------------------------------------------- #
# 配置
# --------------------------------------------------------------------------- #
def load_conf(path, cli_groups):
    conf = {}
    if path:
        if not os.path.exists(path):
            raise SystemExit("配置文件不存在: %s" % path)
        with open(path, "r", encoding="utf-8-sig") as f:
            for lineno, line in enumerate(f, 1):
                line = line.strip()
                if not line or line.startswith("#"):
                    continue
                # 组名与密码可能包含 = 或 :，取位置更靠前的那个做分隔符
                ieq, icolon = line.find("="), line.find(":")
                if ieq >= 0 and (icolon < 0 or ieq < icolon):
                    k, v = line.split("=", 1)
                elif icolon >= 0:
                    k, v = line.split(":", 1)
                elif "\t" in line:
                    k, v = line.split("\t", 1)
                else:
                    parts = line.split()
                    if len(parts) < 2:
                        log.warning("%s:%d 跳过无法解析的行", path, lineno)
                        continue
                    k, v = parts[0], " ".join(parts[1:])
                k, v = k.strip(), v.strip()
                if k and v:
                    conf[k] = derive_master(k, v)
    for item in cli_groups or []:
        if ":" not in item:
            raise SystemExit("--group 格式应为 组名:密码")
        k, v = item.split(":", 1)
        conf[k.strip()] = derive_master(k.strip(), v.strip())
    return conf


# --------------------------------------------------------------------------- #
# 自检
# --------------------------------------------------------------------------- #
class Checker(object):
    def __init__(self):
        self.ok = 0
        self.bad = 0

    def check(self, cond, name, detail=""):
        if cond:
            self.ok += 1
            print("  [PASS] %s %s" % (name, detail))
        else:
            self.bad += 1
            print("  [FAIL] %s %s" % (name, detail))
        return cond


def run_selftest(args):
    print("=== Vela server selftest  v%s ===" % VERSION)
    c = Checker()

    master = derive_master("myteam", "secret")
    c.check(len(master) == 32, "主密钥 32 字节", "%d" % len(master))
    c.check(derive_master("myteam", "secret") == master, "密钥派生可重复")
    c.check(derive_master("myteam", "Secret") != master, "密码区分大小写")

    k1 = kdf(master, "ctrl", b"a" * 16, b"b" * 16)
    k2 = kdf(master, "ctrl", b"a" * 16, b"c" * 16)
    c.check(k1 != k2 and len(k1) == 32, "会话密钥随 nonce 变化")

    # 认证证明
    nonce_c, nonce_s, cookie = b"c" * 16, b"s" * 16, b"k" * 8
    mac, vip, group = b"\x02" + b"\x11" * 5, b"\xc0\xa8\x07\x02", b"myteam"
    want = hmac.new(master, digestmod=hashlib.sha256)
    want.update(b"auth|2|")
    want.update(nonce_c + nonce_s + cookie + mac + vip + group)
    proof = want.digest()
    c.check(len(proof) == 32, "证明长度 32")

    # 报文头
    pkt = HDR.pack(MAGIC, PROTO, T_DATA, 0, mac, BROADCAST, 12345, 1700000000000, 7) + b"payload"
    m2, v2, t2, f2, s2, d2, q2, ts2, l2 = HDR.unpack_from(pkt, 0)
    c.check(m2 == MAGIC and v2 == PROTO and t2 == T_DATA, "报文头 roundtrip", "hdr=%d" % HDR_LEN)
    c.check(s2 == mac and d2 == BROADCAST and q2 == 12345 and l2 == 7, "报文字段对齐")
    c.check(HDR_LEN == 34, "头长度 34")

    # 重放窗口
    w = ReplayWindow()
    c.check(w.accept(1) and w.accept(2) and w.accept(100), "窗口接受递增序号")
    c.check(not w.accept(100), "窗口拒绝重复序号")
    c.check(w.accept(99), "窗口接受窗口内旧序号")
    c.check(not w.accept(10), "窗口拒绝过旧序号")

    # 限速
    lim = RateLimiter(rate=5.0, burst=3.0)
    got = sum(1 for _ in range(10) if lim.allow("1.2.3.4"))
    c.check(got == 3, "令牌桶突发=3", "实际 %d" % got)

    # cookie
    srv = Server({"myteam": master}, args)
    srv.cookie_secret = b"S" * 32
    ck = srv._cookie_for("1.2.3.4")
    c.check(srv._cookie_ok("1.2.3.4", ck), "cookie 校验通过")
    c.check(not srv._cookie_ok("1.2.3.5", ck), "cookie 拒绝他人 IP")
    c.check(not srv._cookie_ok("1.2.3.4", b"\x00" * 8), "cookie 拒绝伪造值")

    # 配置解析
    import tempfile
    fd, path = tempfile.mkstemp(suffix=".conf")
    os.close(fd)
    with open(path, "w", encoding="utf-8") as f:
        f.write("# comment\nmyteam = pass1\nBlue:pass2\n")
    conf = load_conf(path, ["Cli:pw"])
    os.unlink(path)
    c.check(set(conf.keys()) == {"myteam", "Blue", "Cli"}, "配置文件解析", ",".join(sorted(conf)))
    c.check(conf["myteam"] == derive_master("myteam", "pass1"), "配置文件密钥正确")

    print("\n结果: %d 通过 / %d 失败" % (c.ok, c.bad))
    return 0 if c.bad == 0 else 1


def run_check(args):
    print("=== Vela server 环境自检 ===")
    c = Checker()
    py = sys.version_info
    c.check(py >= (3, 6), "Python 版本 >= 3.6", "%d.%d.%d" % py[:3])
    c.check(platform.system() != "", "操作系统", "%s %s" % (platform.system(), platform.release()))

    conf = {}
    try:
        conf = load_conf(args.conf, args.group)
        c.check(True, "配置文件可读", "%d 个组" % len(conf))
    except SystemExit as e:
        c.check(False, "配置文件", str(e))

    # 端口可用性
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try:
        s.bind((args.host, args.port))
        c.check(True, "UDP 端口可绑定", "%s:%d" % (args.host, args.port))
    except OSError as e:
        if getattr(e, "errno", None) in (98, 48, 10048):
            # 端口已被占用：若本机服务已在运行，这是正常现象
            c.check(True, "UDP 端口", "已被占用（服务可能正在运行，属正常）")
        else:
            c.check(False, "UDP 端口可绑定", str(e))
    finally:
        s.close()

    if args.log_file:
        d = os.path.dirname(os.path.abspath(args.log_file)) or "."
        try:
            os.makedirs(d, exist_ok=True)
            with open(args.log_file, "a", encoding="utf-8") as f:
                f.write("")
            c.check(True, "日志文件可写", args.log_file)
        except OSError as e:
            c.check(False, "日志文件可写", str(e))

    c.check(secrets is not None, "安全随机源可用", "secrets/os.urandom")
    print("\n结果: %d 通过 / %d 失败" % (c.ok, c.bad))
    if c.bad:
        print("\n提示：1) 端口被占用就换 --port；2) 组没配置就用 --conf 或 --group 组名:密码")
    return 0 if c.bad == 0 else 1


# --------------------------------------------------------------------------- #
# 本机日志页（可选，默认只绑 127.0.0.1）
# --------------------------------------------------------------------------- #
class LogBuffer(logging.Handler):
    def __init__(self, cap=400):
        logging.Handler.__init__(self)
        self.cap = cap
        self.lines = []
        self.lock = threading.Lock()

    def emit(self, record):
        try:
            msg = self.format(record)
        except Exception:
            msg = record.getMessage()
        with self.lock:
            self.lines.append(msg)
            if len(self.lines) > self.cap:
                del self.lines[:len(self.lines) - self.cap]

    def dump(self):
        with self.lock:
            return list(self.lines)


def start_http_log(bind, srv, buf):
    from http.server import BaseHTTPRequestHandler, HTTPServer

    host, _, port = bind.partition(":")
    port = int(port or "8081")

    class H(BaseHTTPRequestHandler):
        def log_message(self, *a):
            pass

        def do_GET(self):
            if self.path.startswith("/stats"):
                body = ("%s\n%s\n" % (srv.stats_line(), json.dumps(srv.stat))).encode()
                self.send_response(200)
                self.send_header("Content-Type", "text/plain; charset=utf-8")
                self.end_headers()
                self.wfile.write(body)
                return
            lines = buf.dump()
            html = ["<html><head><meta charset='utf-8'><title>Vela server log</title>",
                    "<style>body{background:#111;color:#ddd;font:12px/1.5 Consolas,monospace}"
                    "pre{white-space:pre-wrap}</style></head><body>",
                    "<h3>Vela v%s &nbsp; %s</h3>" % (VERSION, srv.stats_line()),
                    "<pre>"]
            for ln in lines:
                esc = ln.replace("&", "&amp;").replace("<", "&lt;")
                html.append(esc)
            html.append("</pre><p><a href='/stats' style='color:#6cf'>/stats</a> "
                        "| 自动刷新 3s</p></body></html>")
            body = "\n".join(html).encode("utf-8")
            self.send_response(200)
            self.send_header("Content-Type", "text/html; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)

    httpd = HTTPServer((host, port), H)
    t = threading.Thread(target=httpd.serve_forever, name="http-log", daemon=True)
    t.start()
    log.info("log page on http://%s:%d/ (loopback only)", host, port)


# --------------------------------------------------------------------------- #
# main
# --------------------------------------------------------------------------- #
def build_parser():
    p = argparse.ArgumentParser(description="Vela server v%s" % VERSION)
    p.add_argument("--host", default="0.0.0.0")
    p.add_argument("--port", type=int, default=9528)
    p.add_argument("--conf", default=None, help="组配置文件，每行 组名=密码")
    p.add_argument("--group", action="append", help="组名:密码（可重复）")
    p.add_argument("--log-file", default=None)
    p.add_argument("--log-level", default="INFO",
                   choices=["DEBUG", "INFO", "WARNING", "ERROR"])
    p.add_argument("--stats-interval", type=int, default=30)
    p.add_argument("--http-log", default=None, help="如 127.0.0.1:8081（只绑本机）")
    p.add_argument("--nat-port", type=int, default=0, help="额外的 NAT 探测端口（如 9529），0=不开")
    p.add_argument("--rate", type=float, default=60.0, help="每 IP 每秒包数")
    p.add_argument("--burst", type=float, default=120.0)
    p.add_argument("-v", "--verbose", action="store_true")
    p.add_argument("--selftest", action="store_true")
    p.add_argument("--check", action="store_true")
    p.add_argument("--version", action="store_true")
    return p


def setup_logging(args):
    lvl = getattr(logging, args.log_level.upper(), logging.INFO)
    if args.verbose and lvl > logging.DEBUG:
        lvl = logging.DEBUG
    fmt = logging.Formatter("%(asctime)s %(levelname)-5s %(message)s", "%Y-%m-%d %H:%M:%S")
    root = logging.getLogger()
    root.setLevel(lvl)
    sh = logging.StreamHandler(sys.stdout)
    sh.setFormatter(fmt)
    root.addHandler(sh)
    if args.log_file:
        d = os.path.dirname(os.path.abspath(args.log_file))
        if d and not os.path.isdir(d):
            os.makedirs(d, exist_ok=True)
        fh = logging.handlers.RotatingFileHandler(
            args.log_file, maxBytes=5 * 1024 * 1024, backupCount=3, encoding="utf-8")
        fh.setFormatter(fmt)
        root.addHandler(fh)
    return root


def main(argv=None):
    args = build_parser().parse_args(argv)

    if args.version:
        print("Vela server %s (proto %d) python %s" % (VERSION, PROTO, platform.python_version()))
        return 0
    if args.selftest:
        return run_selftest(args)
    if args.check:
        setup_logging(args)
        return run_check(args)

    setup_logging(args)
    if not getattr(args, "conf", None) and not getattr(args, "group", None):
        print("错误：至少要用 --conf 或 --group 配置一个组的密码。")
        print("例： python vela_server.py --group myteam:你的密码 --port 9528")
        return 2

    conf = load_conf(args.conf, args.group)
    if not conf:
        print("错误：没有解析出任何组。")
        return 2
    log.info("groups loaded: %s", ", ".join(sorted(conf)))

    if sys.platform == "win32":
        try:
            asyncio.set_event_loop_policy(asyncio.WindowsSelectorEventLoopPolicy())
        except Exception:
            pass

    loop = asyncio.new_event_loop()
    asyncio.set_event_loop(loop)

    async def run():
        transport, srv = await loop.create_datagram_endpoint(
            lambda: Server(conf, args), local_addr=(args.host, args.port))
        if getattr(args, "nat_port", 0):
            try:
                await loop.create_datagram_endpoint(
                    NatEcho, local_addr=(args.host, args.nat_port))
                log.info("NAT 探测端口已开启: udp/%d", args.nat_port)
            except OSError as e:
                log.warning("NAT 探测端口 %d 开启失败: %s", args.nat_port, e)
        buf = None
        if args.http_log:
            buf = LogBuffer()
            buf.setFormatter(logging.Formatter("%(asctime)s %(levelname)-5s %(message)s",
                                               "%H:%M:%S"))
            logging.getLogger().addHandler(buf)
            try:
                start_http_log(args.http_log, srv, buf)
            except OSError as e:
                log.error("日志页启动失败: %s", e)

        stop = loop.create_future()

        def _stop(*_a):
            if not stop.done():
                stop.set_result(None)

        for sig in (getattr(signal, "SIGINT", None), getattr(signal, "SIGTERM", None)):
            if sig is None:
                continue
            try:
                loop.add_signal_handler(sig, _stop)
            except (NotImplementedError, RuntimeError, AttributeError):
                pass
        try:
            signal.signal(signal.SIGINT, lambda *a: _stop())
        except Exception:
            pass

        async def ticker():
            while True:
                await asyncio.sleep(max(5, args.stats_interval))
                srv.janitor()
                log.info(srv.stats_line())

        t = loop.create_task(ticker())
        try:
            await stop
        finally:
            t.cancel()
            log.info("shutting down: %s", srv.stats_line())
            transport.close()

    try:
        loop.run_until_complete(run())
    except KeyboardInterrupt:
        log.info("interrupted")
    finally:
        loop.close()
    return 0


if __name__ == "__main__":
    sys.exit(main())
