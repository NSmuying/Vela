using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Vela
{
    /// <summary>统一的本地目录：配置、日志、版本留存都放在可写目录里。</summary>
    public static class Paths
    {
        static string _data;

        public static string ExeDir()
        {
            try { return Path.GetDirectoryName(Updater.CurExe()); }
            catch (Exception) { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        /// <summary>优先用 exe 所在目录（绿色版），不可写时回落到 %LOCALAPPDATA%\Vela。</summary>
        public static string DataDir()
        {
            if (_data != null) return _data;
            string exeDir = ExeDir();
            if (Writable(exeDir)) { _data = exeDir; return _data; }
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            _data = Path.Combine(local, "Vela");
            try { Directory.CreateDirectory(_data); } catch (Exception) { }
            return _data;
        }

        static bool Writable(string dir)
        {
            try
            {
                string probe = Path.Combine(dir, ".vela-write-test");
                File.WriteAllText(probe, "x");
                File.Delete(probe);
                return true;
            }
            catch (Exception) { return false; }
        }

        public static string VersionsDir() { return Path.Combine(DataDir(), "versions"); }
        public static string PrefsFile() { return Path.Combine(DataDir(), "vela.prefs"); }
        public static string UpdateDir()
        {
            string d = Path.Combine(DataDir(), "update");
            try { Directory.CreateDirectory(d); } catch (Exception) { }
            return d;
        }
    }

    /// <summary>客户端偏好（如“本版本不再提醒”）。纯文本 key=value，读写都不会崩。</summary>
    public static class ClientPrefs
    {
        static Dictionary<string, string> _map;

        static Dictionary<string, string> Map()
        {
            if (_map != null) return _map;
            _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(Paths.PrefsFile()))
                {
                    foreach (string line in File.ReadAllLines(Paths.PrefsFile(), Encoding.UTF8))
                    {
                        int i = line.IndexOf('=');
                        if (i <= 0) continue;
                        _map[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                    }
                }
            }
            catch (Exception) { }
            return _map;
        }

        public static string Get(string key, string def)
        {
            string v;
            return Map().TryGetValue(key, out v) ? v : def;
        }

        public static void Set(string key, string value)
        {
            Map()[key] = value == null ? "" : value;
            Save();
        }

        static void Save()
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var kv in Map()) sb.Append(kv.Key).Append('=').Append(kv.Value).Append("\r\n");
                File.WriteAllText(Paths.PrefsFile(), sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception) { }
        }

        /// <summary>用户在弹窗里勾了“本版本不再提醒”。</summary>
        public static bool IsSkipped(string version)
        {
            return version.Length > 0 && Get("skipupdate", "") == version;
        }

        public static void Skip(string version) { Set("skipupdate", version); }
        public static void Unskip() { Set("skipupdate", ""); }
    }

    public class VersionEntry
    {
        public string Version = "";
        public string Sha256 = "";
        public long Size;
        public string InstalledAt = "";
        public string Source = "";
        public string ExePath = "";

        public string SizeText { get { return TransferItem.Fmt(Size); } }
        public string Caption
        {
            get
            {
                string flag = Version == Brand.Version ? "（正在使用）" : "";
                return "v" + Version + flag + "   " + InstalledAt + "   " + Source;
            }
        }
    }

    /// <summary>
    /// 版本留存：每次更新前后都把 exe 存一份到 versions\&lt;版本&gt;\Vela.exe，
    /// 并在 index.txt 里记账。默认保留最近 3 个历史版本，可随时回退。
    /// </summary>
    public static class VersionStore
    {
        public const int Keep = 3;

        static string IndexFile() { return Path.Combine(Paths.VersionsDir(), "index.txt"); }

        public static List<VersionEntry> List()
        {
            var list = new List<VersionEntry>();
            try
            {
                if (!File.Exists(IndexFile())) return list;
                foreach (string line in File.ReadAllLines(IndexFile(), Encoding.UTF8))
                {
                    if (line.Trim().Length == 0) continue;
                    string[] f = line.Split('|');
                    if (f.Length < 5) continue;
                    var e = new VersionEntry();
                    e.Version = f[0].Trim();
                    e.Sha256 = f[1].Trim();
                    long size;
                    long.TryParse(f[2].Trim(), out size);
                    e.Size = size;
                    e.InstalledAt = f[3].Trim();
                    e.Source = f[4].Trim();
                    e.ExePath = Path.Combine(Paths.VersionsDir(), e.Version, "Vela.exe");
                    if (File.Exists(e.ExePath)) list.Add(e);
                }
            }
            catch (Exception) { }
            list.Sort(delegate (VersionEntry a, VersionEntry b) { return Updater.Compare(a.Version, b.Version) > 0 ? -1 : 1; });
            return list;
        }

        static void Save(List<VersionEntry> list)
        {
            try
            {
                Directory.CreateDirectory(Paths.VersionsDir());
                var sb = new StringBuilder();
                foreach (var e in list)
                    sb.Append(e.Version).Append('|').Append(e.Sha256).Append('|').Append(e.Size)
                      .Append('|').Append(e.InstalledAt).Append('|').Append(e.Source).Append("\r\n");
                File.WriteAllText(IndexFile(), sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception) { }
        }

        /// <summary>把指定 exe 收进版本库；同版本已存在则跳过。</summary>
        public static VersionEntry Import(string exePath, string version, string source, out string err)
        {
            err = null;
            try
            {
                if (!File.Exists(exePath)) { err = "文件不存在"; return null; }
                var list = List();
                foreach (var e in list) if (e.Version == version) return e;

                string dir = Path.Combine(Paths.VersionsDir(), version);
                Directory.CreateDirectory(dir);
                string dst = Path.Combine(dir, "Vela.exe");
                File.Copy(exePath, dst, true);

                var ne = new VersionEntry();
                ne.Version = version;
                ne.ExePath = dst;
                ne.Size = new FileInfo(dst).Length;
                ne.Sha256 = Updater.Sha256(dst);
                ne.InstalledAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                ne.Source = source;
                list.Add(ne);
                Save(list);
                Prune();
                return ne;
            }
            catch (Exception e) { err = e.Message; return null; }
        }

        /// <summary>更新前先给正在运行的版本留底（这样“上一个版本”永远在）。</summary>
        public static VersionEntry BackupCurrent(out string err)
        {
            return Import(Updater.CurExe(), Brand.Version, "更新前备份", out err);
        }

        /// <summary>只保留最近 Keep 个非当前版本，当前版本永远保留。</summary>
        public static void Prune()
        {
            try
            {
                var list = List();
                int kept = 0;
                var keepList = new List<VersionEntry>();
                foreach (var e in list)
                {
                    if (e.Version == Brand.Version) { keepList.Add(e); continue; }
                    if (kept < Keep) { kept++; keepList.Add(e); continue; }
                    try { Directory.Delete(Path.GetDirectoryName(e.ExePath), true); } catch (Exception) { }
                }
                if (keepList.Count != list.Count) Save(keepList);
            }
            catch (Exception) { }
        }

        /// <summary>用版本库里的某个版本覆盖当前程序并重启。失败时把现场还原。</summary>
        public static bool Activate(string version, out string err)
        {
            err = null;
            string src = null;
            foreach (var e in List()) if (e.Version == version) { src = e.ExePath; break; }
            if (src == null) { err = "版本库中没有 v" + version; return false; }
            return ExeSwap.ReplaceAndRestart(src, out err);
        }
    }

    /// <summary>替换正在运行的 exe：先备份、再改名、失败即回滚。</summary>
    public static class ExeSwap
    {
        public static bool ReplaceAndRestart(string newExe, out string err)
        {
            err = null;
            string cur = Updater.CurExe();
            string staged = cur + ".new";
            string bak = cur + ".old";
            try
            {
                File.Copy(newExe, staged, true);
            }
            catch (Exception e)
            {
                err = "无法写入新版本（目录可能是只读）：" + e.Message;
                return false;
            }

            try
            {
                if (File.Exists(bak)) { try { File.Delete(bak); } catch (Exception) { } }
                File.Move(cur, bak);                 // Windows 允许重命名正在运行的 exe
                try
                {
                    File.Move(staged, cur);
                }
                catch (Exception)
                {
                    try { File.Move(bak, cur); } catch (Exception) { }   // 回滚
                    err = "替换失败，已还原为原版本";
                    return false;
                }
            }
            catch (Exception e)
            {
                try { File.Delete(staged); } catch (Exception) { }
                err = "替换失败：" + e.Message;
                return false;
            }

            try
            {
                var psi = new ProcessStartInfo(cur);
                psi.WorkingDirectory = Path.GetDirectoryName(cur);
                Process.Start(psi);
            }
            catch (Exception e)
            {
                err = "新版本已就位，但启动失败：" + e.Message;
                return false;
            }

            Thread.Sleep(200);
            Environment.Exit(0);
            return true;
        }

        /// <summary>启动时清理上次留下的 .old / .new 残骸。</summary>
        public static void Cleanup()
        {
            try
            {
                string cur = Updater.CurExe();
                foreach (string p in new string[] { cur + ".old", cur + ".new" })
                {
                    try { if (File.Exists(p)) File.Delete(p); } catch (Exception) { }
                }
            }
            catch (Exception) { }
        }
    }
}
