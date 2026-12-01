using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Vela
{
    // ======================================================================== 一条传输任务
    public class TransferItem
    {
        public string Id = Guid.NewGuid().ToString("N").Substring(0, 8);
        public string Name = "";
        public string Peer = "";
        public long Size;
        public long Done;
        public bool Incoming;
        public string State = "等待";
        public string Error = "";
        public string Path = "";
        public DateTime Start = DateTime.Now;

        public bool Finished { get { return State == "完成" || State == "失败" || State == "已取消"; } }
        public bool Failed { get { return State == "失败" || State == "已取消"; } }
        public int Percent { get { return Size <= 0 ? 0 : (int)Math.Min(100, Done * 100L / Size); } }

        public double Speed;          // 字节/秒（当前）
        public double AvgSpeed;       // 字节/秒（平均）
        public string Eta = "";

        public string SizeText
        {
            get { return Fmt(Size); }
        }

        public string ProgressText
        {
            get
            {
                if (Size <= 0) return State;
                if (State == "完成") return Fmt(Size) + " · " + State;
                if (Failed) return Fmt(Done) + " / " + Fmt(Size) + " · " + State;
                return Fmt(Done) + " / " + Fmt(Size) + " · " + Percent + "%";
            }
        }

        public string SpeedText
        {
            get
            {
                if (State == "完成") return "平均 " + Fmt((long)AvgSpeed) + "/s";
                if (Failed) return Error.Length > 0 ? Error : State;
                if (Speed <= 0) return "准备中…";
                return Fmt((long)Speed) + "/s" + (Eta.Length > 0 ? " · 剩余 " + Eta : "");
            }
        }

        public static string Fmt(long b)
        {
            if (b >= 1073741824L) return (b / 1073741824.0).ToString("0.00") + " GB";
            if (b >= 1048576L) return (b / 1048576.0).ToString("0.0") + " MB";
            if (b >= 1024L) return (b / 1024.0).ToString("0.0") + " KB";
            return b + " B";
        }
    }

    // ======================================================================== 文件互传（跑在虚拟内网上：TCP over TAP）
    public class TransferHub
    {
        public const int DefaultPort = 9530;
        const string Magic = "VELATX1\n";     // 8 字节
        const string OkMagic = "VELAOK!!";    // 8 字节
        const string ErMagic = "VELAER!!";    // 8 字节
        const int MaxName = 200;

        public int Port = DefaultPort;
        public string SaveDir;
        public string IpPrefix = "";          // 只接受本组网段，例如 "192.168.12."

        TcpListener _srv;
        Thread _accept;
        volatile bool _run;

        public readonly List<TransferItem> Items = new List<TransferItem>();
        public event Action Changed;          // 任意任务进度变化（后台线程）
        public event Action<string, string> LogLine;   // level, message

        public TransferHub()
        {
            SaveDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Vela", "收到的文件");
        }

        void Log(string lv, string msg)
        {
            var h = LogLine;
            if (h != null) { try { h(lv, msg); } catch { } }
        }

        void Touch()
        {
            var h = Changed;
            if (h != null) { try { h(); } catch { } }
        }

        // ---------------------------------------------------------------- 生命期

        public bool Running { get { return _run; } }

        public bool Start()
        {
            if (_run) return true;
            try { Directory.CreateDirectory(SaveDir); } catch { }
            try
            {
                _srv = new TcpListener(IPAddress.Any, Port);
                _srv.Start();
            }
            catch (Exception ex)
            {
                Log("ERROR", "文件接收端口 " + Port + " 打开失败：" + ex.Message + "（端口被占用或需要管理员权限）");
                return false;
            }
            _run = true;
            _accept = new Thread(AcceptLoop) { IsBackground = true, Name = "vela-accept" };
            _accept.Start();
            Log("INFO", "文件接收已就绪：端口 " + Port + "，保存到 " + SaveDir);
            return true;
        }

        public void Stop()
        {
            _run = false;
            try { if (_srv != null) _srv.Stop(); } catch { }
            _srv = null;
        }

        void AcceptLoop()
        {
            while (_run)
            {
                TcpClient cli = null;
                try { cli = _srv.AcceptTcpClient(); }
                catch { break; }
                var c = cli;
                var t = new Thread(delegate () { ServeOne(c); }) { IsBackground = true, Name = "vela-recv" };
                t.Start();
            }
        }

        // ---------------------------------------------------------------- 接收

        void ServeOne(TcpClient cli)
        {
            TransferItem it = null;
            FileStream fs = null;
            string tmp = null;
            try
            {
                cli.NoDelay = true;
                cli.ReceiveTimeout = 15000;
                var ns = cli.GetStream();
                var head = new byte[8];
                ReadExact(ns, head, 8);
                if (Encoding.ASCII.GetString(head) != Magic) { Log("WARN", "收到一个非 Vela 传输的连接，已断开"); return; }

                string remote = ((IPEndPoint)cli.Client.RemoteEndPoint).Address.ToString();
                if (IpPrefix.Length > 0 && !remote.StartsWith(IpPrefix))
                {
                    Log("WARN", "拒绝了网段外的传输请求：" + remote);
                    WriteStatus(ns, false, "只接受本组虚拟网段内的设备");
                    return;
                }

                var one = new byte[1];
                ReadExact(ns, one, 1);
                if (one[0] != (byte)'S') { WriteStatus(ns, false, "协议不认识"); return; }

                var lb = new byte[2];
                ReadExact(ns, lb, 2);
                int nlen = (lb[0] << 8) | lb[1];
                if (nlen <= 0 || nlen > MaxName) { WriteStatus(ns, false, "文件名太长"); return; }
                var nb = new byte[nlen];
                ReadExact(ns, nb, nlen);
                string name = Encoding.UTF8.GetString(nb);

                var sb = new byte[8];
                ReadExact(ns, sb, 8);
                long size = 0;
                for (int i = 0; i < 8; i++) size = (size << 8) | sb[i];

                name = SafeName(name);
                it = new TransferItem
                {
                    Name = name,
                    Peer = remote,
                    Size = size,
                    Incoming = true,
                    State = "传输中"
                };
                lock (Items) { Items.Insert(0, it); }
                Touch();
                WriteStatus(ns, true, "OK");
                Log("INFO", "开始接收 " + name + " (" + TransferItem.Fmt(size) + ") 来自 " + remote);

                string final = UniquePath(Path.Combine(SaveDir, name));
                tmp = final + ".part";
                fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 65536);
                it.Path = final;

                var sha = SHA256.Create();
                var buf = new byte[65536];
                long left = size;
                var sw = Stopwatch.StartNew();
                long markBytes = 0;
                var markTime = DateTime.Now;
                while (left > 0)
                {
                    int want = (int)Math.Min(buf.Length, left);
                    int got = ns.Read(buf, 0, want);
                    if (got <= 0) throw new IOException("对端中断了传输");
                    fs.Write(buf, 0, got);
                    sha.TransformBlock(buf, 0, got, null, 0);
                    left -= got;
                    it.Done = size - left;
                    var now = DateTime.Now;
                    double dt = (now - markTime).TotalSeconds;
                    if (dt >= 0.35)
                    {
                        it.Speed = (it.Done - markBytes) / dt;
                        markBytes = it.Done; markTime = now;
                        it.Eta = Eta(it.Size - it.Done, it.Speed);
                        Touch();
                    }
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                fs.Flush(); fs.Close(); fs = null;

                var want2 = new byte[32];
                ReadExact(ns, want2, 32);
                bool same = BytesEq(sha.Hash, want2);
                if (!same)
                {
                    try { File.Delete(tmp); } catch { }
                    tmp = null;
                    it.State = "失败";
                    it.Error = "校验不一致";
                    WriteStatus(ns, false, "文件校验失败，已丢弃");
                    Log("ERROR", "接收 " + name + " 校验失败，已删除");
                    Touch();
                    return;
                }

                try { if (File.Exists(final)) File.Delete(final); File.Move(tmp, final); }
                catch (Exception ex2) { it.Error = ex2.Message; }
                tmp = null;
                it.State = "完成";
                it.Done = it.Size;
                double secs = Math.Max(0.001, sw.Elapsed.TotalSeconds);
                it.AvgSpeed = it.Size / secs;
                it.Speed = 0;
                WriteStatus(ns, true, "文件已收好");
                Log("INFO", "接收完成 " + name + "，用时 " + secs.ToString("0.0") + " 秒，平均 " + TransferItem.Fmt((long)it.AvgSpeed) + "/s");
                Touch();
            }
            catch (Exception ex)
            {
                try { if (fs != null) fs.Close(); } catch { }
                if (tmp != null) { try { File.Delete(tmp); } catch { } }
                if (it != null && !it.Finished) { it.State = "失败"; it.Error = ex.Message; Touch(); }
                Log("ERROR", "接收失败：" + ex.Message);
            }
            finally
            {
                try { cli.Close(); } catch { }
            }
        }

        // ---------------------------------------------------------------- 发送

        public TransferItem Send(string peerIp, string filePath)
        {
            var fi = new FileInfo(filePath);
            var it = new TransferItem
            {
                Name = fi.Name,
                Peer = peerIp,
                Size = fi.Length,
                Incoming = false,
                State = "连接中",
                Path = filePath
            };
            lock (Items) { Items.Insert(0, it); }
            Touch();
            var t = new Thread(delegate () { SendWorker(it, peerIp, filePath); }) { IsBackground = true, Name = "vela-send" };
            t.Start();
            return it;
        }

        void SendWorker(TransferItem it, string peerIp, string filePath)
        {
            try
            {
                var cli = new TcpClient();
                var ar = cli.BeginConnect(peerIp, Port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(8000))
                {
                    try { cli.Close(); } catch { }
                    Fail(it, "对方没有响应（8 秒超时）—— 确认你们都在同一个组且都显示「已连接」");
                    return;
                }
                cli.EndConnect(ar);
                cli.NoDelay = true;
                var ns = cli.GetStream();

                var ns8 = Encoding.ASCII.GetBytes(Magic);
                ns.Write(ns8, 0, 8);
                ns.WriteByte((byte)'S');

                var nb = Encoding.UTF8.GetBytes(it.Name);
                if (nb.Length > MaxName) { Fail(it, "文件名太长"); cli.Close(); return; }
                ns.WriteByte((byte)(nb.Length >> 8));
                ns.WriteByte((byte)(nb.Length & 0xFF));
                ns.Write(nb, 0, nb.Length);
                var szb = new byte[8];
                long s = it.Size;
                for (int i = 7; i >= 0; i--) { szb[i] = (byte)(s & 0xFF); s >>= 8; }
                ns.Write(szb, 0, 8);
                ns.Flush();

                byte[] st = ReadStatus(ns);
                if (st == null || st[0] != 1) { Fail(it, "对方拒绝了这次传输：" + (st == null ? "无应答" : Encoding.UTF8.GetString(st, 1, st.Length - 1))); cli.Close(); return; }

                it.State = "传输中";
                Touch();
                Log("INFO", "开始发送 " + it.Name + " (" + TransferItem.Fmt(it.Size) + ") 到 " + peerIp);

                var sha = SHA256.Create();
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536))
                {
                    var buf = new byte[65536];
                    var sw = Stopwatch.StartNew();
                    long markBytes = 0;
                    var markTime = DateTime.Now;
                    int n;
                    while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                    {
                        ns.Write(buf, 0, n);
                        sha.TransformBlock(buf, 0, n, null, 0);
                        it.Done += n;
                        var now = DateTime.Now;
                        double dt = (now - markTime).TotalSeconds;
                        if (dt >= 0.35)
                        {
                            it.Speed = (it.Done - markBytes) / dt;
                            markBytes = it.Done; markTime = now;
                            it.Eta = Eta(it.Size - it.Done, it.Speed);
                            Touch();
                        }
                    }
                    sha.TransformFinalBlock(new byte[0], 0, 0);
                    ns.Write(sha.Hash, 0, 32);
                    ns.Flush();

                    byte[] fin = ReadStatus(ns);
                    if (fin == null || fin[0] != 1)
                    {
                        Fail(it, "对方没有确认收到：" + (fin == null ? "无应答" : Encoding.UTF8.GetString(fin, 1, fin.Length - 1)));
                        cli.Close();
                        return;
                    }
                    double secs = Math.Max(0.001, sw.Elapsed.TotalSeconds);
                    it.State = "完成";
                    it.Done = it.Size;
                    it.Speed = 0;
                    it.AvgSpeed = it.Size / secs;
                    Log("INFO", "发送完成 " + it.Name + "，用时 " + secs.ToString("0.0") + " 秒，平均 " + TransferItem.Fmt((long)it.AvgSpeed) + "/s");
                }
                cli.Close();
                Touch();
            }
            catch (Exception ex)
            {
                Fail(it, ex.Message);
            }
        }

        void Fail(TransferItem it, string msg)
        {
            it.State = "失败";
            it.Error = msg;
            it.Speed = 0;
            Touch();
            Log("ERROR", "传输失败：" + it.Name + " — " + msg);
        }

        // ---------------------------------------------------------------- 工具

        static void ReadExact(Stream s, byte[] buf, int n)
        {
            int got = 0;
            while (got < n)
            {
                int r = s.Read(buf, got, n - got);
                if (r <= 0) throw new IOException("连接被对方关闭");
                got += r;
            }
        }

        static void WriteStatus(Stream s, bool ok, string msg)
        {
            var m = Encoding.UTF8.GetBytes(msg ?? "");
            var b = new byte[8 + 2 + m.Length];
            var magic = Encoding.ASCII.GetBytes(ok ? OkMagic : ErMagic);
            Array.Copy(magic, 0, b, 0, 8);
            b[8] = (byte)(m.Length >> 8);
            b[9] = (byte)(m.Length & 0xFF);
            Array.Copy(m, 0, b, 10, m.Length);
            s.Write(b, 0, b.Length);
            s.Flush();
        }

        static byte[] ReadStatus(Stream s)
        {
            var h = new byte[10];
            ReadExact(s, h, 10);
            string magic = Encoding.ASCII.GetString(h, 0, 8);
            if (magic != OkMagic && magic != ErMagic) throw new IOException("对方应答格式不对");
            int len = (h[8] << 8) | h[9];
            var m = new byte[len];
            if (len > 0) ReadExact(s, m, len);
            var all = new byte[1 + len];
            all[0] = (byte)(magic == OkMagic ? 1 : 0);
            Array.Copy(m, 0, all, 1, len);
            return all;
        }

        static bool BytesEq(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static string SafeName(string name)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Replace("..", "_").Trim();
            if (name.Length == 0) name = "file";
            if (name.Length > 150) name = name.Substring(0, 150);
            return name;
        }

        static string UniquePath(string p)
        {
            if (!File.Exists(p) && !File.Exists(p + ".part")) return p;
            string dir = Path.GetDirectoryName(p);
            string name = Path.GetFileNameWithoutExtension(p);
            string ext = Path.GetExtension(p);
            for (int i = 2; i < 1000; i++)
            {
                string q = Path.Combine(dir, name + " (" + i + ")" + ext);
                if (!File.Exists(q) && !File.Exists(q + ".part")) return q;
            }
            return p;
        }

        static string Eta(long left, double bps)
        {
            if (bps <= 1) return "";
            double s = left / bps;
            if (s > 86400) return "";
            if (s >= 60) return ((int)(s / 60)) + " 分 " + ((int)(s % 60)) + " 秒";
            return ((int)s) + " 秒";
        }
    }

    // ======================================================================== 一键上报日志
    public static class ReportMaker
    {
        public const string MailTo = "208193959@qq.com";

        public static string Build(string version, string server, string group, string vip,
                                   int peers, IEnumerable<string> logTail, string diagText, bool admin)
        {
            var sb = new StringBuilder();
            sb.AppendLine("==== Vela 运行报告 ====");
            sb.AppendLine("生成时间 : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("客户端版本: " + version);
            sb.AppendLine("操作系统 : " + Environment.OSVersion.VersionString);
            sb.AppendLine("系统架构 : " + (Environment.Is64BitOperatingSystem ? "64 位" : "32 位"));
            sb.AppendLine("进程权限 : " + (admin ? "管理员" : "普通用户"));
            sb.AppendLine("服务器   : " + (server.Length == 0 ? "（未填写）" : server));
            sb.AppendLine("组名     : " + (group.Length == 0 ? "（未填写）" : group));
            sb.AppendLine("虚拟 IP  : " + (vip.Length == 0 ? "（未填写）" : vip));
            sb.AppendLine("在线成员 : " + peers);
            sb.AppendLine();
            sb.AppendLine("---- 自检结果 ----");
            sb.AppendLine(string.IsNullOrEmpty(diagText) ? "（本次没有运行自检）" : diagText.TrimEnd());
            sb.AppendLine();
            sb.AppendLine("---- 日志（最近的 " + Count(logTail) + " 行）----");
            foreach (var l in logTail) sb.AppendLine(l);
            sb.AppendLine();
            sb.AppendLine("---- 说明 ----");
            sb.AppendLine("这份文件只包含上面这些文本，不含密码、不含文件内容。");
            sb.AppendLine("如果时间允许，请把「诊断」页的自检结果也一起发来。");
            return sb.ToString();
        }

        static int Count(IEnumerable<string> e)
        {
            int n = 0;
            if (e != null) foreach (var _ in e) n++;
            return n;
        }

        public static string SaveToDesktop(string text)
        {
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (desk.Length == 0) desk = Path.GetTempPath();
            string p = Path.Combine(desk, "Vela-报告-" + DateTime.Now.ToString("MMdd-HHmmss") + ".txt");
            try { File.WriteAllText(p, text, new UTF8Encoding(true)); }
            catch
            {
                p = Path.Combine(Path.GetTempPath(), "Vela-报告-" + DateTime.Now.ToString("MMdd-HHmmss") + ".txt");
                File.WriteAllText(p, text, new UTF8Encoding(true));
            }
            return p;
        }

        /// <summary>打开系统邮件客户端，正文带上简短说明与报告路径。</summary>
        public static void OpenMail(string reportPath, string version)
        {
            string subject = "Vela 使用问题反馈（v" + version + "）";
            string body =
                "你好，我在使用 Vela 时遇到问题，下面是我的环境：\r\n\r\n" +
                "客户端版本：" + version + "\r\n" +
                "问题描述：（请在这里补一句你遇到的症状，例如「连接后看不到成员」）\r\n\r\n" +
                "我已经把详细日志存在这个文件里，请把它作为附件添加：\r\n" +
                reportPath + "\r\n\r\n" +
                "（这个报告不含密码和文件内容）";
            string url = "mailto:" + MailTo +
                         "?subject=" + Uri.EscapeDataString(subject) +
                         "&body=" + Uri.EscapeDataString(body);
            try { Process.Start(url); }
            catch
            {
                try { Process.Start("notepad.exe", reportPath); } catch { }
            }
        }
    }
}
