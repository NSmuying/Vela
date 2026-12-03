using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Vela
{
    // =====================================================================
    //  组内文件互传
    //  · 直连对方虚拟 IP 的 9530 端口（不经过服务器，也不上传到任何第三方）
    //  · 支持：多文件队列、文件夹（自动打包）、断点续传、限速
    //  · 每个文件传完做一次 SHA-256 校验，不一致就丢弃并提示
    // =====================================================================
    public class TransferItem
    {
        public string Id = Guid.NewGuid().ToString("N").Substring(0, 8);
        public string Name = "";
        public string Peer = "";
        public long Size;
        public long Done;
        public long Offset;          // 断点续传的起点
        public bool Incoming;
        public string State = "排队中";   // 排队中 / 连接中 / 传输中 / 校验中 / 完成 / 失败 / 已取消
        public string Error = "";
        public string Path = "";         // 发：源文件；收：最终保存路径
        public string TempPath = "";     // 文件夹打包的临时 zip
        public DateTime Start = DateTime.Now;
        public long LastBytes;
        public DateTime LastTick = DateTime.Now;
        public double Speed;             // bytes/s
        public double AvgSpeed;
        public int Eta;                  // 秒
        public bool CancelAsked;
        public bool IsFolder;

        public double Percent
        {
            get { return Size <= 0 ? 0 : Math.Min(100.0, Done * 100.0 / Size); }
        }

        public static string Fmt(long b)
        {
            if (b < 1024) return b + " B";
            if (b < 1024L * 1024) return (b / 1024.0).ToString("0.0") + " KB";
            if (b < 1024L * 1024 * 1024) return (b / 1048576.0).ToString("0.0") + " MB";
            return (b / 1073741824.0).ToString("0.00") + " GB";
        }

        public string SizeText { get { return Fmt(Size); } }

        public string ProgressText
        {
            get
            {
                if (State == "完成") return SizeText;
                if (State == "失败") return Error.Length > 0 ? Error : "失败";
                if (State == "已取消") return "已取消";
                if (State == "排队中" || State == "连接中") return State + " · " + SizeText;
                return Fmt(Done) + " / " + SizeText + "  " + Percent.ToString("0") + "%";
            }
        }

        public string SpeedText
        {
            get
            {
                if (State == "完成")
                {
                    double s = AvgSpeed > 1 ? AvgSpeed : Speed;
                    if (s < 1) return "已完成";
                    return "平均 " + (s / 1048576.0).ToString("0.0") + " MB/s";
                }
                if (State == "失败" || State == "已取消") return State;
                if (State == "校验中") return "校验中…";
                string t = Speed > 1 ? (Speed / 1048576.0).ToString("0.0") + " MB/s" : "…";
                if (Eta > 0 && Eta < 86400) t += " · 剩余 " + Eta + "s";
                return t;
            }
        }
    }

    public class TransferHub
    {
        public const int DefaultPort = 9530;
        const string Magic = "VELATX2\n";
        const string OkMagic = "VELAOK!!";
        const string ErMagic = "VELAER!!";
        const int MaxName = 200;
        const int BufSize = 64 * 1024;

        public event Action Changed;
        public event Action<string, string> LogLine;

        /// <summary>剩余时间（秒）。除零、负数、溢出一律收敛到 0~86400。</summary>
        internal static int EtaSeconds(long remain, double speed)
        {
            if (remain <= 0) return 0;
            if (speed < 1.0) return 0;                    // 速度过低时不显示倒计时，避免除以 0 或得到天文数字
            double sec = remain / speed;
            if (double.IsNaN(sec) || double.IsInfinity(sec)) return 0;
            if (sec > 86400.0) return 86400;
            return (int)sec;
        }

        public volatile bool AllowReceive;     // 总开关：默认为关，收发都需要它
        public string SaveDir;
        public string IpPrefix = "";
        public int Port = DefaultPort;
        public int LimitKBps;                 // 0 = 不限速
        public string LastError = "";
        public bool Running { get { return _listening; } }

        readonly List<TransferItem> _items = new List<TransferItem>();
        readonly object _lock = new object();
        readonly List<TransferItem> _queue = new List<TransferItem>();
        readonly object _qlock = new object();

        TcpListener _listen;
        Thread _accept;
        volatile bool _running;
        volatile bool _listening;
        Thread _worker;
        volatile bool _workerRun;
        readonly AutoResetEvent _signal = new AutoResetEvent(false);

        public TransferHub()
        {
            SaveDir = ResolveSaveDir();
        }

        /// <summary>默认接收目录：我的文档\Vela\收到的文件。</summary>
        public static string DefaultSaveDir()
        {
            return System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Vela", "收到的文件");
        }

        /// <summary>读配置里的自定义目录；没配、或配的路径不可用，就回落到默认目录。</summary>
        public static string ResolveSaveDir()
        {
            string custom = "";
            try { custom = ClientPrefs.Get("recvdir", ""); } catch (Exception) { }
            custom = (custom ?? "").Trim().Trim('"');
            if (custom.Length > 0)
            {
                try
                {
                    if (!Directory.Exists(custom)) Directory.CreateDirectory(custom);
                    return custom;
                }
                catch (Exception)
                {
                    // 目录建不出来（盘符没了 / 没权限）→ 回落，别让收文件直接失败
                }
            }
            return DefaultSaveDir();
        }

        void Log(string level, string msg)
        {
            Action<string, string> h = LogLine;
            if (h != null) { try { h(level, msg); } catch { } }
        }

        void Changed2()
        {
            Action h = Changed;
            if (h != null) { try { h(); } catch { } }
        }

        public List<TransferItem> Items
        {
            get { lock (_lock) { return new List<TransferItem>(_items); } }
        }

        public TransferItem Find(string id)
        {
            lock (_lock)
            {
                for (int i = 0; i < _items.Count; i++) if (_items[i].Id == id) return _items[i];
            }
            return null;
        }

        // ------------------------------------------------------------- 启停
        public bool Start()
        {
            if (_listening) return true;
            LastError = "";
            try
            {
                if (!Directory.Exists(SaveDir)) Directory.CreateDirectory(SaveDir);
                _listen = new TcpListener(IPAddress.Any, Port);
                _listen.Start();
                _listening = true;
                _running = true;
                _accept = new Thread(AcceptLoop);
                _accept.IsBackground = true;
                _accept.Name = "vela-tx-accept";
                _accept.Start();

                _workerRun = true;
                _worker = new Thread(WorkerLoop);
                _worker.IsBackground = true;
                _worker.Name = "vela-tx-worker";
                _worker.Start();

                Log("INFO", "文件接收已就绪，端口 " + Port + "，保存到 " + SaveDir);
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                Log("ERROR", "文件接收端口 " + Port + " 打不开：" + ex.Message);
                return false;
            }
        }

        public void Stop()
        {
            _running = false;
            _listening = false;
            try { if (_listen != null) _listen.Stop(); } catch { }
            _listen = null;
            _workerRun = false;
            try { _signal.Set(); } catch { }
            lock (_lock)
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    TransferItem it = _items[i];
                    if (it.State == "传输中" || it.State == "连接中" || it.State == "排队中")
                    {
                        it.State = "已取消";
                        it.Error = "连接已断开";
                    }
                }
            }
            lock (_qlock) _queue.Clear();
            Changed2();
        }

        // ------------------------------------------------------------- 发送队列
        public TransferItem Enqueue(string path, string peerIp)
        {
            TransferItem it = new TransferItem();
            it.Peer = peerIp;
            it.Path = path;
            it.Incoming = false;
            it.IsFolder = Directory.Exists(path);
            it.Name = System.IO.Path.GetFileName(path.TrimEnd('\\', '/'));
            if (it.IsFolder && it.Name.Length == 0) it.Name = "文件夹";
            try
            {
                if (it.IsFolder) it.Size = 0; // 打包后才知道
                else it.Size = new FileInfo(path).Length;
            }
            catch { it.Size = 0; }
            it.State = "排队中";

            lock (_lock) _items.Insert(0, it);
            lock (_qlock) _queue.Add(it);
            _signal.Set();
            Changed2();
            return it;
        }

        public void Cancel(string id)
        {
            TransferItem it = Find(id);
            if (it == null) return;
            it.CancelAsked = true;
            if (it.State == "排队中")
            {
                lock (_qlock) _queue.Remove(it);
                it.State = "已取消";
            }
            Changed2();
        }

        public void ClearFinished()
        {
            lock (_lock)
            {
                for (int i = _items.Count - 1; i >= 0; i--)
                    if (_items[i].State == "完成" || _items[i].State == "失败" || _items[i].State == "已取消")
                        _items.RemoveAt(i);
            }
            Changed2();
        }

        void WorkerLoop()
        {
            while (_workerRun)
            {
                TransferItem it = null;
                lock (_qlock)
                {
                    if (_queue.Count > 0)
                    {
                        it = _queue[0];
                        _queue.RemoveAt(0);
                    }
                }
                if (it == null)
                {
                    try { _signal.WaitOne(500); } catch { Thread.Sleep(500); }
                    continue;
                }
                if (it.CancelAsked) { it.State = "已取消"; Changed2(); continue; }
                try { DoSend(it); }
                catch (Exception ex)
                {
                    if (it.State != "完成" && it.State != "已取消")
                    {
                        it.State = "失败";
                        it.Error = Short(ex.Message);
                        Log("ERROR", "发送失败 " + it.Name + "：" + ex.Message);
                    }
                }
                Changed2();
            }
        }

        static string Short(string s)
        {
            if (string.IsNullOrEmpty(s)) return "失败";
            s = s.Replace("\r", " ").Replace("\n", " ").Trim();
            return s.Length > 40 ? s.Substring(0, 40) + "…" : s;
        }

        void DoSend(TransferItem it)
        {
            if (!AllowReceive)
            {
                it.State = "失败";
                it.Error = "本机未打开传输通道（传输页右上角开启）";
                Changed2();
                return;
            }
            string srcPath = it.Path;
            string tmpZip = null;
            try
            {
                if (it.IsFolder)
                {
                    it.State = "连接中";
                    it.Error = "";
                    Changed2();
                    tmpZip = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                        "vela-pack-" + it.Id + ".zip");
                    if (File.Exists(tmpZip)) File.Delete(tmpZip);
                    ZipFile.CreateFromDirectory(it.Path, tmpZip, CompressionLevel.Optimal, false);
                    it.TempPath = tmpZip;
                    srcPath = tmpZip;
                    it.Name = it.Name + ".zip";
                    it.Size = new FileInfo(tmpZip).Length;
                    Log("INFO", "文件夹已打包：" + it.Name + "（" + TransferItem.Fmt(it.Size) + "）");
                }

                it.State = "连接中";
                it.Error = "";
                it.Start = DateTime.Now;
                it.LastTick = DateTime.Now;
                Changed2();

                TcpClient cli = new TcpClient();
                IAsyncResult ar = cli.BeginConnect(it.Peer, Port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(8000))
                {
                    try { cli.Close(); } catch { }
                    throw new Exception("对方没有回应（" + it.Peer + ":" + Port + "）");
                }
                cli.EndConnect(ar);
                cli.NoDelay = true;
                try { cli.SendBufferSize = 256 * 1024; cli.ReceiveBufferSize = 256 * 1024; } catch (Exception) { }

                NetworkStream ns = cli.GetStream();
                ns.ReadTimeout = 15000;

                byte[] nameBytes = Encoding.UTF8.GetBytes(it.Name);
                if (nameBytes.Length > MaxName) throw new Exception("文件名太长");

                MemoryStream hb = new MemoryStream();
                byte[] mg = Encoding.ASCII.GetBytes(Magic);
                hb.Write(mg, 0, mg.Length);
                hb.WriteByte((byte)'S');
                hb.WriteByte((byte)(nameBytes.Length >> 8));
                hb.WriteByte((byte)(nameBytes.Length & 0xFF));
                hb.Write(nameBytes, 0, nameBytes.Length);
                WriteLong(hb, it.Size);

                byte[] head = hb.ToArray();
                ns.Write(head, 0, head.Length);
                ns.Flush();

                // 对方回应：是否同意 + 断点位置
                string st = ReadStatus(ns, out it.Error);
                if (st != "OK")
                {
                    if (it.Error.Length == 0) it.Error = "对方拒绝接收";
                    throw new Exception(it.Error);
                }
                long accept = ReadLongFrom(ns);
                if (accept < 0 || accept > it.Size) accept = 0;
                it.Offset = accept;
                it.Done = accept;
                if (accept > 0)
                    Log("INFO", "断点续传：" + it.Name + " 从 " + TransferItem.Fmt(accept) + " 继续");

                it.State = "传输中";
                it.LastBytes = it.Done;
                it.LastTick = DateTime.Now;
                Changed2();

                using (FileStream fs = new FileStream(srcPath, FileMode.Open, FileAccess.Read, FileShare.Read, BufSize))
                {
                    fs.Seek(accept, SeekOrigin.Begin);
                    byte[] buf = new byte[BufSize];
                    long startTick = Environment.TickCount;
                    long sentSinceStart = 0;
                    int n;
                    while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (it.CancelAsked) throw new Exception("已取消");
                        ns.Write(buf, 0, n);
                        it.Done += n;
                        sentSinceStart += n;

                        // 限速：按"已用时间 vs 应花时间"节流
                        if (LimitKBps > 0)
                        {
                            double should = sentSinceStart / (LimitKBps * 1024.0);
                            double used = (Environment.TickCount - startTick) / 1000.0;
                            if (should > used)
                            {
                                int ms = (int)((should - used) * 1000);
                                if (ms > 0 && ms < 2000) Thread.Sleep(ms);
                            }
                        }

                        double dt = (DateTime.Now - it.LastTick).TotalSeconds;
                        if (dt >= 0.4)
                        {
                            double inst = (it.Done - it.LastBytes) / dt;
                            it.Speed = inst;
                            double total = (DateTime.Now - it.Start).TotalSeconds;
                            it.AvgSpeed = total > 0.2 ? (it.Done - it.Offset) / total : inst;
                            double etaSpeed = it.AvgSpeed > 1 ? it.AvgSpeed : it.Speed;
                            if (etaSpeed > 1 && it.Size > it.Done)
                                it.Eta = EtaSeconds(it.Size - it.Done, etaSpeed);
                            it.LastBytes = it.Done;
                            it.LastTick = DateTime.Now;
                            Changed2();
                        }
                    }
                }

                it.State = "校验中";
                it.Speed = 0;
                Changed2();
                byte[] sha = null;
                using (FileStream fs = new FileStream(srcPath, FileMode.Open, FileAccess.Read, FileShare.Read, BufSize))
                using (SHA256 h = SHA256.Create())
                    sha = h.ComputeHash(fs);
                ns.Write(sha, 0, sha.Length);
                ns.Flush();

                string fin = ReadStatus(ns, out it.Error);
                try { cli.Close(); } catch { }

                if (fin == "OK")
                {
                    it.State = "完成";
                    it.Error = "";
                    double total = (DateTime.Now - it.Start).TotalSeconds;
                    if (total < 0.05) total = 0.05;
                    it.AvgSpeed = (it.Size - it.Offset) / total;
                    if (it.AvgSpeed < 1) it.AvgSpeed = 1;
                    it.Done = it.Size;
                    Log("INFO", "已发送 " + it.Name + "（" + TransferItem.Fmt(it.Size) + "，平均 " +
                        (it.AvgSpeed / 1048576.0).ToString("0.0") + " MB/s）");
                }
                else
                {
                    it.State = "失败";
                    if (it.Error.Length == 0) it.Error = "对方校验失败";
                    Log("ERROR", "发送失败 " + it.Name + "：" + it.Error);
                }
            }
            finally
            {
                if (tmpZip != null)
                {
                    try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
                }
                Changed2();
            }
        }

        // ------------------------------------------------------------- 接收
        void AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    TcpClient c = _listen.AcceptTcpClient();
                    try { c.NoDelay = true; c.ReceiveBufferSize = 256 * 1024; c.SendBufferSize = 256 * 1024; } catch (Exception) { }
                    Thread t = new Thread(delegate () { ServeOne(c); });
                    t.IsBackground = true;
                    t.Name = "vela-tx-recv";
                    t.Start();
                }
                catch (Exception ex)
                {
                    if (!_running) break;
                    Log("WARN", "接收连接出错：" + ex.Message);
                    Thread.Sleep(300);
                }
            }
        }

        void ServeOne(TcpClient c)
        {
            TransferItem it = null;
            string partPath = null;
            try
            {
                c.NoDelay = true;
                c.ReceiveTimeout = 20000;
                NetworkStream ns = c.GetStream();

                byte[] mg = ReadExact(ns, Magic.Length);
                if (!BytesEq(mg, Encoding.ASCII.GetBytes(Magic)))
                {
                    WriteStatus(ns, "ERR", "协议不匹配");
                    return;
                }
                int typ = ns.ReadByte();
                if (typ != 'S') { WriteStatus(ns, "ERR", "未知类型"); return; }

                int nl = (ns.ReadByte() << 8) | ns.ReadByte();
                if (nl <= 0 || nl > MaxName) { WriteStatus(ns, "ERR", "文件名非法"); return; }
                string name = Encoding.UTF8.GetString(ReadExact(ns, nl));
                long size = ReadLongFrom(ns);
                if (size < 0) { WriteStatus(ns, "ERR", "文件大小非法"); return; }

                string fromIp = ((IPEndPoint)c.Client.RemoteEndPoint).Address.ToString();
                if (!AllowReceive)
                {
                    WriteStatus(ns, "ERR", "对方未打开传输通道");
                    Log("WARN", "拒绝来自 " + fromIp + " 的文件：本机未打开传输通道");
                    return;
                }

                if (IpPrefix.Length > 0 && !fromIp.StartsWith(IpPrefix))
                {
                    WriteStatus(ns, "ERR", "不在同一虚拟网段");
                    Log("WARN", "拒绝来自 " + fromIp + " 的文件（不在同组网段）");
                    return;
                }

                if (!Directory.Exists(SaveDir)) Directory.CreateDirectory(SaveDir);
                string safe = SafeName(name);
                string dst = UniquePath(System.IO.Path.Combine(SaveDir, safe));
                partPath = dst + ".part";

                long offset = 0;
                if (File.Exists(partPath))
                {
                    try
                    {
                        long have = new FileInfo(partPath).Length;
                        if (have > 0 && have < size) offset = have;
                        else File.Delete(partPath);
                    }
                    catch { }
                }

                it = new TransferItem();
                it.Incoming = true;
                it.Name = safe;
                it.Peer = fromIp;
                it.Size = size;
                it.Done = offset;
                it.Offset = offset;
                it.Path = dst;
                it.State = offset > 0 ? "传输中" : "传输中";
                it.LastBytes = offset;
                it.LastTick = DateTime.Now;
                lock (_lock) _items.Insert(0, it);
                Changed2();

                WriteStatus(ns, "OK", "");
                WriteLongTo(ns, offset);

                if (offset > 0)
                    Log("INFO", "接收断点续传：" + safe + " 从 " + TransferItem.Fmt(offset) + " 继续（来自 " + fromIp + "）");
                else
                    Log("INFO", "开始接收 " + safe + "（" + TransferItem.Fmt(size) + "）来自 " + fromIp);

                // ---- 收数据（续传时追加到 .part）----
                it.State = "传输中";
                it.Start = DateTime.Now;
                it.LastBytes = offset;
                it.LastTick = DateTime.Now;
                Changed2();

                using (FileStream fs = new FileStream(partPath, offset == 0 ? FileMode.Create : FileMode.Append,
                                                      FileAccess.Write, FileShare.Read, BufSize))
                {
                    byte[] buf = new byte[BufSize];
                    long left = size - offset;
                    while (left > 0)
                    {
                        int want = (int)Math.Min(buf.Length, left);
                        int r = ns.Read(buf, 0, want);
                        if (r <= 0) throw new IOException("发送方中断了连接");
                        fs.Write(buf, 0, r);
                        it.Done += r;
                        left -= r;

                        double dt = (DateTime.Now - it.LastTick).TotalSeconds;
                        if (dt >= 0.4)
                        {
                            it.Speed = (it.Done - it.LastBytes) / dt;
                            double total = (DateTime.Now - it.Start).TotalSeconds;
                            it.AvgSpeed = total > 0.2 ? (it.Done - it.Offset) / total : it.Speed;
                            if (it.Speed > 1 && it.Size > it.Done)
                                it.Eta = EtaSeconds(it.Size - it.Done, it.Speed);
                            it.LastBytes = it.Done;
                            it.LastTick = DateTime.Now;
                            Changed2();
                        }
                    }
                    fs.Flush();
                }

                // ---- 校验 ----
                it.State = "校验中";
                it.Speed = 0;
                Changed2();

                byte[] expect = ReadExact(ns, 32);
                byte[] actual;
                using (FileStream fs = new FileStream(partPath, FileMode.Open, FileAccess.Read, FileShare.Read, BufSize))
                using (SHA256 h = SHA256.Create())
                    actual = h.ComputeHash(fs);

                bool same = true;
                for (int k = 0; k < 32; k++) if (expect[k] != actual[k]) { same = false; break; }

                if (same)
                {
                    string final = UniquePath(dst);
                    if (File.Exists(final))
                    {
                        // 理论上不会发生（dst 由 UniquePath 给出），保险起见再取一次
                        final = UniquePath(System.IO.Path.Combine(SaveDir, safe));
                    }
                    File.Move(partPath, final);
                    it.Path = final;
                    it.Done = it.Size;
                    it.State = "完成";
                    it.Error = "";
                    double total = (DateTime.Now - it.Start).TotalSeconds;
                    if (total < 0.05) total = 0.05;
                    it.AvgSpeed = (it.Size - it.Offset) / total;
                    if (it.AvgSpeed < 1) it.AvgSpeed = 1;
                    Log("INFO", "接收完成 " + System.IO.Path.GetFileName(final) + "（" + TransferItem.Fmt(it.Size) +
                                "，平均 " + (it.AvgSpeed / 1048576.0).ToString("0.0") + " MB/s）");
                    WriteStatus(ns, "OK", "");
                }
                else
                {
                    try { File.Delete(partPath); } catch { }
                    it.State = "失败";
                    it.Error = "文件校验失败（已丢弃，请重发）";
                    Log("ERROR", "校验失败：" + safe + "，已删除临时文件");
                    WriteStatus(ns, "ERR", "文件校验失败，已丢弃，请重新发送");
                }
                ns.Flush();
            }
            catch (Exception ex)
            {
                if (it != null && it.State != "完成")
                {
                    it.State = "失败";
                    it.Error = Short(ex.Message);
                }
                Log("WARN", "接收出错：" + ex.Message);
            }
            finally
            {
                try { c.Close(); } catch { }
                Changed2();
            }
        }

        // ------------------------------------------------------------- 小工具
        static byte[] ReadExact(Stream s, int n)
        {
            byte[] b = new byte[n];
            int got = 0;
            while (got < n)
            {
                int r = s.Read(b, got, n - got);
                if (r <= 0) throw new IOException("连接已断开");
                got += r;
            }
            return b;
        }

        static bool BytesEq(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static void WriteLong(Stream s, long v)
        {
            byte[] b = new byte[8];
            for (int i = 7; i >= 0; i--) { b[i] = (byte)(v & 0xFF); v >>= 8; }
            s.Write(b, 0, 8);
        }

        static void WriteLongTo(Stream s, long v) { WriteLong(s, v); s.Flush(); }

        static long ReadLongFrom(Stream s)
        {
            byte[] b = ReadExact(s, 8);
            long v = 0;
            for (int i = 0; i < 8; i++) v = (v << 8) | b[i];
            return v;
        }

        static void WriteStatus(Stream s, string kind, string msg)
        {
            byte[] k = Encoding.ASCII.GetBytes(kind == "OK" ? OkMagic : ErMagic);
            byte[] m = Encoding.UTF8.GetBytes(msg ?? "");
            s.Write(k, 0, k.Length);
            s.WriteByte((byte)(m.Length >> 8));
            s.WriteByte((byte)(m.Length & 0xFF));
            s.Write(m, 0, m.Length);
            s.Flush();
        }

        static string ReadStatus(Stream s, out string msg)
        {
            byte[] k = ReadExact(s, 8);
            int len = (s.ReadByte() << 8) | s.ReadByte();
            msg = "";
            if (len > 0 && len < 4096) msg = Encoding.UTF8.GetString(ReadExact(s, len));
            if (BytesEq(k, Encoding.ASCII.GetBytes(OkMagic))) return "OK";
            return "ERR";
        }

        static string SafeName(string name)
        {
            StringBuilder sb = new StringBuilder();
            char[] bad = { '\\', '/', ':', '*', '?', '"', '<', '>', '|', '\r', '\n', '\t' };
            foreach (char ch in name)
            {
                bool ok = true;
                for (int i = 0; i < bad.Length; i++) if (ch == bad[i]) { ok = false; break; }
                if (ok) sb.Append(ch);
            }
            string s = sb.ToString().Trim();
            if (s.Length == 0) s = "file";
            if (s.Length > 180) s = s.Substring(0, 180);
            return s;
        }

        static string UniquePath(string path)
        {
            if (!File.Exists(path)) return path;
            string dir = System.IO.Path.GetDirectoryName(path);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            string ext = System.IO.Path.GetExtension(path);
            for (int i = 2; i < 9999; i++)
            {
                string p = System.IO.Path.Combine(dir, name + " (" + i + ")" + ext);
                if (!File.Exists(p)) return p;
            }
            return path;
        }
    }

    // =====================================================================
    //  一键上报：生成报告文本 + 打开邮件
    // =====================================================================
    public static class ReportMaker
    {
        public const string MailTo = "208193959@qq.com";

        public static string Build(string version, string server, string group, string vip,
                                   List<string> peerLines, List<string> logTail, string diagText, bool admin)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("==== Vela 问题报告 ====");
            sb.AppendLine("生成时间 : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("客户端   : Vela " + version + " (" + Brand.ProtoName + ")");
            sb.AppendLine("系统     : " + Environment.OSVersion.VersionString + " / " +
                          (Environment.Is64BitProcess ? "64 位" : "32 位") + " / .NET " +
                          Environment.Version.ToString());
            sb.AppendLine("管理员   : " + (admin ? "是" : "否"));
            sb.AppendLine("服务器   : " + (string.IsNullOrEmpty(server) ? "(未填)" : server));
            sb.AppendLine("组名     : " + (string.IsNullOrEmpty(group) ? "(未填)" : group));
            sb.AppendLine("虚拟 IP  : " + (string.IsNullOrEmpty(vip) ? "(未填)" : vip));
            sb.AppendLine();
            sb.AppendLine("---- 成员 ----");
            if (peerLines == null || peerLines.Count == 0) sb.AppendLine("(无)");
            else foreach (string s in peerLines) sb.AppendLine(s);
            sb.AppendLine();
            sb.AppendLine("---- 自检 ----");
            sb.AppendLine(string.IsNullOrEmpty(diagText) ? "(未运行自检)" : diagText.Trim());
            sb.AppendLine();
            sb.AppendLine("---- 最近日志 ----");
            if (logTail == null || logTail.Count == 0) sb.AppendLine("(无)");
            else foreach (string s in logTail) sb.AppendLine(s);
            sb.AppendLine();
            sb.AppendLine("---- 请把本文件作为附件发到 " + MailTo + " ----");
            return sb.ToString();
        }

        public static string SaveToDesktop(string text)
        {
            string name = "Vela-报告-" + DateTime.Now.ToString("MMdd-HHmmss") + ".txt";
            string path = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), name);
            try
            {
                File.WriteAllText(path, text, new UTF8Encoding(true));
                return path;
            }
            catch
            {
                string alt = System.IO.Path.Combine(System.IO.Path.GetTempPath(), name);
                File.WriteAllText(alt, text, new UTF8Encoding(true));
                return alt;
            }
        }

        public static void OpenMail(string attachPath, string version)
        {
            string subject = "Vela 问题反馈 (" + version + ")";
            string body = "问题描述：\r\n\r\n\r\n" +
                          "请把附件 " + System.IO.Path.GetFileName(attachPath) + " 一起发送（在 " + attachPath + "）。\r\n";
            string url = "mailto:" + MailTo +
                         "?subject=" + Uri.EscapeDataString(subject) +
                         "&body=" + Uri.EscapeDataString(body);
            try { Process.Start(url); }
            catch
            {
                try
                {
                    System.Windows.Forms.Clipboard.SetText(MailTo);
                }
                catch { }
            }
        }
    }
}
