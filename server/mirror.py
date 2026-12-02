#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Vela 更新镜像（mirror）
========================

把 GitHub Releases 上的更新包，用你自己的服务器转一份出来，解决国内
直连 GitHub 下载超时的问题。只代理 Vela 这一个仓库的资源，不是通用代理。

用法：
    python3 mirror.py                       # 监听 0.0.0.0:8080
    python3 mirror.py --port 8080 --cache-dir /opt/vela-mirror/cache
    python3 mirror.py --selftest            # 离线自检，不联网

对外接口：
    GET /health                            健康检查
    GET /update.json                       取最新版本的更新清单，并把其中的
                                           url 改写成指向本镜像
    GET /dl/<版本>/<文件名>                 下载某个版本的资源
    GET /https://github.com/...            通用路径代理（只放行 Vela 的产物）

客户端配置（vela.prefs 里加一行）：
    mirror=http://你的服务器:8080
之后「检查更新」与下载都会走这个镜像；SHA-256 仍按官方清单校验，
镜像篡改会被客户端拒绝。
"""

import argparse
import hashlib
import json
import os
import sys
import time
import threading
import socketserver
import urllib.error
import urllib.parse
import urllib.request
try:
    from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
except ImportError:  # Python 3.6（CentOS 7 默认）没有 ThreadingHTTPServer
    import socketserver
    from http.server import BaseHTTPRequestHandler, HTTPServer

    class ThreadingHTTPServer(socketserver.ThreadingMixIn, HTTPServer):
        daemon_threads = True
        allow_reuse_address = True

VERSION = "1.0.2"

REPO = "NSmuying/Vela"
GITHUB_HOST = "github.com"
ASSET_PATH_PREFIX = "/%s/releases/download/" % REPO
LATEST_JSON = "/%s/releases/latest/download/update.json" % REPO

# 只允许下载这些文件名，避免镜像被当成通用代理滥用
ALLOWED_FILES = {
    "Vela.exe",
    "Vela-win64.zip",
    "Vela-server.zip",
    "SHA256SUMS.txt",
    "update.json",
}

MAX_BYTES = 200 * 1024 * 1024          # 单文件上限 200 MB
TTL_IMMUTABLE = 7 * 24 * 3600          # 版本化资源：7 天
TTL_JSON = 600                         # update.json：10 分钟
REDIRECT_LIMIT = 5

_cache_lock = threading.Lock()


class MirrorServer(ThreadingHTTPServer):
    """跳过 getfqdn（精简版 Python 可能缺少 idna 编解码器）。"""

    daemon_threads = True

    def server_bind(self):
        socketserver.TCPServer.server_bind(self)
        host, port = self.server_address[:2]
        self.server_name = host
        self.server_port = port


# --------------------------------------------------------------------------- #
# 纯函数：便于自检
# --------------------------------------------------------------------------- #
def allowed_asset_name(name):
    """文件名是否在白名单内。"""
    return name in ALLOWED_FILES


def parse_asset_url(url):
    """把 https://github.com/<repo>/releases/download/<ver>/<file> 拆成 (ver, file)。

    不符合形状返回 (None, None)。
    """
    try:
        p = urllib.parse.urlsplit(url)
    except Exception:
        return None, None
    if p.scheme not in ("http", "https"):
        return None, None
    if p.netloc != GITHUB_HOST:
        return None, None
    if not p.path.startswith(ASSET_PATH_PREFIX):
        return None, None
    rest = p.path[len(ASSET_PATH_PREFIX):]
    parts = [x for x in rest.split("/") if x]
    if len(parts) != 2:
        return None, None
    ver, name = parts[0], parts[1]
    if not allowed_asset_name(name):
        return None, None
    if not ver or "/" in ver or ".." in ver:
        return None, None
    return ver, name


def is_allowed_upstream(url):
    """重定向链上的每一跳都要过这一关。"""
    ver, name = parse_asset_url(url)
    if ver:
        return True
    try:
        p = urllib.parse.urlsplit(url)
    except Exception:
        return False
    # GitHub 会把资源重定向到 objects.githubusercontent.com/<id>?...
    if p.netloc.endswith("githubusercontent.com"):
        return True
    if p.netloc == GITHUB_HOST and p.path == LATEST_JSON:
        return True
    return False


def cache_key(url):
    return hashlib.sha1(url.encode("utf-8")).hexdigest()


def rewrite_update_json(raw, base_url):
    """把 update.json 里的 url 改写成镜像地址；失败原样返回。"""
    try:
        data = json.loads(raw.decode("utf-8"))
    except Exception:
        return raw
    url = data.get("url", "")
    ver, name = parse_asset_url(url)
    if ver and name:
        data["url"] = "%s/dl/%s/%s" % (base_url.rstrip("/"), ver, name)
        data["mirror"] = base_url
    return json.dumps(data, ensure_ascii=False, indent=2).encode("utf-8")


# --------------------------------------------------------------------------- #
# 下载与缓存
# --------------------------------------------------------------------------- #
def fetch_upstream(url, timeout=30):
    """手动跟随重定向，逐跳校验；返回 (data, content_type)。"""
    class NoRedirect(urllib.request.HTTPRedirectHandler):
        def redirect_request(self, req, fp, code, msg, headers, newurl):
            return None

    opener = urllib.request.build_opener(NoRedirect)
    cur = url
    for _ in range(REDIRECT_LIMIT + 1):
        if not is_allowed_upstream(cur):
            raise ValueError("不允许的地址：%s" % cur)
        req = urllib.request.Request(cur, headers={"User-Agent": "vela-mirror/%s" % VERSION})
        try:
            resp = opener.open(req, timeout=timeout)
        except urllib.error.HTTPError as e:
            if e.code in (301, 302, 303, 307, 308):
                nxt = e.headers.get("Location")
                if not nxt:
                    raise
                cur = urllib.parse.urljoin(cur, nxt)
                continue
            raise
        with resp:
            ctype = resp.headers.get("Content-Type", "application/octet-stream")
            length = resp.headers.get("Content-Length")
            if length and int(length) > MAX_BYTES:
                raise ValueError("文件过大：%s" % length)
            chunks, got = [], 0
            while True:
                b = resp.read(65536)
                if not b:
                    break
                got += len(b)
                if got > MAX_BYTES:
                    raise ValueError("文件超过上限")
                chunks.append(b)
            return b"".join(chunks), ctype
    raise ValueError("重定向次数过多")


def cache_get(path, ttl):
    try:
        st = os.stat(path)
    except OSError:
        return None
    if time.time() - st.st_mtime > ttl:
        return None
    with open(path, "rb") as f:
        return f.read()


def cache_put(path, data):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    tmp = path + ".tmp"
    with open(tmp, "wb") as f:
        f.write(data)
    os.replace(tmp, path)


# --------------------------------------------------------------------------- #
# HTTP 处理
# --------------------------------------------------------------------------- #
class Handler(BaseHTTPRequestHandler):
    server_version = "VelaMirror/" + VERSION
    protocol_version = "HTTP/1.1"

    cache_dir = "/opt/vela-mirror/cache"
    local_dir = "/opt/vela-mirror/local"
    verbose = False

    # ---- 工具 ----
    def _base(self):
        host = self.headers.get("Host") or "127.0.0.1"
        return "http://%s" % host

    def _send(self, code, body, ctype="application/json; charset=utf-8", extra=None):
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store" if code != 200 else "public, max-age=600")
        for k, v in (extra or {}).items():
            self.send_header(k, v)
        self.end_headers()
        if self.command != "HEAD":
            self.wfile.write(body)

    def _json(self, code, obj):
        self._send(code, json.dumps(obj, ensure_ascii=False).encode("utf-8"))

    def log_message(self, fmt, *args):
        if self.verbose:
            sys.stderr.write("%s - %s\n" % (self.address_string(), fmt % args))

    # ---- 路由 ----
    def do_HEAD(self):
        self.do_GET()

    def do_GET(self):
        try:
            path = urllib.parse.urlsplit(self.path).path
            if path == "/health":
                return self._json(200, {"ok": True, "version": VERSION, "repo": REPO})
            if path == "/update.json":
                return self._update_json()
            if path.startswith("/dl/"):
                return self._dl(path)
            if path.startswith("/http://") or path.startswith("/https://"):
                return self._passthrough(self.path[1:])
            return self._json(404, {"error": "not found", "hint": "见 /health 与 /update.json"})
        except ValueError as e:
            return self._json(403, {"error": str(e)})
        except Exception as e:
            sys.stderr.write("error: %r\n" % (e,))
            return self._json(502, {"error": "upstream failed", "detail": str(e)})

    # ---- 具体接口 ----
    def _update_json(self):
        local = os.path.join(Handler.local_dir, "update.json")
        if os.path.isfile(local):
            with open(local, "rb") as f:
                data = f.read()
            if data.strip():
                body = rewrite_update_json(data, self._base())
                return self._send(200, body)
        upstream = "https://%s%s" % (GITHUB_HOST, LATEST_JSON)
        ck = os.path.join(self.cache_dir, cache_key(upstream) + ".json")
        data = cache_get(ck, TTL_JSON)
        if data is None:
            data, _ = fetch_upstream(upstream)
            body = rewrite_update_json(data, self._base())
            cache_put(ck, body)
        else:
            body = rewrite_update_json(data, self._base())
        self._send(200, body)

    def _dl(self, path):
        rest = path[len("/dl/"):]
        if rest.startswith("latest/"):
            name = rest[len("latest/"):]
            if not allowed_asset_name(name):
                return self._json(403, {"error": "不允许的文件"})
            local = os.path.join(Handler.local_dir, name)
            if os.path.isfile(local):
                return self._serve_file(local)
            return self._json(404, {"error": "本地还没有这个文件", "hint": "把 " + name + " 放到 " + Handler.local_dir})

        parts = [x for x in rest.split("/") if x]
        if len(parts) != 2:
            return self._json(400, {"error": "格式应为 /dl/<版本>/<文件名>"})
        ver, name = parts
        if not allowed_asset_name(name) or ".." in ver:
            return self._json(403, {"error": "不允许的文件"})
        upstream = "https://%s%s%s/%s" % (GITHUB_HOST, ASSET_PATH_PREFIX, ver, name)
        self._passthrough(upstream)

    def _serve_file(self, path):
        try:
            size = os.path.getsize(path)
            self.send_response(200)
            self.send_header("Content-Type", "application/octet-stream")
            self.send_header("Content-Length", str(size))
            self.end_headers()
            with open(path, "rb") as f:
                while True:
                    chunk = f.read(64 * 1024)
                    if not chunk:
                        break
                    self.wfile.write(chunk)
        except (BrokenPipeError, ConnectionResetError):
            pass

    def _passthrough(self, upstream):
        ver, name = parse_asset_url(upstream)
        ttl = TTL_IMMUTABLE if ver else TTL_JSON
        ck = os.path.join(self.cache_dir, cache_key(upstream))
        with _cache_lock:
            data = cache_get(ck, ttl)
        if data is None:
            data, ctype = fetch_upstream(upstream)
            with _cache_lock:
                cache_put(ck, data)
        else:
            ctype = "application/octet-stream"
            if name and name.endswith(".exe"):
                ctype = "application/vnd.microsoft.portable-executable"
            elif name and name.endswith(".zip"):
                ctype = "application/zip"
            elif name and name.endswith(".txt"):
                ctype = "text/plain; charset=utf-8"
        if name == "update.json":
            data = rewrite_update_json(data, self._base())
            ctype = "application/json; charset=utf-8"
        self._send(200, data, ctype, {"X-Vela-Mirror": VERSION})


# --------------------------------------------------------------------------- #
# 自检
# --------------------------------------------------------------------------- #
def selftest():
    ok = 0
    fail = 0

    def check(name, cond):
        nonlocal ok, fail
        if cond:
            ok += 1
            print("[ OK ] " + name)
        else:
            fail += 1
            print("[FAIL] " + name)

    u = "https://github.com/NSmuying/Vela/releases/download/v1.2.2/Vela.exe"
    check("解析版本与文件名", parse_asset_url(u) == ("v1.2.2", "Vela.exe"))
    check("拒绝别的仓库",
          parse_asset_url("https://github.com/foo/bar/releases/download/v1/Vela.exe") == (None, None))
    check("拒绝非白名单文件",
          parse_asset_url("https://github.com/NSmuying/Vela/releases/download/v1/evil.exe") == (None, None))
    check("拒绝路径穿越",
          parse_asset_url("https://github.com/NSmuying/Vela/releases/download/../../x/Vela.exe") == (None, None))
    check("放行 GitHub 重定向目标",
          is_allowed_upstream("https://objects.githubusercontent.com/github-production-release-asset/1"))
    check("拒绝任意站点", not is_allowed_upstream("https://example.com/x.exe"))
    check("update.json 放行", is_allowed_upstream("https://github.com" + LATEST_JSON))

    raw = json.dumps({"version": "1.2.2", "url": u, "sha256": "ab" * 32}).encode()
    out = json.loads(rewrite_update_json(raw, "http://1.2.3.4:8080").decode())
    check("update.json 改写成镜像地址", out["url"] == "http://1.2.3.4:8080/dl/v1.2.2/Vela.exe")
    check("保留 sha256", out["sha256"] == "ab" * 32)
    check("非法 JSON 原样返回", rewrite_update_json(b"not json", "http://x") == b"not json")
    check("缓存键稳定", cache_key(u) == cache_key(u) and len(cache_key(u)) == 40)

    # 真实 HTTP 冒烟；精简版 Python 可能缺 idna 编码器，此时跳过
    import tempfile
    Handler.cache_dir = tempfile.mkdtemp(prefix="vela-mirror-")
    srv = None
    try:
        srv = MirrorServer(("127.0.0.1", 0), Handler)
        port = srv.server_address[1]
        threading.Thread(target=srv.serve_forever, daemon=True).start()

        with urllib.request.urlopen("http://127.0.0.1:%d/health" % port, timeout=5) as r:
            body = json.loads(r.read().decode())
        check("/health 返回 ok", body.get("ok") is True and body.get("version") == VERSION)

        try:
            urllib.request.urlopen("http://127.0.0.1:%d/nope" % port, timeout=5)
            check("未知路径返回 404", False)
        except urllib.error.HTTPError as e:
            check("未知路径返回 404", e.code == 404)
    except LookupError:
        print("[SKIP] 本机 Python 缺少 idna 编码器，跳过 HTTP 冒烟（Linux 上正常）")
    finally:
        if srv is not None:
            srv.shutdown()
            srv.server_close()

    print("")
    print("结果：%d 通过 / %d 失败" % (ok, fail))
    return 0 if fail == 0 else 1


# --------------------------------------------------------------------------- #
def main():
    ap = argparse.ArgumentParser(description="Vela 更新镜像")
    ap.add_argument("--host", default="0.0.0.0")
    ap.add_argument("--port", type=int, default=8080)
    ap.add_argument("--cache-dir", default="/opt/vela-mirror/cache")
    ap.add_argument("--local-dir", default="/opt/vela-mirror/local",
                    help="本地发布目录：放 update.json 与 Vela.exe，优先于上游")
    ap.add_argument("-v", "--verbose", action="store_true")
    ap.add_argument("--selftest", action="store_true")
    ap.add_argument("--version", action="store_true")
    a = ap.parse_args()

    if a.version:
        print("vela-mirror %s (repo %s)" % (VERSION, REPO))
        return 0
    if a.selftest:
        return selftest()

    Handler.cache_dir = a.cache_dir
    Handler.local_dir = a.local_dir
    Handler.verbose = a.verbose
    os.makedirs(a.cache_dir, exist_ok=True)
    os.makedirs(a.local_dir, exist_ok=True)
    srv = MirrorServer((a.host, a.port), Handler)
    sys.stderr.write("vela-mirror %s listening on %s:%d  cache=%s\n"
                     % (VERSION, a.host, a.port, a.cache_dir))
    logging.info("local dir: %s", a.local_dir)
    try:
        srv.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        srv.server_close()
    return 0


if __name__ == "__main__":
    sys.exit(main())
