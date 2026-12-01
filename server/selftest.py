#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Vela 服务器协议自测 v2：起一个真服务器子进程，用真 UDP 跑完整握手。

    python selftest.py            # 默认端口 19528
"""

import hashlib
import hmac
import os
import random
import socket
import struct
import subprocess
import sys
# ---- 控制台编码兜底（Windows 的 cp936/cp1252 控制台打印中文会 UnicodeEncodeError）----
try:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    if hasattr(sys.stderr, "reconfigure"):
        sys.stderr.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass

import time

HDR = struct.Struct("<4sBBH6s6sIQH")
MAGIC = b"VELA"
PROTO = 2

T_HELLO, T_CHALLENGE, T_AUTH, T_AUTH_OK, T_AUTH_FAIL = 1, 2, 3, 4, 5
T_ECHO, T_ECHO_ACK, T_MEMBERS, T_DATA, T_BYE = 6, 7, 8, 9, 10
BROADCAST = b"\xff" * 6

S_OK, S_VIP_CONFLICT, S_BAD_PROOF, S_NO_GROUP, S_NEED_AUTH = 0, 2, 3, 4, 5

_pass, _fail = 0, 0


def ck(cond, name, detail=""):
    global _pass, _fail
    if cond:
        _pass += 1
        print("  [PASS] %s %s" % (name, detail))
    else:
        _fail += 1
        print("  [FAIL] %s %s" % (name, detail))
    return cond


def derive_master(group, password):
    return hashlib.sha256(("vela|v2|" + group + "|" + password).encode("utf-8")).digest()


class Client(object):
    def __init__(self, port, group, password, mac, vip):
        self.addr = ("127.0.0.1", port)
        self.sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        self.sock.bind(("127.0.0.1", 0))
        self.sock.settimeout(1.5)
        self.seq = 0
        self.group = group
        self.master = derive_master(group, password)
        self.mac = mac
        self.vip = vip
        self.nonce_c = os.urandom(16)
        self.nonce_s = None
        self.cookie = None

    def send(self, typ, payload, src=None, dst=None):
        src = src or b"\x00" * 6
        dst = dst or b"\x00" * 6
        self.seq = (self.seq + 1) & 0xFFFFFFFF
        pkt = HDR.pack(MAGIC, PROTO, typ, 0, src, dst, self.seq,
                       int(time.time() * 1000) & 0xFFFFFFFFFFFFFFFF, len(payload)) + payload
        self.sock.sendto(pkt, self.addr)

    def send_raw(self, raw):
        self.sock.sendto(raw, self.addr)

    def send_seq(self, typ, payload, seq, src, dst):
        pkt = HDR.pack(MAGIC, PROTO, typ, 0, src, dst, seq,
                       int(time.time() * 1000) & 0xFFFFFFFFFFFFFFFF, len(payload)) + payload
        self.sock.sendto(pkt, self.addr)

    def recv(self, want=None, timeout=1.5):
        end = time.time() + timeout
        while time.time() < end:
            try:
                data, _ = self.sock.recvfrom(65535)
            except socket.timeout:
                return None
            if len(data) < HDR.size:
                continue
            magic, ver, typ, flags, src, dst, seq, ts, plen = HDR.unpack_from(data, 0)
            if magic != MAGIC:
                continue
            if want is None or typ == want:
                return typ, data[HDR.size:HDR.size + plen]
        return None

    def hello(self):
        g = self.group.encode("utf-8")
        self.send(T_HELLO, self.nonce_c + bytes([len(g)]) + g)
        r = self.recv(T_CHALLENGE)
        if not r:
            return None
        p = r[1]
        if len(p) < 40:
            return None
        self.nonce_s, self.cookie = p[16:32], p[32:40]
        return p

    def auth(self, password=None, mac=None, vip=None, group=None):
        group = group or self.group
        mac = mac or self.mac
        vip = vip or self.vip
        master = derive_master(group, password) if password is not None else self.master
        if self.nonce_s is None:
            if not self.hello():
                return None
        proof = hmac.new(master, digestmod=hashlib.sha256)
        proof.update(b"auth|2|")
        proof.update(self.nonce_c + self.nonce_s + self.cookie + mac + vip + group.encode("utf-8"))
        g = group.encode("utf-8")
        payload = mac + vip + bytes([len(g)]) + g + proof.digest() + \
            self.nonce_c + self.nonce_s + self.cookie
        self.send(T_AUTH, payload, src=mac)
        r = self.recv()
        if r is None:
            return None
        typ, p = r
        if typ == T_AUTH_OK:
            return ("ok", p[0], p[2:6], struct.unpack("<H", p[6:8])[0]) if len(p) >= 8 else ("ok", -1, None, 0)
        if typ == T_AUTH_FAIL:
            return ("fail", p[0], None, 0)
        return ("other", typ, None, 0)

    def echo(self, nonce=8):
        self.send(T_ECHO, nonce, src=self.mac)
        return self.recv(T_ECHO_ACK, timeout=1.0)

    def members(self, timeout=1.5):
        r = self.recv(T_MEMBERS, timeout=timeout)
        if not r:
            return None
        p = r[1]
        n = p[0]
        out = []
        off = 1
        for _ in range(n):
            if off + 16 > len(p):
                break
            mac = p[off:off + 6]
            vip = p[off + 6:off + 10]
            ip = p[off + 10:off + 14]
            port = struct.unpack("<H", p[off + 14:off + 16])[0]
            out.append((mac, vip, ip, port))
            off += 16
        return out

    def data(self, payload, dst=BROADCAST):
        self.send(T_DATA, payload, src=self.mac, dst=dst)

    def close(self):
        try:
            self.send(T_BYE, b"", src=self.mac)
        except Exception:
            pass
        self.sock.close()


def wait_server(port, timeout=6.0):
    end = time.time() + timeout
    probe = Client(port, "Test", "pw", b"\x02" + b"\x00" * 5, b"\xc0\xa8\x07\x63")
    try:
        while time.time() < end:
            try:
                if probe.hello():
                    return True
            except Exception:
                pass
            time.sleep(0.15)
        return False
    finally:
        probe.close()


def main():
    port = int(sys.argv[1]) if len(sys.argv) > 1 else 19528
    here = os.path.dirname(os.path.abspath(__file__))
    script = os.path.join(here, "vela_server.py")
    env = dict(os.environ)
    env["PYTHONIOENCODING"] = "utf-8"
    proc = subprocess.Popen(
        [sys.executable, script, "--host", "127.0.0.1", "--port", str(port),
         "--group", "Test:pw", "--group", "Other:pw2", "--log-level", "WARNING"],
        cwd=here, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    try:
        print("=== Vela 协议自测 v2（真 UDP / 真服务器）===")
        ck(wait_server(port), "服务器启动并应答 HELLO")

        a = Client(port, "Test", "pw", b"\x02" + b"\x11" * 5, b"\xc0\xa8\x07\x02")
        b = Client(port, "Test", "pw", b"\x02" + b"\x22" * 5, b"\xc0\xa8\x07\x03")

        p = a.hello()
        ck(p is not None and len(p) >= 40, "HELLO → CHALLENGE", "len=%s" % (len(p) if p else 0))
        ck(p is not None and p[0:16] == a.nonce_c, "CHALLENGE 回显 my nonce（防伪造应答）")
        ck(p is not None and len(p[32:40]) == 8, "CHALLENGE 带 cookie")

        r = a.auth(password="wrong")
        ck(r is not None and r[0] == "fail" and r[1] == S_BAD_PROOF, "错密码被拒", str(r))

        r = a.auth()
        ck(r is not None and r[0] == "ok" and r[1] == S_OK, "正确密码通过认证", str(r))
        ck(r is not None and r[2] == b"\x7f\x00\x00\x01", "AUTH_OK 回显观察到我的 IP", str(r[2] if r else None))
        ck(r is not None and r[3] > 0, "AUTH_OK 回显我的端口", str(r[3] if r else None))

        m0 = a.members(timeout=1.0)
        ck(m0 == [], "服务器主动推送成员表（此刻为空）", str(m0))

        e = a.echo(b"12345678")
        ck(e is not None and e[1] == b"12345678", "ECHO → ECHO_ACK（连接可用性证明）")

        r = b.auth()
        ck(r is not None and r[0] == "ok", "B 加入成功")
        ma = b.members()
        ck(ma is not None and len(ma) == 1, "B 看到 A", "n=%s" % (len(ma) if ma else None))
        if ma:
            ck(ma[0][0] == a.mac, "成员 MAC 正确")
            ck(ma[0][1] == a.vip, "成员 VIP 正确")
            ck(ma[0][3] > 0, "成员端口有效", str(ma[0][3]))
        ma2 = a.members()
        ck(ma2 is not None and len(ma2) == 1, "B 上线后 A 收到成员表更新", "n=%s" % (len(ma2) if ma2 else None))

        # 私有 IP 中转
        a.data(b"HELLO-FROM-A", dst=b.mac)
        got = b.recv(T_DATA, timeout=1.5)
        ck(got is not None and got[1] == b"HELLO-FROM-A", "单播中转 B 收到原样载荷")

        # 广播中转
        a.data(b"BCAST", dst=BROADCAST)
        got = b.recv(T_DATA, timeout=1.5)
        ck(got is not None and got[1] == b"BCAST", "广播中转 B 收到")

        # 重放：同一个 seq 发两次
        rseq = 900000
        a.send_seq(T_DATA, b"REPLAY", rseq, a.mac, b.mac)
        first = b.recv(T_DATA, timeout=1.2)
        a.send_seq(T_DATA, b"REPLAY", rseq, a.mac, b.mac)
        second = b.recv(T_DATA, timeout=0.8)
        ck(first is not None and first[1] == b"REPLAY", "第一包到达")
        ck(second is None, "同 seq 重放被服务器丢弃")

        # VIP 冲突
        c = Client(port, "Test", "pw", b"\x02" + b"\x33" * 5, a.vip)
        r = c.auth()
        ck(r is not None and r[1] == S_VIP_CONFLICT, "虚拟 IP 冲突被拒", str(r))
        c.close()

        # 未知组：HELLO 阶段就应该被拒（不建任何状态）
        d = Client(port, "NoSuchGroup", "pw", b"\x02" + b"\x44" * 5, b"\xc0\xa8\x07\x09")
        g = d.group.encode("utf-8")
        d.send(T_HELLO, d.nonce_c + bytes([len(g)]) + g)
        rr = d.recv(timeout=1.5)
        ck(rr is not None and rr[0] == T_AUTH_FAIL and rr[1][0] == S_NO_GROUP,
           "未知组在 HELLO 阶段即被拒", str(rr[1][0] if rr else None))
        d.close()

        # 畸形包
        a.send_raw(b"\x00" * 3)
        a.send_raw(os.urandom(2000))
        a.send_raw(MAGIC + b"\xff" * 60)
        r = a.echo(b"afterJunk")
        ck(r is not None and r[1] == b"afterJunk", "垃圾包之后服务器仍正常")

        # 未认证发数据
        z = Client(port, "Test", "pw", b"\x02" + b"\x55" * 5, b"\xc0\xa8\x07\x0a")
        z.send(T_DATA, b"NOPE", src=z.mac, dst=BROADCAST)
        time.sleep(0.3)
        a.close()
        b.close()
        z.close()

        print("\n结果: %d 通过 / %d 失败" % (_pass, _fail))
        return 0 if _fail == 0 else 1
    finally:
        proc.terminate()
        try:
            proc.wait(timeout=3)
        except Exception:
            proc.kill()
        out = proc.stdout.read().decode("utf-8", "replace")
        if _fail:
            print("---- 服务器输出 ----")
            print(out[-4000:])


if __name__ == "__main__":
    sys.exit(main())
