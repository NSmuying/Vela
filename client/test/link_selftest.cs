// link_selftest.cs —— 用生产的 Link 类跑一次真实握手（不需要管理员权限）
// 依赖环境变量 VELA_SKIP_TAP=1 跳过 TAP 网卡，仅验证 握手→认证→回声→断开 链路
// 编译：csc /nologo /target:exe /optimize+ /codepage:65001 /out:link_selftest.exe /reference:System.dll,System.Core.dll Vela.Core.cs test\link_selftest.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace Vela
{
    public static class LinkSelfTest
    {
        static int _pass, _fail;

        static void Check(string name, bool ok, string detail)
        {
            if (ok) { _pass++; Console.WriteLine("  [PASS] " + name + " " + detail); }
            else { _fail++; Console.WriteLine("  [FAIL] " + name + " " + detail); }
        }

        public static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            string server = args.Length > 0 ? args[0] : "127.0.0.1:9610";
            string group = args.Length > 1 ? args[1] : "testgrp";
            string pass = args.Length > 2 ? args[2] : "pass123";

            Environment.SetEnvironmentVariable("VELA_SKIP_TAP", "1");
            Console.WriteLine("=== Vela Link 生产链路自测 ===  server=" + server);

            var cfg = new Cfg();
            cfg.Server = server;
            cfg.Group = group;
            cfg.Password = pass;
            cfg.Vip = "192.168.7.9";
            cfg.LocalPort = 0;

            var link = new Link();
            var steps = new List<string>();
            link.OnStep += delegate (string step, bool sOk, string detail)
            {
                steps.Add(step);
                Console.WriteLine("  [" + (sOk ? " OK " : "FAIL") + "] " + step + "  " + detail);
            };
            link.OnLog += delegate (string lv, string msg)
            {
                if (lv == "ERROR" || lv == "WARN") Console.WriteLine("  <" + lv + "> " + msg);
            };
            link.OnState += delegate (string st) { Console.WriteLine("  >> 状态: " + st); };

            string err;
            bool started = link.Start(cfg, out err);

            Check("Start 返回成功", started, started ? "" : ("err=" + err));
            if (!started) { Console.WriteLine("\n结果: " + _pass + " 通过 / " + _fail + " 失败"); return 1; }

            Check("状态=已连接", link.State == "已连接", "state=" + link.State);
            Check("回声测试（自适应 3 发）", link.EchoOk >= 3 && link.EchoAll >= 3, link.EchoOk + "/" + link.EchoAll);
            Check("拿到服务器 RTT", link.SrvRtt > 0, link.SrvRtt.ToString("0.0", CultureInfo.InvariantCulture) + " ms");
            Check("拿到了观察到的公网地址", link.PublicAddr.Length > 0, link.PublicAddr);
            Check("步骤数 >=6", steps.Count >= 6, "steps=" + steps.Count);
            Check("成员表为空(单人组)", link.Peers().Count == 0, "peers=" + link.Peers().Count);

            Thread.Sleep(1200);
            Check("运行 1.2 秒后仍在连接态", link.State == "已连接", "state=" + link.State);
            Check("RTT 仍在更新", link.SrvRtt > 0, link.SrvRtt.ToString("0.0", CultureInfo.InvariantCulture) + " ms");

            link.Stop();
            Check("Stop 后状态=未连接", link.State == "未连接", "state=" + link.State);

            Console.WriteLine("\n结果: " + _pass + " 通过 / " + _fail + " 失败");
            return _fail == 0 ? 0 : 1;
        }
    }
}
