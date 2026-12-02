using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Vela
{
    public class UpdateInfo
    {
        public string Version = "";
        public string Url = "";
        public string Sha256 = "";
        public string Notes = "";
    }

    /// <summary>检查更新 / 下载 / 自我替换。全部同步执行，调用方放到后台线程里跑。</summary>
    public static class Updater
    {
        const int TimeoutMs = 30000;

        static void EnsureTls()
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }   // TLS 1.2
            catch (Exception) { }
            try { ServicePointManager.Expect100Continue = false; } catch (Exception) { }
        }

        static HttpWebRequest Request(string url) { return Request(url, TimeoutMs); }

        static HttpWebRequest Request(string url, int timeoutMs)
        {
            EnsureTls();
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = timeoutMs;                 // 连不上不会无限等
            req.ReadWriteTimeout = timeoutMs;
            req.AllowAutoRedirect = true;
            req.UserAgent = "Vela/" + Brand.Version;
            // 直连：不走系统代理。国内源都是直连可达的，挂着一个坏代理反而会全部超时。
            try { req.Proxy = null; } catch (Exception) { }
            return req;
        }

        static string GetString(string url) { return GetString(url, TimeoutMs); }

        static string GetString(string url, int timeoutMs)
        {
            var req = Request(url, timeoutMs);
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        public static UpdateInfo Check(string url)
        {
            // 先问 API（小、不吃缓存、最快），再补清单（拿到 sha256）；任一成功即可返回
            UpdateInfo api = null, man = null;
            Exception e1 = null, e2 = null;
            var tried = new System.Collections.Generic.List<string>();
            try { api = TryApiLatest(); } catch (Exception e) { e1 = e; }

            try { man = TryManifest(url, tried, ref e2); } catch (Exception e) { e2 = e; }

            UpdateInfo pick = null;
            if (api != null && man != null) pick = Newer(api.Version, man.Version) ? api : man;
            else if (api != null) pick = api;
            else if (man != null) pick = man;

            if (pick != null)
            {
                // 版本一致时把清单里的 sha256 补上，下载后仍可校验
                if (man != null && pick.Version == man.Version) pick.Sha256 = man.Sha256;
                return pick;
            }

            var last = e2 != null ? e2 : e1;
            throw new Exception("已尝试 " + (tried.Count + 1) + " 个更新地址均失败（" + string.Join("、", tried.ToArray()) + "、GitHub API）：" + FriendlyError(last));
        }

        /// <summary>取 update.json（带时间戳避开 CDN 缓存）。</summary>
        static UpdateInfo TryManifest(string url, System.Collections.Generic.List<string> tried, ref Exception last)
        {
            string buster = url.IndexOf('?') >= 0 ? "&" : "?";
            var urls = new System.Collections.Generic.List<string>();
            foreach (string u in Candidates(url)) urls.Add(u + buster + "t=" + DateTime.UtcNow.Ticks);

            string json = null;
            foreach (string u in urls)
            {
                tried.Add(u);
                try { json = GetString(u, 6000); break; }      // 只是取一个小 json，6 秒足够
                catch (Exception e) { last = e; }
            }
            if (json == null) return null;

            var info = new UpdateInfo();
            info.Version = Grab(json, "version");
            info.Url = Grab(json, "url");
            info.Sha256 = Grab(json, "sha256");
            info.Notes = Grab(json, "notes").Replace("\\n", "\n");
            if (info.Version.Length == 0) return null;
            return info;
        }

        public const string ApiLatestUrl = "https://api.github.com/repos/NSmuying/Vela/releases/latest";

        static UpdateInfo TryApiLatest()
        {
            return ParseApiLatest(GetString(ApiLatestUrl, 6000));
        }

        /// <summary>解析 GitHub API 的 releases/latest 响应（单独公开，便于自测）。</summary>
        public static UpdateInfo ParseApiLatest(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            string tag = Grab(json, "tag_name");
            if (tag.Length == 0) return null;
            string ver = tag.TrimStart('v', 'V');
            if (ver.Length == 0) return null;
            var info = new UpdateInfo();
            info.Version = ver;
            info.Url = "https://github.com/NSmuying/Vela/releases/download/v" + ver + "/Vela.exe";
            info.Notes = "见 CHANGELOG.md";
            return info;
        }

        static string Grab(string json, string key)
        {
            var m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : "";
        }

        /// <summary>返回 a 是否比 b 新（按 x.y.z 数字比较）。</summary>
        public static bool Newer(string a, string b) { return Compare(a, b) > 0; }

        public static int Compare(string a, string b)
        {
            if (a == null) a = "";
            if (b == null) b = "";
            var pa = a.Split('.');
            var pb = b.Split('.');
            int n = Math.Max(pa.Length, pb.Length);
            for (int i = 0; i < n; i++)
            {
                int x = i < pa.Length ? ToInt(pa[i]) : 0;
                int y = i < pb.Length ? ToInt(pb[i]) : 0;
                if (x != y) return x > y ? 1 : -1;
            }
            return 0;
        }

        static int ToInt(string s)
        {
            var m = Regex.Match(s, "^\\d+");
            int v;
            return m.Success && int.TryParse(m.Value, out v) ? v : 0;
        }

        /// <summary>下载并校验 SHA-256。progress(已下载, 总大小) 可为 null。</summary>
        /// <summary>镜像地址：用户在 vela.prefs 里填的优先，否则用构建时注入的默认镜像。</summary>
        public static string EffectiveMirror()
        {
            string m = ClientPrefs.Get("mirror", "");
            if (string.IsNullOrEmpty(m)) m = Brand.DefaultMirror;
            if (m == null) return "";
            return m.Trim().TrimEnd('/');
        }

        /// <summary>把官方地址改写成镜像地址；没配镜像或已经是镜像地址则原样返回。</summary>
        public static string Mirrorize(string url)
        {
            if (string.IsNullOrEmpty(url)) return url;
            if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return url;
            string m = EffectiveMirror();
            if (m.Length == 0) return url;
            if (url.StartsWith(m, StringComparison.OrdinalIgnoreCase)) return url;
            return m + "/" + url;
        }

        /// <summary>公共加速前缀。国内直连 GitHub 经常超时，这些不依赖用户的系统代理设置。</summary>
        static readonly string[] Proxies = new string[]
        {
            "https://ghfast.top/",
            "https://gh-proxy.com/",
            "https://ghproxy.net/"
        };

        /// <summary>用户配置的更新源（留空 = 自动：公共加速 → 官方）。</summary>
        public static string MirrorPref
        {
            get { return ClientPrefs.Get("mirror", ""); }
            set
            {
                string v = (value ?? "").Trim().TrimEnd('/');
                ClientPrefs.Set("mirror", v);
            }
        }

        /// <summary>候选地址：自有镜像 → 公共加速 → 官方，逐个尝试。</summary>
        static System.Collections.Generic.List<string> Candidates(string url)
        {
            var list = new System.Collections.Generic.List<string>();
            if (string.IsNullOrEmpty(url)) return list;

            string m = Mirrorize(url);
            if (!string.IsNullOrEmpty(m) && m != url) list.Add(m);

            bool gh = url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase) ||
                      url.StartsWith("https://raw.githubusercontent.com/", StringComparison.OrdinalIgnoreCase) ||
                      url.StartsWith("https://objects.githubusercontent.com/", StringComparison.OrdinalIgnoreCase);
            if (gh)
            {
                foreach (string p in Proxies)
                {
                    string u = p + url;
                    if (list.IndexOf(u) < 0) list.Add(u);
                }
            }

            if (list.IndexOf(url) < 0) list.Add(url);
            return list;
        }

        /// <summary>把网络异常翻译成用户能照着做的提示。</summary>
        public static string FriendlyError(Exception e)
        {
            var we = e as System.Net.WebException;
            if (we != null)
            {
                if (we.Status == System.Net.WebExceptionStatus.Timeout)
                    return "连接 GitHub 超时。国内网络访问 release 下载地址经常很慢，可以稍后重试，或到 Releases 页面手动下载。";
                if (we.Status == System.Net.WebExceptionStatus.NameResolutionFailure)
                    return "域名解析失败，请检查本机 DNS 或代理设置。";
                if (we.Status == System.Net.WebExceptionStatus.ConnectFailure)
                    return "连接被拒绝或不可达，可能是代理/防火墙拦截。";
                if (we.Response is System.Net.HttpWebResponse)
                    return "服务器返回 " + (int)((System.Net.HttpWebResponse)we.Response).StatusCode + "，请稍后重试。";
            }
            if (e is TimeoutException) return "下载超时，可以稍后重试。";
            return e.Message;
        }

        /// <summary>下载并校验；失败自动重试三次，仍失败返回 false。</summary>
        public static bool Download(string url, string dest, string sha256, Action<long, long> progress, out string err)
        {
            err = null;
            string lastErr = null;
            foreach (string u in Candidates(url))
            {
                for (int attempt = 1; attempt <= 2; attempt++)
                {
                    if (attempt > 1)
                    {
                        if (progress != null) progress(0, -1);   // 通知界面重置进度
                        System.Threading.Thread.Sleep(1000);
                    }
                    string e1;
                    if (TryDownloadOnce(u, dest, sha256, progress, out e1)) return true;
                    lastErr = e1;
                    if (e1 != null && e1.Contains("校验")) { err = e1; return false; }  // 校验失败说明文件本身有问题
                }
                if (progress != null) progress(0, -1);
            }
            err = lastErr;
            return false;
        }

        static bool TryDownloadOnce(string url, string dest, string sha256, Action<long, long> progress, out string err)
        {
            err = null;
            try
            {
                var req = Request(url);
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var src = resp.GetResponseStream())
                using (var fs = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    long total = resp.ContentLength;
                    long got = 0;
                    var buf = new byte[64 * 1024];
                    var sw = Stopwatch.StartNew();
                    while (true)
                    {
                        if (sw.ElapsedMilliseconds > 10 * 60 * 1000) throw new Exception("下载超时");
                        int n = src.Read(buf, 0, buf.Length);
                        if (n <= 0) break;
                        fs.Write(buf, 0, n);
                        got += n;
                        if (progress != null) progress(got, total);
                    }
                }
                if (!string.IsNullOrEmpty(sha256))
                {
                    string gotSha = Sha256(dest);
                    if (!string.Equals(gotSha, sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        err = "下载的文件校验不通过（可能被篡改或下载不完整），已删除";
                        try { File.Delete(dest); } catch (Exception) { }
                        return false;
                    }
                }
                return true;
            }
            catch (Exception e)
            {
                err = FriendlyError(e);
                try { if (File.Exists(dest)) File.Delete(dest); } catch (Exception) { }
                return false;
            }
        }

        public static string Sha256(string path)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var fs = File.OpenRead(path))
            {
                var h = sha.ComputeHash(fs);
                var sb = new StringBuilder();
                foreach (var b in h) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>
        /// 更新并重启：先把当前版本存进版本库（可回退），再把新版本收进版本库，
        /// 最后用改名的方式替换 exe。全程无批处理、无无限重试。
        /// </summary>
        public static bool ApplyAndRestart(string newExe, string newVersion, out string err)
        {
            err = null;
            string ignored;
            VersionStore.BackupCurrent(out ignored);                       // 旧版本留底
            VersionStore.Import(newExe, newVersion, "从更新下载", out ignored);
            return ExeSwap.ReplaceAndRestart(newExe, out err);
        }

        public static string CurExe()
        {
            try { return Process.GetCurrentProcess().MainModule.FileName; }
            catch (Exception) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Vela.exe"); }
        }
    }
}
