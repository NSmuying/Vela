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
        static void EnsureTls()
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }   // TLS 1.2
            catch (Exception) { }
            try { ServicePointManager.Expect100Continue = false; } catch (Exception) { }
        }

        public static UpdateInfo Check(string url)
        {
            EnsureTls();
            var wc = new WebClient();
            wc.Headers.Add("User-Agent", "Vela/" + Brand.Version);
            wc.Encoding = Encoding.UTF8;
            string json = wc.DownloadString(url);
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
        public static bool Newer(string a, string b)
        {
            var pa = a.Split('.');
            var pb = b.Split('.');
            int n = Math.Max(pa.Length, pb.Length);
            for (int i = 0; i < n; i++)
            {
                int x = i < pa.Length ? ToInt(pa[i]) : 0;
                int y = i < pb.Length ? ToInt(pb[i]) : 0;
                if (x != y) return x > y;
            }
            return false;
        }

        static int ToInt(string s)
        {
            var m = Regex.Match(s, "^\\d+");
            int v;
            return m.Success && int.TryParse(m.Value, out v) ? v : 0;
        }

        public static bool Download(string url, string dest, string sha256, out string err)
        {
            err = null;
            try
            {
                EnsureTls();
                var wc = new WebClient();
                wc.Headers.Add("User-Agent", "Vela/" + Brand.Version);
                wc.DownloadFile(url, dest);
                if (!string.IsNullOrEmpty(sha256))
                {
                    string got = Sha256(dest);
                    if (!string.Equals(got, sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        err = "下载的文件校验不通过（可能被篡改），已删除";
                        try { File.Delete(dest); } catch (Exception) { }
                        return false;
                    }
                }
                return true;
            }
            catch (Exception e)
            {
                err = e.Message;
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

        /// <summary>写一个自删批处理：等本进程退出→替换 exe→重新启动。</summary>
        public static void ApplyAndRestart(string curExe, string newExe)
        {
            string bat = Path.Combine(Path.GetTempPath(), "vela-update.bat");
            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul 2>&1");
            sb.AppendLine("set \"SRC=" + newExe + "\"");
            sb.AppendLine("set \"DST=" + curExe + "\"");
            sb.AppendLine(":retry");
            sb.AppendLine("timeout /t 1 /nobreak >nul 2>&1");
            sb.AppendLine("copy /y \"%SRC%\" \"%DST%\" >nul 2>&1");
            sb.AppendLine("if errorlevel 1 goto retry");
            sb.AppendLine("start \"\" \"%DST%\"");
            sb.AppendLine("del \"%SRC%\" >nul 2>&1");
            sb.AppendLine("(goto) 2>nul & del \"%~f0\"");
            File.WriteAllText(bat, sb.ToString(), Encoding.ASCII);

            var psi = new ProcessStartInfo("cmd.exe", "/c \"" + bat + "\"");
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            Process.Start(psi);
            Thread.Sleep(300);
            Environment.Exit(0);
        }

        public static string CurExe()
        {
            try { return Process.GetCurrentProcess().MainModule.FileName; }
            catch (Exception) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Vela.exe"); }
        }
    }
}
