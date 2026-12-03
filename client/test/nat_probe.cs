using System;
using System.Net;

namespace Vela
{
    static class NatProbeTest
    {
        static int Main(string[] args)
        {
            if (args.Length < 1)
            {
                Console.WriteLine("用法: nat_probe.exe <host:port> [natPort]");
                return 2;
            }
            string[] hp = args[0].Split(':');
            var server = new IPEndPoint(IPAddress.Parse(hp[0]), int.Parse(hp[1]));
            int natPort = args.Length > 1 ? int.Parse(args[1]) : 0;

            int fail = 0;
            var r = NatProbe.Run(server, natPort, delegate(string s) { Console.WriteLine("  · " + s); }, 900);

            Console.WriteLine();
            Console.WriteLine("类型      : " + r.Kind);
            Console.WriteLine("打洞成功率: " + r.PunchText);
            Console.WriteLine("稳定性    : " + (r.Stable ? "稳定" : "不稳定"));
            Console.WriteLine("端口保持  : " + (r.PortPreserving ? "是" : "否"));
            Console.WriteLine("随目的变化: " + (r.DestDependent ? "是" : "否"));
            Console.WriteLine("耗时      : " + (int)r.ElapsedMs + " ms");
            Console.WriteLine("结论      : " + r.Advice);
            Console.WriteLine();
            Console.WriteLine(r.Detail);

            if (r.Kind == "无法判定") { Console.WriteLine("FAIL: 没有拿到判定结果"); fail++; }
            if (string.IsNullOrEmpty(r.Advice)) { Console.WriteLine("FAIL: 缺少结论文案"); fail++; }
            if (r.PunchLevel < 0 || r.PunchLevel > 2) { Console.WriteLine("FAIL: PunchLevel 越界"); fail++; }

            Console.WriteLine(fail == 0 ? "RESULT: PASS" : "RESULT: FAIL " + fail);
            return fail;
        }
    }
}
