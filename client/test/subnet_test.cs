using System;
using System.Net;

namespace Vela
{
    static class SubnetTest
    {
        static int _fail;
        static void Check(string name, bool ok, string detail = "")
        {
            Console.WriteLine((ok ? "  [OK]   " : "  [FAIL] ") + name + (detail == "" ? "" : "  —— " + detail));
            if (!ok) _fail++;
        }

        static int Main()
        {
            Console.WriteLine("== 虚拟网段解析 ==");

            IPAddress ip; int pfx; string err;

            Check("纯 IP 默认为 /24", Link.ParseVip("192.168.4.7", out ip, out pfx, out err) && pfx == 24 && ip.ToString() == "192.168.4.7");
            Check("带 /24", Link.ParseVip("10.99.7.7/24", out ip, out pfx, out err) && pfx == 24 && ip.ToString() == "10.99.7.7");
            Check("带 /16", Link.ParseVip("10.20.30.40/16", out ip, out pfx, out err) && pfx == 16);
            Check("带 /30", Link.ParseVip(" 172.16.0.2/30 ", out ip, out pfx, out err) && pfx == 30);
            Check("拒绝 /31", !Link.ParseVip("10.0.0.1/31", out ip, out pfx, out err));
            Check("拒绝 IPv6", !Link.ParseVip("fd00::7", out ip, out pfx, out err));
            Check("拒绝空值", !Link.ParseVip("   ", out ip, out pfx, out err));
            Check("拒绝乱写", !Link.ParseVip("192.168.4.7/24/8", out ip, out pfx, out err));

            Check("掩码 /24", Link.MaskFromPrefix(24) == "255.255.255.0", Link.MaskFromPrefix(24));
            Check("掩码 /16", Link.MaskFromPrefix(16) == "255.255.0.0", Link.MaskFromPrefix(16));
            Check("掩码 /8",  Link.MaskFromPrefix(8)  == "255.0.0.0",   Link.MaskFromPrefix(8));
            Check("掩码 /30", Link.MaskFromPrefix(30) == "255.255.255.252", Link.MaskFromPrefix(30));

            Console.WriteLine(_fail == 0 ? "RESULT: PASS" : "RESULT: FAIL (" + _fail + ")");
            return _fail == 0 ? 0 : 1;
        }
    }
}
