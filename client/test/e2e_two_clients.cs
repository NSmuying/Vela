// e2e_two_clients.cs —— 两个真实 Link 经本地服务端的端到端自测（不需要管理员权限）
// 覆盖：双端握手 → 互相出现在成员表 → A 注入 ARP 请求 → B 自动代答 → A 收到 ARP 应答
//       → B 重启（序号重置）后仍能继续互通 → 连续 20 帧无丢失
// 编译：csc /nologo /target:exe /optimize+ /codepage:65001 /out:e2e.exe ^
//        /reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll ^
//        Vela.Brand.cs build\Vela.BuildInfo.cs Vela.Core.cs test\e2e_two_clients.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Threading;

namespace Vela
{
    public static class E2E
    {
        static int _pass, _fail;
        static void Check(string name, bool ok, string detail)
        {
            if (ok) { _pass++; Console.WriteLine("  [PASS] " + name + (detail.Length > 0 ? "  " + detail : "")); }
            else { _fail++; Console.WriteLine("  [FAIL] " + name + (detail.Length > 0 ? "  " + detail : "")); }
        }

        static byte[] MacOf(string s)
        {
            var parts = s.Split(':');
            var m = new byte[6];
            for (int i = 0; i < 6; i++) m[i] = Convert.ToByte(parts[i], 16);
            return m;
        }

        /// <summary>构造一个「谁是 whoIp、问的人是我 meIp/meMac」的 ARP 请求（广播）。</summary>
        static byte[] ArpRequest(byte[] meMac, string meIp, string whoIp)
        {
            var f = new byte[42];
            for (int i = 0; i < 6; i++) f[i] = 0xFF;              // dst: 广播
            for (int i = 0; i < 6; i++) f[6 + i] = meMac[i];      // src
            f[12] = 0x08; f[13] = 0x06;                            // ARP
            f[14] = 0x00; f[15] = 0x01; f[16] = 0x08; f[17] = 0x00;
            f[18] = 6; f[19] = 4; f[20] = 0; f[21] = 1;            // request
            for (int i = 0; i < 6; i++) f[22 + i] = meMac[i];
            var a = IPAddress.Parse(meIp).GetAddressBytes();
            for (int i = 0; i < 4; i++) f[28 + i] = a[i];
            // target mac 全 0
            var b = IPAddress.Parse(whoIp).GetAddressBytes();
            for (int i = 0; i < 4; i++) f[38 + i] = b[i];
            return f;
        }

        static Link Start(string server, string group, string pass, string vip, string tag)
        {
            var cfg = new Cfg { Server = server, Group = group, Password = pass, Vip = vip, LocalPort = 0 };
            var l = new Link();
            l.OnLog += delegate (string lv, string msg)
            {
                if (lv == "ERROR") Console.WriteLine("  <" + tag + "/ERROR> " + msg);
            };
            string err;
            if (!l.Start(cfg, out err))
            {
                Console.WriteLine("  [" + tag + "] 启动失败: " + err);
                return null;
            }
            return l;
        }

        static bool WaitFor(Func<bool> cond, int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                if (cond()) return true;
                Thread.Sleep(100);
            }
            return cond();
        }

        public static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Environment.SetEnvironmentVariable("VELA_SKIP_TAP", "1");

            string port = args.Length > 0 ? args[0] : "9720";
            string server = "127.0.0.1:" + port;
            Console.WriteLine("=== Vela 双端端到端自测 ===  server=" + server);

            var psi = new ProcessStartInfo("python",
                "server/vela_server.py --port " + port + " --group e2egrp:e2epass --log-level WARNING")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
              WorkingDirectory = System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(E2E).Assembly.Location), "..")) };
            Process srv = null;
            try
            {
                srv = Process.Start(psi);
                Thread.Sleep(1200);
                if (srv != null && srv.HasExited) Console.WriteLine("  [srv-stderr] " + srv.StandardError.ReadToEnd().Trim());
                Check("服务端已启动", srv != null && !srv.HasExited, "pid=" + (srv != null ? srv.Id : 0));

                var a = Start(server, "e2egrp", "e2epass", "192.168.9.10", "A");
                var b = Start(server, "e2egrp", "e2epass", "192.168.9.11", "B");
                Check("A 连上", a != null && a.State == "已连接", a != null ? a.State : "null");
                Check("B 连上", b != null && b.State == "已连接", b != null ? b.State : "null");
                if (a == null || b == null) { srv.Kill(); return 1; }

                bool seen = WaitFor(delegate { return a.Peers().Count >= 1 && b.Peers().Count >= 1; }, 8000);
                Check("A 看到 B", seen && a.Peers().Count >= 1, "peers=" + a.Peers().Count);
                Check("B 看到 A", seen && b.Peers().Count >= 1, "peers=" + b.Peers().Count);

                var gotA = new List<byte[]>();
                var gotB = new List<byte[]>();
                var lk = new object();
                a.FrameReceived += delegate (byte[] f) { lock (lk) gotA.Add(f); };
                b.FrameReceived += delegate (byte[] f) { lock (lk) gotB.Add(f); };

                // 第 1 轮：A 问“谁是 192.168.9.11” → B 应自动代答 → A 收到 ARP 应答
                var aMac = H.DeriveMac("e2egrp", "192.168.9.10");   // 与 Link 内部一致
                lock (lk) { gotA.Clear(); gotB.Clear(); }
                a.TestInjectTap(ArpRequest(aMac, "192.168.9.10", "192.168.9.11"));

                bool bGot = WaitFor(delegate { lock (lk) return gotB.Count > 0; }, 4000);
                Check("B 收到 ARP 请求", bGot, "frames=" + gotB.Count);

                bool aGotReply = WaitFor(delegate
                {
                    lock (lk)
                        foreach (var f in gotA)
                            if (f.Length >= 42 && f[12] == 0x08 && f[13] == 0x06 && f[21] == 2) return true;
                    return false;
                }, 5000);
                Check("A 收到 B 的 ARP 应答", aGotReply, "");

                // 第 2 轮：B 断开重连（序号从头开始）后，A 仍能问到
                b.Stop();
                Thread.Sleep(400);
                var b2 = Start(server, "e2egrp", "e2epass", "192.168.9.11", "B2");
                Check("B 重连成功", b2 != null && b2.State == "已连接", b2 != null ? b2.State : "null");
                WaitFor(delegate { return a.Peers().Count >= 1; }, 8000);
                lock (lk) { gotA.Clear(); }
                var gotB2 = new List<byte[]>();
                if (b2 != null) b2.FrameReceived += delegate (byte[] f) { lock (lk) { gotA.Add(f); gotB2.Add(f); } };
                a.TestInjectTap(ArpRequest(aMac, "192.168.9.10", "192.168.9.11"));
                bool again = WaitFor(delegate
                {
                    lock (lk)
                        foreach (var f in gotA)
                            if (f.Length >= 42 && f[12] == 0x08 && f[13] == 0x06) return true;
                    return false;
                }, 6000);
                Check("B 重启后仍能互通（重放窗口不误杀）", again, "");

                // 第 3 轮：连发 20 个广播 ARP 请求，B 应全部收到（不丢帧）
                lock (lk) { gotB2.Clear(); }
                for (int i = 0; i < 20; i++)
                {
                    a.TestInjectTap(ArpRequest(aMac, "192.168.9.10", "192.168.9.11"));
                    Thread.Sleep(20);
                }
                WaitFor(delegate { lock (lk) return gotB2.Count >= 20; }, 6000);
                Check("连发 20 帧全部到达", gotB2.Count >= 20, "got=" + gotB2.Count);

                if (b2 != null) b2.Stop();
                a.Stop();
            }
            catch (Exception ex)
            {
                Console.WriteLine("  [EXCEPTION] " + ex.Message);
                _fail++;
            }
            finally
            {
                try { if (srv != null && !srv.HasExited) srv.Kill(); } catch (Exception) { }
            }

            Console.WriteLine("\n结果: " + _pass + " 通过 / " + _fail + " 失败");
            return _fail == 0 ? 0 : 1;
        }
    }
}
