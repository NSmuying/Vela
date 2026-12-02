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
