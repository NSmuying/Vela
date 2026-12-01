using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Vela
{
    // 文件互传自测：起一个本机收发对，验证完整性 / 断点续传 / 文件夹打包 / 限速
    static class TxSelfTest
    {
        static int _pass, _fail;
        static string _dir;

        static void Check(string name, bool ok, string detail)
        {
            if (ok) { _pass++; Console.WriteLine("  [PASS] " + name + (string.IsNullOrEmpty(detail) ? "" : "  " + detail)); }
            else { _fail++; Console.WriteLine("  [FAIL] " + name + "  " + detail); }
        }

        static string Sha(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var h = SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(fs)).Replace("-", "");
        }

        static bool WaitDone(TransferHub hub, string id, int seconds, out string state)
        {
            state = "";
            DateTime end = DateTime.Now.AddSeconds(seconds);
            while (DateTime.Now < end)
            {
                TransferItem it = hub.Find(id);
                if (it != null)
                {
                    state = it.State;
                    if (it.State == "完成" || it.State == "失败" || it.State == "已取消") return true;
                }
                Thread.Sleep(150);
            }
            return false;
        }

        static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            int port = 9550;
            if (args.Length > 0) int.TryParse(args[0], out port);

            _dir = Path.Combine(Path.GetTempPath(), "vela-tx-test-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(_dir);
            Console.WriteLine("=== Vela 文件互传自测 ===  dir=" + _dir);
            Console.WriteLine();

            var hub = new TransferHub();
            hub.Port = port;
            hub.SaveDir = Path.Combine(_dir, "recv");
            hub.IpPrefix = "";
            hub.LogLine += delegate (string lv, string m) { if (lv == "ERROR") Console.WriteLine("    [hub " + lv + "] " + m); };
            bool ok = hub.Start();
            Check("接收端口就绪", ok, ok ? "port=" + port : hub.LastError);
            if (!ok) return 1;

            // ---------- 1. 普通文件 ----------
            string f1 = Path.Combine(_dir, "测试文件-3MB.bin");
            MakeFile(f1, 3 * 1024 * 1024 + 137);
            string sha1 = Sha(f1);
            TransferItem it1 = hub.Enqueue(f1, "127.0.0.1");
            string st;
            bool fin = WaitDone(hub, it1.Id, 40, out st);
            Check("3MB 文件传输完成", fin && st == "完成", "state=" + st);
            TransferItem r1 = hub.Find(it1.Id);
            string saved = r1 != null ? r1.Path : "";
            // 接收端项目在列表里是另一条（Incoming），找它
            string recvFile = null;
            foreach (var x in hub.Items)
                if (x.Incoming && x.State == "完成" && x.Name.IndexOf("测试文件") >= 0) recvFile = x.Path;
            Check("接收端落盘", recvFile != null && File.Exists(recvFile), recvFile ?? "(无)");
            if (recvFile != null)
                Check("内容 SHA-256 一致", Sha(recvFile) == sha1, "len=" + new FileInfo(recvFile).Length);
            Check("平均速度有值", r1 != null && r1.AvgSpeed > 0, r1 == null ? "" : (r1.AvgSpeed / 1048576.0).ToString("0.00") + " MB/s");

            // ---------- 2. 断点续传 ----------
            string f2 = Path.Combine(_dir, "续传-2MB.bin");
            MakeFile(f2, 2 * 1024 * 1024);
            string sha2 = Sha(f2);
            string preName = "续传-2MB.bin";
            string recvDir2 = Path.Combine(_dir, "recv");
            // 预先在接收目录放一个 .part（前 800KB），模拟上次中断
            string guess = FindRecvPath(hub, preName);
            if (guess != null)
            {
                byte[] head = new byte[800 * 1024];
                using (var fs = new FileStream(f2, FileMode.Open, FileAccess.Read)) fs.Read(head, 0, head.Length);
                File.WriteAllBytes(guess + ".part", head);
            }
            TransferItem it2 = hub.Enqueue(f2, "127.0.0.1");
            bool fin2 = WaitDone(hub, it2.Id, 40, out st);
            TransferItem r2 = hub.Find(it2.Id);
            Check("续传任务完成", fin2 && st == "完成", "state=" + st + " offset=" + (r2 == null ? -1 : r2.Offset));
            string recv2 = null;
            foreach (var x in hub.Items)
                if (x.Incoming && x.State == "完成" && x.Name == preName) recv2 = x.Path;
            Check("续传结果校验通过", recv2 != null && Sha(recv2) == sha2, recv2 ?? "(无)");

            // ---------- 3. 文件夹打包 ----------
            string fd = Path.Combine(_dir, "一个文件夹");
            Directory.CreateDirectory(fd);
            File.WriteAllText(Path.Combine(fd, "a.txt"), "hello vela");
            File.WriteAllText(Path.Combine(fd, "b.txt"), new string('x', 100000));
            TransferItem it3 = hub.Enqueue(fd, "127.0.0.1");
            bool fin3 = WaitDone(hub, it3.Id, 40, out st);
            Check("文件夹打包发送", fin3 && st == "完成", "state=" + st + " name=" + (hub.Find(it3.Id) == null ? "" : hub.Find(it3.Id).Name));
            string recv3 = null;
            foreach (var x in hub.Items)
                if (x.Incoming && x.State == "完成" && x.Name.EndsWith(".zip")) recv3 = x.Path;
            bool zipOk = false;
            if (recv3 != null && File.Exists(recv3))
            {
                try
                {
                    using (var z = System.IO.Compression.ZipFile.OpenRead(recv3))
                        zipOk = z.Entries.Count >= 2;
                }
                catch { }
            }
            Check("收到的 zip 可解压且含 2 个文件", zipOk, recv3 ?? "(无)");

            // ---------- 4. 限速 ----------
            hub.LimitKBps = 1024; // 1 MB/s
            string f4 = Path.Combine(_dir, "限速-2MB.bin");
            MakeFile(f4, 2 * 1024 * 1024);
            DateTime t0 = DateTime.Now;
            TransferItem it4 = hub.Enqueue(f4, "127.0.0.1");
            bool fin4 = WaitDone(hub, it4.Id, 60, out st);
            double secs = (DateTime.Now - t0).TotalSeconds;
            Check("限速 1MB/s 生效（2MB 应 ≥1.5s）", fin4 && st == "完成" && secs >= 1.5,
                  "用时 " + secs.ToString("0.0") + "s");
            hub.LimitKBps = 0;

            hub.Stop();
            Check("Stop 后端口关闭", !hub.Running, "");

            Console.WriteLine();
            Console.WriteLine("结果: " + _pass + " 通过 / " + _fail + " 失败");
            try { Directory.Delete(_dir, true); } catch { }
            return _fail == 0 ? 0 : 1;
        }

        // 猜接收目录里对应的最终路径（用一条虚拟发送记录无法预知，这里直接用 SaveDir + 文件名）
        static string FindRecvPath(TransferHub hub, string name)
        {
            string p = Path.Combine(hub.SaveDir, name);
            return p;
        }

        static void MakeFile(string path, int bytes)
        {
            byte[] buf = new byte[64 * 1024];
            var rnd = new Random(12345);
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                int left = bytes;
                while (left > 0)
                {
                    int n = Math.Min(buf.Length, left);
                    rnd.NextBytes(buf);
                    fs.Write(buf, 0, n);
                    left -= n;
                }
            }
        }
    }
}
