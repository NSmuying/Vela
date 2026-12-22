// name_test.cs —— 验证昵称实时同步：A 认证后改名 → B 立刻看到；清空也同步。
// 编译：csc /nologo /target:exe /optimize+ /codepage:65001 /out:name_test.exe ^
//   /reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll ^
//   Vela.Brand.cs build\Vela.BuildInfo.cs Vela.Core.cs test\name_test.cs
using System;
using System.Diagnostics;
using System.Threading;

namespace Vela
{
    public static class NameTest
    {
        static Link Start(string server, string vip, string nick)
        {
            var cfg = new Cfg { Server = server, Group = "ngrp", Password = "npass", Vip = vip, LocalPort = 0 };
            var l = new Link();
            l.Nick = nick;
            string err;
            if (!l.Start(cfg, out err)) { Console.WriteLine("  启动失败: " + err); return null; }
            return l;
        }

        static bool WaitFor(Func<bool> cond, int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms) { if (cond()) return true; Thread.Sleep(100); }
            return cond();
        }

        public static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Environment.SetEnvironmentVariable("VELA_SKIP_TAP", "1");
            string port = "9731";
            var psi = new ProcessStartInfo("python",
                "server/vela_server.py --port " + port + " --group ngrp:npass --log-level WARNING")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
              WorkingDirectory = System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(NameTest).Assembly.Location), "..")) };
            var srv = Process.Start(psi);
            try
            {
                Thread.Sleep(1200);
                var a = Start("127.0.0.1:" + port, "192.168.9.20", "Alice");
                var b = Start("127.0.0.1:" + port, "192.168.9.21", "Bob");
                int pass = 0, fail = 0;
                Action<string, bool> Ck = delegate (string n, bool ok) { if (ok) { pass++; Console.WriteLine("  [PASS] " + n); } else { fail++; Console.WriteLine("  [FAIL] " + n); } };

                WaitFor(delegate { return a.Peers().Count >= 1 && b.Peers().Count >= 1; }, 8000);
                Ck("B 看到 A 的初始昵称 Alice", WaitFor(delegate { var p = b.Peers(); return p.Count > 0 && p[0].Name == "Alice"; }, 4000));
                Ck("A 看到 B 的初始昵称 Bob", WaitFor(delegate { var p = a.Peers(); return p.Count > 0 && p[0].Name == "Bob"; }, 4000));

                a.SendNick("Alice2");
                Ck("A 改名后 B 实时看到 Alice2", WaitFor(delegate { var p = b.Peers(); return p.Count > 0 && p[0].Name == "Alice2"; }, 4000));

                a.SendNick("");
                Ck("A 清空昵称后 B 看到空串", WaitFor(delegate { var p = b.Peers(); return p.Count > 0 && p[0].Name == ""; }, 4000));

                b.Stop(); a.Stop();
                Console.WriteLine("结果: " + pass + " 通过 / " + fail + " 失败");
                return fail == 0 ? 0 : 1;
            }
            finally
            {
                try { srv.Kill(); } catch (Exception) { }
            }
        }
    }
}
