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
        const int TimeoutMs = 15000;

        static void EnsureTls()
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }   // TLS 1.2
            catch (Exception) { }
            try { ServicePointManager.Expect100Continue = false; } catch (Exception) { }
        }

        static HttpWebRequest Request(string url)
        {
            EnsureTls();
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = TimeoutMs;                 // 连不上不会无限等
            req.ReadWriteTimeout = TimeoutMs;
            req.AllowAutoRedirect = true;
            req.UserAgent = "Vela/" + Brand.Version;
            return req;
        }

        static string GetString(string url)
        {
            var req = Request(url);
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        public static UpdateInfo Check(string url)
        {
            string json = GetString(url);
            var info = new UpdateInfo();
            info.Version = Grab(json, "version");
            info.Url = Grab(json, "url");
            info.Sha256 = Grab(json, "sha256");
            info.Notes = Grab(json, "notes").Replace("\\n", "\n");
            if (info.Version.Length == 0) throw new Exception("更新信息格式不正确");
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
        public static bool Download(string url, string dest, string sha256, Action<long, long> progress, out string err)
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
                err = e.Message;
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
