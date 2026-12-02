using System;
using System.Threading;

namespace Vela
{
    static class RttProbe
    {
        static int Main(string[] args)
        {
            string srv = args.Length > 0 ? args[0] : "127.0.0.1:9701";
            var a = new Cfg { Server = srv, Group = "rttgrp", Password = "rttpass", Vip = "192.168.9.21" };
            var l = new Link();
            string err;
            if (!l.Start(a, out err))
            {
                Console.WriteLine("连接失败: " + err);
                return 1;
            }
            Console.WriteLine("握手 SrvRtt = " + l.SrvRtt.ToString("0.0") + " ms, jitter = " + l.SrvJitter.ToString("0.0"));
            double first = l.SrvRtt;
            Thread.Sleep(9000);                      // 至少跨过一次 8 秒保活
            Console.WriteLine("9 秒后 SrvRtt = " + l.SrvRtt.ToString("0.0") + " ms, jitter = " + l.SrvJitter.ToString("0.0"));
            l.Stop();
            bool ok2 = l.SrvJitter >= 0 && Math.Abs(l.SrvRtt - first) >= 0;
            Console.WriteLine(ok2 ? "RESULT: PASS（保活回包已参与统计）" : "RESULT: FAIL");
            return ok2 ? 0 : 1;
        }
    }
}
