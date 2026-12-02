# -*- coding: utf-8 -*-
"""中转探测帧类型保真测试：A 发 T_PROBE 给 B，B 应收到 T_PROBE（而不是 T_DATA）。

用法： python test_probe_relay.py
"""
import os
import socket
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import selftest as st   # noqa: E402
import vela_server as vs  # noqa: E402

PORT = 9540
GROUP = "probe"
PASS = "probepass"


def boot():
    cmd = [sys.executable, os.path.join(HERE, "vela_server.py"),
           "--port", str(PORT), "--group", "%s:%s" % (GROUP, PASS), "--log-level", "WARNING"]
    p = subprocess.Popen(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    st.wait_server(PORT)
    return p


def main():
    srv = boot()
    ok = 0
    fail = 0

    def ck(cond, name, detail=""):
        nonlocal ok, fail
        if cond:
            ok += 1
            print("[  OK  ] %s %s" % (name, detail))
        else:
            fail += 1
            print("[ FAIL ] %s %s" % (name, detail))

    try:
        a = st.Client(PORT, GROUP, PASS, b"\x02\x00\x00\x00\x00\x0a", socket.inet_aton("192.168.30.2"))
        b = st.Client(PORT, GROUP, PASS, b"\x02\x00\x00\x00\x00\x0b", socket.inet_aton("192.168.30.3"))
        ck(a.hello() is not None, "A HELLO")
        ck(a.auth() is not None, "A AUTH")
        ck(b.hello() is not None, "B HELLO")
        ck(b.auth() is not None, "B AUTH")

        # B 会先收到 A 加入触发的成员表推送，清掉
        for c in (a, b):
            while c.recv(vs.T_MEMBERS, 0.3):
                pass

        # A 发一个探测帧，目标 MAC = B
        a.send(vs.T_PROBE, b"\x11" * 8, src=a.mac, dst=b.mac)
        got = b.recv(vs.T_PROBE, 1.5)
        ck(got is not None, "B 收到 T_PROBE（类型保真）")

        # B 回 T_PROBE_ACK 给服务器，A 应收到 T_PROBE_ACK
        b.send(vs.T_PROBE_ACK, b"\x22" * 8, src=b.mac, dst=a.mac)
        back = a.recv(vs.T_PROBE_ACK, 1.5)
        ck(back is not None, "A 收到 T_PROBE_ACK（反向类型保真）")

        # 中转必须逐字节保留头部：客户端 HMAC 覆盖含 ts 的头部，改写任何字段都会验签失败
        fixed_ts = 0x1122334455667788
        payload = b"\x33" * 16
        raw = vs.HDR.pack(vs.MAGIC, vs.PROTO, vs.T_DATA, 0, a.mac, b.mac,
                          4242, fixed_ts, len(payload)) + payload
        a.send_raw(raw)
        got_raw = None
        import time as _t
        end = _t.time() + 1.5
        while _t.time() < end:
            try:
                data, _ = b.sock.recvfrom(65535)
            except Exception:
                break
            if len(data) >= vs.HDR.size:
                m, v, t, f, ss, dd, q, ts, l = vs.HDR.unpack_from(data, 0)
                if m == vs.MAGIC and t == vs.T_DATA and q == 4242:
                    got_raw = (ts, f, ss, dd, data[vs.HDR.size:vs.HDR.size + l])
                    break
        ck(got_raw is not None, "B 收到中转的数据帧")
        if got_raw is not None:
            ck(got_raw[0] == fixed_ts, "中转保留原始时间戳（HMAC 才有效）", "ts=%d" % got_raw[0])
            ck(got_raw[4] == payload, "中转保留原始载荷")
            ck(got_raw[2] == a.mac and got_raw[3] == b.mac, "中转保留 src/dst")
    finally:
        srv.terminate()
        try:
            srv.wait(timeout=3)
        except Exception:
            srv.kill()

    print("结果: %d 通过 / %d 失败" % (ok, fail))
    return 0 if fail == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
