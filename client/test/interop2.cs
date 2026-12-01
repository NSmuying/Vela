// Vela v2 跨语言互操测：C# 客户端实现 <-> Python 服务端
// 编译：csc /target:exe /codepage:65001 /out:interop2.exe /reference:System.dll,System.Core.dll Vela.Core.cs test\interop2.cs
// 运行：interop2.exe 127.0.0.1:9600 组名:密码

using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Vela
{
    static class InteropMain
    {
        static int _pass, _fail;
        static IPEndPoint _srv;

        static void Ok(string name, bool cond, string detail)
        {
            if (cond) { _pass++; Console.WriteLine("[ OK ] " + name + (detail == null ? "" : "  -- " + detail)); }
            else { _fail++; Console.WriteLine("[FAIL] " + name + (detail == null ? "" : "  -- " + detail)); }
        }

        static byte[] Hex(string s)
        {
            var parts = s.Split(' ');
            var b = new byte[parts.Length];
            for (int i = 0; i < parts.Length; i++) b[i] = Convert.ToByte(parts[i], 16);
            return b;
        }

        static byte[] Slice(byte[] b, int off, int len)
        {
            var r = new byte[len];
            Buffer.BlockCopy(b, off, r, 0, len);
            return r;
        }

        class Cli
        {
            public Socket S;
            public byte[] Mac, Vip;
            public uint Seq = 1;
            public string Group, Pass;

            public Cli(string group, string pass, byte[] mac, byte[] vip)
            {
                Group = group; Pass = pass; Mac = mac; Vip = vip;
                S = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                S.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                S.ReceiveTimeout = 200;
            }

            public int LocalPort { get { return ((IPEndPoint)S.LocalEndPoint).Port; } }

            public void Raw(byte[] pkt) { S.SendTo(pkt, _srv); }
            public void Send(byte t, byte[] payload) { Raw(Pkt.Build(t, Mac, Mac, Seq++, payload, 0)); }

            public Pkt Pump(int ms, params byte[] types)
            {
                var buf = new byte[2048];
                var stop = DateTime.UtcNow.AddMilliseconds(ms);
                while (DateTime.UtcNow < stop)
                {
                    try
                    {
                        EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                        int n = S.ReceiveFrom(buf, ref from);
                        if (n <= 0) continue;
                        var p = Pkt.Parse(buf, n);
                        if (p == null) continue;
                        if (types == null || types.Length == 0) return p;
                        foreach (var t in types) if (t == p.Type) return p;
                    }
                    catch (SocketException) { }
                }
                return null;
            }

            public byte[] Master { get { return H.Sha256("vela|v2|" + Group + "|" + Pass); } }

            public byte[] Hello(out byte[] nonceC)
            {
                nonceC = H.Rand(16);
                var gb = Encoding.UTF8.GetBytes(Group);
                return H.Concat(nonceC, new[] { (byte)gb.Length }, gb);
            }

            public byte[] AuthPayload(byte[] nonceC, byte[] nonceS, byte[] cookie)
            {
                var gb = Encoding.UTF8.GetBytes(Group);
                var proof = H.Hmac(Master, Encoding.ASCII.GetBytes("auth|2|"),
                                   nonceC, nonceS, cookie, Mac, Vip, gb);
                return H.Concat(Mac, Vip, new[] { (byte)gb.Length }, gb, proof, nonceC, nonceS, cookie);
            }

            public void Close() { try { S.Close(); } catch (Exception) { } }
        }

        static int DoHandshake(Cli c, out string detail, out byte[] authPkt)
        {
            detail = "";
            authPkt = null;
            byte[] nonceC;
            var hello = c.Hello(out nonceC);
            c.Send(K.THello, hello);
            var ch = c.Pump(1200, K.TChallenge, K.TAuthFail);
            if (ch == null) { detail = "没有应答"; return -1; }
            if (ch.Type == K.TAuthFail)
            {
                int s0 = ch.Payload.Length > 0 ? ch.Payload[0] : -1;
                detail = "HELLO 就被拒：status=" + s0;
                return s0;
            }
            if (ch.Payload.Length < 40) { detail = "CHALLENGE 长度不对 " + ch.Payload.Length; return -1; }
            var echoNonce = Slice(ch.Payload, 0, 16);
            if (!H.CtEq(echoNonce, nonceC)) { detail = "CHALLENGE 没有回显 nonce_c（可能是伪造应答）"; return -1; }
            var nonceS = Slice(ch.Payload, 16, 16);
            var cookie = Slice(ch.Payload, 32, 8);

            var auth = c.AuthPayload(nonceC, nonceS, cookie);
            var pkt = Pkt.Build(K.TAuth, c.Mac, c.Mac, c.Seq++, auth, 0);
            authPkt = pkt;
            c.Raw(pkt);
            var r = c.Pump(2000, K.TAuthOk, K.TAuthFail);
            if (r == null) { detail = "AUTH 没有应答"; return -1; }
            if (r.Type == K.TAuthFail)
            {
                int st = r.Payload.Length > 0 ? r.Payload[0] : -1;
                detail = "AUTH 被拒 status=" + st + (r.Payload.Length > 1 ? " extra=" + r.Payload[1] : "");
                return st;
            }
            if (r.Payload.Length < 8) { detail = "AUTH_OK 长度不对"; return -1; }
            detail = "status=" + r.Payload[0] + " 服务器看到的我=" + H.IpFrom(r.Payload, 2) + ":" + H.U16(r.Payload, 6);
            return r.Payload[0];
        }

        static void Main(string[] args)
        {
            string ep = args.Length > 0 ? args[0] : "127.0.0.1:9600";
            string ga = args.Length > 1 ? args[1] : "test:testpass";
            int i = ep.IndexOf(':');
            _srv = new IPEndPoint(IPAddress.Parse(ep.Substring(0, i)), int.Parse(ep.Substring(i + 1)));
            int j = ga.IndexOf(':');
            string group = ga.Substring(0, j), pass = ga.Substring(j + 1);

            Console.WriteLine("== Vela v2 互操作测试 ==");
            Console.WriteLine("服务器 " + _srv + "  组 " + group);

            var c1 = new Cli(group, pass, Hex("02 11 22 33 44 55"), Hex("C0 A8 07 02"));
            string d;
            byte[] auth1;
            int st = DoHandshake(c1, out d, out auth1);
            Ok("HELLO -> CHALLENGE -> AUTH -> AUTH_OK", st == K.SOk, d);
            Ok("AUTH_OK 回显我的地址/端口", d.IndexOf(c1.LocalPort.ToString()) >= 0, d);

            var mem = c1.Pump(800, K.TMembers);
            Ok("收到 MEMBERS 推送", mem != null && mem.Payload.Length >= 1,
               mem == null ? "没收到" : ("成员数=" + mem.Payload[0] + " 长度=" + mem.Payload.Length));

            int echoOk = 0;
            for (int k = 0; k < 3; k++)
            {
                var nonce = H.Rand(8);
                c1.Send(K.TEcho, nonce);
                var e = c1.Pump(800, K.TEchoAck);
                if (e != null && e.Payload.Length >= 8 && H.CtEq(Slice(e.Payload, 0, 8), nonce)) echoOk++;
            }
            Ok("ECHO -> ECHO_ACK 回显", echoOk == 3, echoOk + "/3");

            var payload = new byte[60];
            for (int k = 0; k < 60; k++) payload[k] = (byte)k;
            var dpkt = Pkt.Build(K.TData, c1.Mac, K.Broadcast, c1.Seq++, payload, 0);
            c1.Raw(dpkt);
            Thread.Sleep(120);
            c1.Raw(dpkt);
            Thread.Sleep(120);
            var alive = H.Rand(8);
            c1.Send(K.TEcho, alive);
            var e2 = c1.Pump(800, K.TEchoAck);
            Ok("重放同 seq 的包被丢弃后服务器仍正常",
               e2 != null && H.CtEq(Slice(e2.Payload, 0, 8), alive), e2 == null ? "ECHO 无应答" : "ok");

            var c2 = new Cli(group, "wrong-password", Hex("02 11 22 33 44 66"), Hex("C0 A8 07 03"));
            int st2 = DoHandshake(c2, out d, out auth1);
            Ok("错密码被拒 S_BAD_PROOF=3", st2 == K.SBadProof, d);

            var c3 = new Cli("no-such-group", pass, Hex("02 11 22 33 44 67"), Hex("C0 A8 07 04"));
            int st3 = DoHandshake(c3, out d, out auth1);
            Ok("未知组在 HELLO 阶段被拒 S_NO_GROUP=4", st3 == K.SNoGroup, d);

            var c4 = new Cli(group, pass, Hex("02 11 22 33 44 68"), Hex("C0 A8 07 02"));
            int st4 = DoHandshake(c4, out d, out auth1);
            Ok("同 VIP 不同 MAC 被拒 S_VIP_CONFLICT=2", st4 == K.SVipConflict, d);

            byte[] nonceC2;
            var hello2 = c1.Hello(out nonceC2);
            c1.Send(K.THello, hello2);
            var ch2 = c1.Pump(1200, K.TChallenge);
            bool staleOk = false;
            if (ch2 != null && ch2.Payload.Length >= 40)
            {
                var ns = Slice(ch2.Payload, 16, 16);
                var fake = new byte[8];
                for (int k = 0; k < 8; k++) fake[k] = (byte)(k + 1);
                c1.Raw(Pkt.Build(K.TAuth, c1.Mac, c1.Mac, c1.Seq++, c1.AuthPayload(nonceC2, ns, fake), 0));
                var r = c1.Pump(1200, K.TAuthFail, K.TAuthOk);
                staleOk = r != null && r.Type == K.TAuthFail && r.Payload.Length > 0 && r.Payload[0] == K.SBadProof;
            }
            Ok("伪造 cookie 被拒（防伪造/防重放应答）", staleOk, null);

            var bad = Pkt.Build(K.THello, c1.Mac, c1.Mac, c1.Seq++, hello2, 0);
            bad[4] = 9;
            c1.Raw(bad);
            var rv = c1.Pump(1000, K.TAuthFail);
            Ok("协议版本不符被拒 S_BAD_VER=7", rv != null && rv.Payload.Length > 0 && rv.Payload[0] == K.SBadVer, null);

            var rnd = new Random(7);
            for (int k = 0; k < 20; k++)
            {
                var junk = new byte[rnd.Next(0, 80)];
                rnd.NextBytes(junk);
                if (k % 3 == 0 && junk.Length > 5)
                {
                    Buffer.BlockCopy(K.Magic, 0, junk, 0, 4);
                    junk[4] = (byte)K.Proto;
                }
                c1.Raw(junk);
            }
            Thread.Sleep(200);
            var probe = H.Rand(8);
            c1.Send(K.TEcho, probe);
            var e3 = c1.Pump(900, K.TEchoAck);
            Ok("20 个畸形包后服务器仍正常", e3 != null && H.CtEq(Slice(e3.Payload, 0, 8), probe), null);

            c1.Send(K.TBye, new byte[0]);
            Thread.Sleep(200);

            Console.WriteLine();
            Console.WriteLine("== 通过 " + _pass + " 项，失败 " + _fail + " 项 ==");
            Environment.ExitCode = _fail == 0 ? 0 : 1;
        }
    }
}
