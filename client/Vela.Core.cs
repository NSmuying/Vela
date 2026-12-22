// Vela 客户端 v2.0 —— 点对点虚拟局域网
// 编译： csc /target:winexe /win32manifest:app.manifest /out:Vela.exe ... Vela.cs
//
// 设计要点
//   1) 连接必须先「证明」：HELLO(服务器回答 my nonce) → AUTH(HMAC 证明) → ECHO×5
//      三步全过才显示已连接，杜绝"看起来连上其实不通"的假连接
//   2) 数据端到端加密：只有组内成员能解开，服务器只是转发密文
//   3) 每包带序号 + HMAC，重放被接收方和服务端双向丢弃
//   4) 自带诊断页 + 日志页，出问题能自己定位
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Vela
{
    // ------------------------------------------------------------------ 常量
    static class K
    {
        public const string Ver = "1.7.7";
        public const int Proto = 2;
        public const int HdrLen = 34;
        public const int TapMtu = 1290;
        public const int MaxPayload = 1400;

        public const byte THello = 1, TChallenge = 2, TAuth = 3, TAuthOk = 4, TAuthFail = 5;
        public const byte TEcho = 6, TEchoAck = 7, TMembers = 8, TData = 9, TBye = 10;
        public const byte TName = 15, TNames = 16;
        public const byte TProbe = 11, TAck = 12;
        public const byte TNatProbe = 13, TNatReply = 14;

        public const byte SOk = 0, SVipConflict = 2, SBadProof = 3, SNoGroup = 4,
                          SNeedAuth = 5, SRateLimit = 6, SBadVer = 7, SFull = 8;

        public static readonly byte[] Magic = { (byte)'V', (byte)'E', (byte)'L', (byte)'A' };
        public static readonly byte[] Broadcast = { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };

        public static string StatusText(int s)
        {
            switch (s)
            {
                case SOk: return "成功";
                case SVipConflict: return "虚拟 IP 和组内其他人冲突";
                case SBadProof: return "密码不对（认证失败）";
                case SNoGroup: return "服务器上没有配置这个组";
                case SNeedAuth: return "还没认证就被要求发数据";
                case SRateLimit: return "请求太频繁被服务器限速";
                case SBadVer: return "客户端和服务器协议版本不一致";
                case SFull: return "这个组已经满员（最多 32 人）";
                default: return "未知状态 " + s;
            }
        }
    }

    // ------------------------------------------------------------------ 工具
    static class H
    {
        public static string Mac(byte[] m)
        {
            if (m == null || m.Length < 6) return "?";
            var sb = new StringBuilder();
            for (int i = 0; i < 6; i++)
            {
                if (i > 0) sb.Append(':');
                sb.Append(m[i].ToString("x2"));
            }
            return sb.ToString();
        }

        public static byte[] Concat(params byte[][] arr)
        {
            int n = 0;
            foreach (var a in arr) if (a != null) n += a.Length;
            var r = new byte[n];
            int o = 0;
            foreach (var a in arr)
            {
                if (a == null) continue;
                Buffer.BlockCopy(a, 0, r, o, a.Length);
                o += a.Length;
            }
            return r;
        }

        public static bool MacEq(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length < 6 || b.Length < 6) return false;
            for (int i = 0; i < 6; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public static bool IsBcast(byte[] m)
        {
            for (int i = 0; i < 6; i++) if (m[i] != 0xFF) return false;
            return true;
        }

        public static IPAddress IpFrom(byte[] b, int off)
        {
            return new IPAddress(new[] { b[off], b[off + 1], b[off + 2], b[off + 3] });
        }

        public static ushort U16(byte[] b, int off) { return (ushort)(b[off] | (b[off + 1] << 8)); }
        public static void PutU16(byte[] b, int off, ushort v) { b[off] = (byte)v; b[off + 1] = (byte)(v >> 8); }
        public static uint U32(byte[] b, int off)
        {
            return (uint)(b[off] | (b[off + 1] << 8) | (b[off + 2] << 16) | (b[off + 3] << 24));
        }
        public static void PutU32(byte[] b, int off, uint v)
        {
            b[off] = (byte)v; b[off + 1] = (byte)(v >> 8); b[off + 2] = (byte)(v >> 16); b[off + 3] = (byte)(v >> 24);
        }
        public static void PutU64(byte[] b, int off, ulong v)
        {
            for (int i = 0; i < 8; i++) b[off + i] = (byte)(v >> (8 * i));
        }
        public static ulong U64(byte[] b, int off)
        {
            ulong v = 0;
            for (int i = 7; i >= 0; i--) v = (v << 8) | b[off + i];
            return v;
        }

        public static byte[] Rand(int n)
        {
            var b = new byte[n];
            using (var r = new RNGCryptoServiceProvider()) r.GetBytes(b);
            return b;
        }

        public static byte[] Hmac(byte[] key, params byte[][] parts)
        {
            using (var h = new HMACSHA256(key))
            {
                foreach (var p in parts) if (p != null && p.Length > 0) h.TransformBlock(p, 0, p.Length, null, 0);
                h.TransformFinalBlock(new byte[0], 0, 0);
                return h.Hash;
            }
        }

        public static byte[] Sha256(string s)
        {
            using (var h = SHA256.Create()) return h.ComputeHash(Encoding.UTF8.GetBytes(s));
        }

        // HMAC-SHA256 做计数器模式密钥流（纯托管、跨平台、比 AES 在这里更省事）
        public static byte[] Xor(byte[] key, byte[] iv, byte[] data)
        {
            var outp = new byte[data.Length];
            if (data.Length == 0) return outp;
            using (var h = new HMACSHA256(key))
            {
                var buf = new byte[iv.Length + 4];
                Buffer.BlockCopy(iv, 0, buf, 0, iv.Length);
                int blocks = (data.Length + 31) / 32;
                for (int i = 0; i < blocks; i++)
                {
                    buf[iv.Length] = (byte)(i >> 24);
                    buf[iv.Length + 1] = (byte)(i >> 16);
                    buf[iv.Length + 2] = (byte)(i >> 8);
                    buf[iv.Length + 3] = (byte)i;
                    var ks = h.ComputeHash(buf);
                    int n = Math.Min(32, data.Length - i * 32);
                    for (int j = 0; j < n; j++) outp[i * 32 + j] = (byte)(data[i * 32 + j] ^ ks[j]);
                }
            }
            return outp;
        }

        public static bool CtEq(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int d = 0;
            for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i];
            return d == 0;
        }

        public static byte[] DeriveMac(string group, string vip)
        {
            var h = Sha256("mac|" + group + "|" + vip);
            return new[] { (byte)0x02, h[0], h[1], h[2], h[3], h[4] };
        }
    }

    // ------------------------------------------------------------------ 报文
    class Pkt
    {
        public byte Type, Flags;
        public byte[] Src, Dst;
        public uint Seq;
        public long Ts;
        public byte[] Payload;
        public byte[] Raw;      // 原始头（用于校验签名）

        public static Pkt Parse(byte[] b, int len)
        {
            if (b == null) return null;
            if (len > b.Length) len = b.Length;          // 防御：长度来自 UDP 回调，理论上不会越界
            if (len < K.HdrLen) return null;
            for (int i = 0; i < 4; i++) if (b[i] != K.Magic[i]) return null;
            if (b[4] != K.Proto) return null;
            var p = new Pkt();
            p.Type = b[5];
            p.Flags = b[6];
            p.Src = new byte[6];
            p.Dst = new byte[6];
            Buffer.BlockCopy(b, 8, p.Src, 0, 6);
            Buffer.BlockCopy(b, 14, p.Dst, 0, 6);
            p.Seq = H.U32(b, 20);
            p.Ts = (long)H.U64(b, 24);
            int plen = H.U16(b, 32);
            if (plen > len - K.HdrLen) plen = len - K.HdrLen;
            p.Payload = new byte[plen];
            Buffer.BlockCopy(b, K.HdrLen, p.Payload, 0, plen);
            p.Raw = new byte[K.HdrLen];
            Buffer.BlockCopy(b, 0, p.Raw, 0, K.HdrLen);
            return p;
        }

        public static byte[] Build(byte type, byte[] src, byte[] dst, uint seq, byte[] payload, byte flags)
        {
            if (payload == null) payload = new byte[0];
            if (payload.Length > 0xFFFF)
                throw new ArgumentException("payload too large: " + payload.Length);
            var b = new byte[K.HdrLen + payload.Length];
            Buffer.BlockCopy(K.Magic, 0, b, 0, 4);
            b[4] = K.Proto;
            b[5] = type;
            b[6] = flags;
            b[7] = 0;
            Buffer.BlockCopy(src, 0, b, 8, 6);
            Buffer.BlockCopy(dst, 0, b, 14, 6);
            H.PutU32(b, 20, seq);
            H.PutU64(b, 24, (ulong)DateTime.UtcNow.Ticks);
            H.PutU16(b, 32, (ushort)payload.Length);
            Buffer.BlockCopy(payload, 0, b, K.HdrLen, payload.Length);
            return b;
        }

        public byte[] HeaderBytes(byte type, byte[] src, byte[] dst, uint seq, int plen)
        {
            var b = new byte[K.HdrLen];
            Buffer.BlockCopy(K.Magic, 0, b, 0, 4);
            b[4] = K.Proto;
            b[5] = type;
            b[6] = 0;
            Buffer.BlockCopy(src, 0, b, 8, 6);
            Buffer.BlockCopy(dst, 0, b, 14, 6);
            H.PutU32(b, 20, seq);
            H.PutU64(b, 24, (ulong)DateTime.UtcNow.Ticks);
            H.PutU16(b, 32, (ushort)plen);
            return b;
        }
    }

    // ------------------------------------------------------------------ TAP
    class TapInfo
    {
        public string Guid, ConnName, Desc, DevicePath;
        public int Score;   // 越大越优先：干净的 TAP-Windows 高于被第三方软件改名的 TAP
    }


    /// <summary>NAT 类型探测结果。</summary>
    public class NatResult
    {
        public string Kind = "无法判定";
        public bool Public, Stable, PortPreserving, DestDependent;
        public string Detail = "";
        public string Advice = "";
        public int PunchLevel;                 // 2=高 1=中 0=低
        public double ElapsedMs;
        public string PunchText { get { return PunchLevel >= 2 ? "高" : PunchLevel == 1 ? "中" : "低"; } }
    }

    /// <summary>用独立临时 socket 向服务器询问「你看到的我是什么地址」，据此判断 NAT 类型。</summary>
    public static class NatProbe
    {
        static byte[] PackProbe(byte[] nonce)
        {
            return Pkt.Build(K.TNatProbe, new byte[6], new byte[6], 0, nonce, 0);
        }

        static IPEndPoint Ask(Socket s, IPEndPoint server, int timeoutMs, Action<string> step, string tag)
        {
            var nonce = H.Rand(8);
            try { s.SendTo(PackProbe(nonce), server); }
            catch (Exception ex) { if (step != null) step(tag + " 发送失败：" + ex.Message); return null; }

            var buf = new byte[1500];
            var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (true)
            {
                int left = (int)(until - DateTime.UtcNow).TotalMilliseconds;
                if (left <= 0) break;
                s.ReceiveTimeout = Math.Max(50, left);
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                int n;
                try { n = s.ReceiveFrom(buf, ref from); }
                catch (Exception) { break; }
                var p = Pkt.Parse(buf, n);
                if (p == null || p.Type != K.TNatReply || p.Payload.Length < 14) continue;
                bool same = true;
                for (int i = 0; i < 8; i++) if (p.Payload[i] != nonce[i]) { same = false; break; }
                if (!same) continue;
                var ip = new IPAddress(new[] { p.Payload[8], p.Payload[9], p.Payload[10], p.Payload[11] });
                int port = p.Payload[12] | (p.Payload[13] << 8);
                return new IPEndPoint(ip, port);
            }
            if (step != null) step(tag + " 无应答（" + timeoutMs + "ms）");
            return null;
        }

        public static NatResult Run(IPEndPoint server, int natPort, Action<string> step, int timeoutMs)
        {
            var r = new NatResult();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Socket s = null;
            try
            {
                s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                s.Bind(new IPEndPoint(IPAddress.Any, 0));
                var local = (IPEndPoint)s.LocalEndPoint;
                if (step != null) step("本地端口 " + local.Port + "，探测 " + server);

                var o1 = Ask(s, server, timeoutMs, step, "第 1 次");
                if (o1 == null) { r.Detail = "服务器没有回应 NAT 探测"; r.Advice = "先确认服务器可达、UDP 端口已放行"; return r; }
                if (step != null) step("服务器看到我：" + o1);
                var o2 = Ask(s, server, timeoutMs, step, "第 2 次");
                var o3 = Ask(s, server, timeoutMs, step, "第 3 次");

                r.Stable = o2 != null && o3 != null && o2.Equals(o1) && o3.Equals(o1);
                r.PortPreserving = o1.Port == local.Port;
                r.Public = o1.Port == local.Port && IsLocalAddress(o1.Address);

                if (natPort > 0)
                {
                    var o4 = Ask(s, new IPEndPoint(server.Address, natPort), timeoutMs, step, "换端口");
                    if (o4 != null)
                    {
                        r.DestDependent = o4.Port != o1.Port;
                        if (step != null) step("换目的地后看到：" + o4);
                    }
                    else if (step != null) step("备用端口没开，跳过「随目的地变化」");
                }

                if (r.Public) { r.Kind = "公网"; r.PunchLevel = 2; r.Advice = "本机地址直接可达，对方可直连。"; }
                else if (!r.Stable || r.DestDependent) { r.Kind = "对称 NAT"; r.PunchLevel = 0; r.Advice = "映射随目的地变化，打洞成功率低，预计走中转。"; }
                else if (r.PortPreserving) { r.Kind = "锥形（端口保持）"; r.PunchLevel = 2; r.Advice = "映射稳定且端口保持，打洞成功率较高。"; }
                else { r.Kind = "锥形（端口不保持）"; r.PunchLevel = 1; r.Advice = "映射稳定但端口被改写，打洞有一定概率。"; }

                r.Detail =
                    "映射稳定性    " + (r.Stable ? "✓ 稳定（3 次一致）" : "✗ 不稳定（3 次观测不同）") + "\n" +
                    "端口保持      " + (r.PortPreserving ? "✓ 是" : "✗ 否（本地 " + local.Port + " → 观测 " + o1.Port + "）") + "\n" +
                    "随目的地变化  " + (natPort > 0 ? (r.DestDependent ? "✓ 是" : "✗ 否") : "— 未测（服务器未开备用端口）") + "\n" +
                    "过滤行为      — 需组内其他成员配合深度检测";
                return r;
            }
            catch (Exception ex)
            {
                r.Detail = ex.Message;
                return r;
            }
            finally
            {
                sw.Stop();
                r.ElapsedMs = sw.Elapsed.TotalMilliseconds;
                try { if (s != null) s.Close(); } catch (Exception) { }
                if (step != null) step("完成：" + r.Kind + "（" + (int)r.ElapsedMs + "ms）");
            }
        }

        static bool IsLocalAddress(IPAddress ip)
        {
            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                        if (ua.Address.Equals(ip)) return true;
                }
            }
            catch (Exception) { }
            return false;
        }
    }

    static class Tap
    {
        const string ClassKey = @"SYSTEM\CurrentControlSet\Control\Class\{4D36E972-E325-11CE-BFC1-08002BE10318}";

        public static List<TapInfo> List()
        {
            var list = new List<TapInfo>();
            try
            {
                using (var cls = Registry.LocalMachine.OpenSubKey(ClassKey))
                {
                    if (cls == null) return list;
                    foreach (var sub in cls.GetSubKeyNames())
                    {
                        if (sub.Length != 4) continue;
                        using (var k = cls.OpenSubKey(sub))
                        {
                            if (k == null) continue;
                            string comp = k.GetValue("ComponentId") as string;
                            string desc = k.GetValue("DriverDesc") as string;
                            string guid = k.GetValue("NetCfgInstanceId") as string;
                            string netaddr = k.GetValue("NetworkAddress") as string;
                            if (guid == null) continue;
                            bool isTap = (comp != null && comp.ToLower() == "tap0901")
                                      || (desc != null && desc.IndexOf("TAP-Windows", StringComparison.OrdinalIgnoreCase) >= 0)
                                      || (desc != null && desc.IndexOf("TAP-Win32", StringComparison.OrdinalIgnoreCase) >= 0);
                            if (!isTap) continue;
                            var t = new TapInfo();
                            t.Guid = guid.Trim('{', '}');
                            t.Desc = desc ?? "TAP";
                            t.ConnName = ConnNameOf(t.Guid);
                            t.DevicePath = @"\\.\Global\{" + t.Guid + @"}.tap";
                            t.Score = ScoreOf(t);
                            list.Add(t);
                        }
                    }
                }
            }
            catch (Exception) { }
            list.Sort(delegate (TapInfo a, TapInfo b) { return b.Score.CompareTo(a.Score); });
            return list;
        }

        // 第三方加速器（迅游 / 网易UU / OpenVPN 等）用的是同一个 tap0901 驱动，
        // 描述里同样带 TAP-Windows，会跟我们的网卡抢。这里按「描述是否原厂 + 连接名是否被改过」打分。
        static int ScoreOf(TapInfo t)
        {
            int sc = 0;
            string desc = t.Desc ?? "";
            string conn = t.ConnName ?? "";
            if (desc.IndexOf("TAP-Windows Adapter V9", StringComparison.OrdinalIgnoreCase) >= 0) sc += 50;
            if (desc.IndexOf("TAP-Win32", StringComparison.OrdinalIgnoreCase) >= 0) sc += 40;
            if (conn == "本地连接") sc += 20;
            if (conn.StartsWith("以太网")) sc -= 40;                       // 被改名的多半是加速器
            if (desc.IndexOf("VeryKuai", StringComparison.OrdinalIgnoreCase) >= 0) sc -= 60;
            if (desc.IndexOf("UU", StringComparison.OrdinalIgnoreCase) >= 0) sc -= 60;
            if (desc.IndexOf("OpenVPN", StringComparison.OrdinalIgnoreCase) >= 0) sc -= 60;
            return sc;
        }

        // 用 NetworkInterface 的状态判断这张网卡当前是否在用（已连接 / 已断开 / 未找到）
        public static string StatusOf(TapInfo t)
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    string id = ni.Id.Trim('{', '}');
                    if (!string.Equals(id, t.Guid, StringComparison.OrdinalIgnoreCase)) continue;
                    if (ni.OperationalStatus == OperationalStatus.Up) return "已连接";
                    if (ni.OperationalStatus == OperationalStatus.Down) return "已断开";
                    return ni.OperationalStatus.ToString();
                }
            }
            catch (Exception) { }
            return "未找到";
        }

        static string ConnNameOf(string guid)
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Control\Network\{4D36E972-E325-11CE-BFC1-08002BE10318}\{" + guid + @"}\Connection"))
                {
                    if (k != null)
                    {
                        var v = k.GetValue("Name") as string;
                        if (!string.IsNullOrEmpty(v)) return v;
                    }
                }
            }
            catch (Exception) { }
            return "本地连接";
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SP_DEVICE_INTERFACE_DATA
    {
        public int cbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    class TapDevice : IDisposable
    {
        // 媒体状态：tap-windows / tap-windows6 都是 0x00220018（CTL_CODE func=6）
        const uint TAP_IOCTL_SET_MEDIA_STATUS = 0x00220018;
        const uint TAP_IOCTL_SET_MEDIA_STATUS_LEGACY = 0x0022010C;

        /// <summary>由 Link 注入的日志回调（TapDevice 自己不该依赖 Link）。</summary>
        public static Action<string, string> Trace;
        public static void TracePub(string level, string msg)
        {
            var t = Trace;
            if (t != null) { try { t(level, msg); } catch (Exception) { } }
        }
        const uint TAP_IOCTL_GET_VERSION = 0x00220008;

        const int FILE_ATTRIBUTE_SYSTEM = 0x4;
        const int FILE_FLAG_OVERLAPPED = 0x40000000;
        const int ERROR_IO_PENDING = 997;
        const int ERROR_OPERATION_ABORTED = 995;
        const int WAIT_OBJECT_0 = 0;
        const int WAIT_TIMEOUT = 258;

        [StructLayout(LayoutKind.Sequential)]
        struct OVERLAPPED
        {
            public IntPtr Internal;
            public IntPtr InternalHigh;
            public int Offset;
            public int OffsetHigh;
            public IntPtr hEvent;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sec,
                                         uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(IntPtr h, uint code, byte[] inb, uint inl,
                                           byte[] outb, uint outl, out uint ret, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ReadFile(IntPtr h, IntPtr buf, uint n, out uint read, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool WriteFile(IntPtr h, IntPtr buf, uint n, out uint written, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetOverlappedResult(IntPtr h, IntPtr ov, out uint transferred, bool wait);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CancelIoEx(IntPtr h, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr CreateEventW(IntPtr attr, bool manual, bool initial, string name);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ResetEvent(IntPtr ev);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern uint WaitForSingleObject(IntPtr ev, uint ms);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr h);

        IntPtr _h = IntPtr.Zero;
        Thread _th;

        // 关键：句柄用 FILE_FLAG_OVERLAPPED 打开（重叠 IO 的标准做法）。
        // 同步句柄下，驱动一次不返回就把调用线程粘死几十秒；异步句柄下 ReadFile/WriteFile
        // 只会返回 ERROR_IO_PENDING，线程改用 WaitForSingleObject 等，可以设超时、可以取消。
        IntPtr _rOv, _wOv;          // OVERLAPPED 结构
        IntPtr _rEv, _wEv;          // 每个方向一个手动重置事件
        volatile bool _run;

        public long WriteTimeouts;   // 写超时（被取消）次数
        public volatile bool LastWriteCanceled;
        volatile bool _closed;   // 关闭中：读写线程看到它就不再碰句柄   // 本次写是否因超时被取消（供上层打日志用）
        public long WriteFailures;   // 写失败次数
        public long ReadAborts;      // 读被取消次数
        public int MediaErr { get; private set; }
        public uint MediaCode { get; private set; }
        public bool MediaUp { get; private set; }

        static IntPtr AllocOverlapped(IntPtr ev)
        {
            int sz = Marshal.SizeOf(typeof(OVERLAPPED));
            IntPtr p = Marshal.AllocHGlobal(sz);
            for (int i = 0; i < sz; i++) Marshal.WriteByte(p, i, 0);
            Marshal.WriteIntPtr(p, IntPtr.Size * 3, ev);   // hEvent 在第 4 个指针位置
            return p;
        }

        /// <summary>TAP 驱动返回的真实网卡 MAC（打开后才有）。</summary>
        public byte[] Mac;

        const uint TAP_IOCTL_GET_MAC = 0x00220004;   // CTL_CODE(0x22, 1, METHOD_BUFFERED, ANY)

        public bool Open(string path)
        {
            // share = 0（独占打开）：避免两个进程同时往同一张卡里写字节
            // 网络波动导致断线后，驱动常有几百毫秒处于「设备未就绪」（Win32 31），
            // 直接报错会逼用户重启软件；这里重试几次，并换个设备名再试一次。
            int lastErr = 0;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                _h = CreateFileW(path, 0x80000000 | 0x40000000, 0, IntPtr.Zero, 3,
                                 FILE_ATTRIBUTE_SYSTEM | FILE_FLAG_OVERLAPPED, IntPtr.Zero);
                if (_h != IntPtr.Zero && _h.ToInt64() != -1) break;
                lastErr = Marshal.GetLastWin32Error();
                if (attempt == 2 && path.IndexOf(@"\\.\Global\", StringComparison.Ordinal) == 0)
                {
                    // \.\Global\{GUID}.tap 打不开时，用非 Global 路径再试（部分驱动只在其中一个上就绪）
                    string alt = @"\\.\" + path.Substring(@"\\.\Global\".Length);
                    _h = CreateFileW(alt, 0x80000000 | 0x40000000, 0, IntPtr.Zero, 3,
                                     FILE_ATTRIBUTE_SYSTEM | FILE_FLAG_OVERLAPPED, IntPtr.Zero);
                    if (_h != IntPtr.Zero && _h.ToInt64() != -1) break;
                    lastErr = Marshal.GetLastWin32Error();
                }
                System.Threading.Thread.Sleep(250);
            }
            if (_h == IntPtr.Zero || _h.ToInt64() == -1)
            {
                int e = lastErr;
                string why = e == 32 ? "（设备被其它程序占用，先退出另一个 Vela 或其它虚拟网卡程序）"
                           : e == 31 ? "（设备暂时未就绪，通常是刚断线或驱动正在复位；已自动重试 5 次）"
                           : "";
                throw new IOException("打开 TAP 设备失败 (Win32 " + e + ")" + why);
            }

            _rEv = CreateEventW(IntPtr.Zero, true, false, null);
            _wEv = CreateEventW(IntPtr.Zero, true, false, null);
            _rOv = AllocOverlapped(_rEv);
            _wOv = AllocOverlapped(_wEv);

            byte[] outb = new byte[4];
            uint ret;
            // 先问驱动要真实 MAC：Windows 发帧时用的就是它，身份必须与之一致，
            // 否则对端按源 MAC 查成员表会查不到，表现为「地址都对、ARP 也对，就是 ping 不通」。
            try
            {
                var mb = new byte[8];
                uint got;
                if (DeviceIoControl(_h, TAP_IOCTL_GET_MAC, null, 0, mb, (uint)mb.Length, out got, IntPtr.Zero) && got >= 6)
                {
                    Mac = new byte[6];
                    Array.Copy(mb, Mac, 6);
                }
            }
            catch (Exception) { }

            DeviceIoControl(_h, TAP_IOCTL_GET_VERSION, null, 0, outb, 4, out ret, IntPtr.Zero);

            byte[] up = { 1, 0, 0, 0 };
            uint code = TAP_IOCTL_SET_MEDIA_STATUS;
            bool ok = DeviceIoControl(_h, code, up, 4, up, 4, out ret, IntPtr.Zero);
            int ec = Marshal.GetLastWin32Error();
            if (!ok)
            {
                code = TAP_IOCTL_SET_MEDIA_STATUS_LEGACY;
                ok = DeviceIoControl(_h, code, up, 4, up, 4, out ret, IntPtr.Zero);
                ec = Marshal.GetLastWin32Error();
            }
            MediaUp = ok;
            MediaErr = ec;
            MediaCode = code;
            if (ok)
                TracePub("INFO", "虚拟网卡已置为「已连接」（媒体状态 ioctl 0x" + code.ToString("X8") + "）");
            else
                TracePub("WARN", "虚拟网卡媒体状态设置失败（Win32 " + ec
                    + "，已尝试 0x00220018 与 0x0022010C）—— 网卡会显示「未连接」，"
                    + "虚拟 IP 不会生效、连自己都 ping 不通，请把这条日志发给我们");
            _run = true;
            return true;
        }

        // 保留给旧的调用点（异步模式下不需要线程号了）
        public void NoteWriterThread() { }

        public string Version()
        {
            try
            {
                byte[] outb = new byte[12];
                uint ret;
                DeviceIoControl(_h, TAP_IOCTL_GET_VERSION, null, 0, outb, 12, out ret, IntPtr.Zero);
                return string.Format("{0}.{1}.{2}", outb[0], outb[1], BitConverter.ToUInt16(outb, 8));
            }
            catch (Exception) { return "?"; }
        }

        public void StartRead(Action<byte[]> onFrame, Action<string> onErr)
        {
            _th = new Thread(() =>
            {
                // 必须用非托管缓冲区：异步读在 ReadFile 返回后由驱动异步写入，
                // 托管数组此时可能已被解除固定/移动，写入就会破坏托管堆（表现为 CLR 0xc0000005 崩溃）
                IntPtr buf = Marshal.AllocHGlobal(4096);
                bool bufLeaked = false;
                try
                {
                while (_run && !_closed)
                {
                    var h = _h;
                    if (h == IntPtr.Zero) break;
                    ResetEvent(_rEv);
                    uint n;
                    bool ok = ReadFile(h, buf, 4096u, out n, _rOv);
                    if (!ok)
                    {
                        int e = Marshal.GetLastWin32Error();
                        if (e != ERROR_IO_PENDING)
                        {
                            if (_run && onErr != null)
                                onErr("虚拟网卡读取中断（Win32 " + e + "），数据将无法收发");
                            break;
                        }
                        // 异步读已排队：等它完成，但每 500ms 回头看一眼要不要退出
                        bool done = false;
                        while (_run)
                        {
                            uint w = WaitForSingleObject(_rEv, 500);
                            if (w == WAIT_OBJECT_0)
                            {
                                uint got;
                                if (GetOverlappedResult(h, _rOv, out got, false)) { n = got; done = true; }
                                else
                                {
                                    int e2 = Marshal.GetLastWin32Error();
                                    if (e2 != ERROR_OPERATION_ABORTED && _run && onErr != null)
                                        onErr("虚拟网卡读取失败（Win32 " + e2 + "）");
                                }
                                break;
                            }
                        }
                        if (!done)
                        {
                            try { CancelIoEx(h, _rOv); } catch (Exception) { }
                            Interlocked.Increment(ref ReadAborts);
                            break;
                        }
                    }
                    if (n == 0) continue;
                    var f = new byte[n];
                    Marshal.Copy(buf, f, 0, (int)n);
                    try { onFrame(f); } catch (Exception) { }
                }
                }
                finally
                {
                    // 退出前确保没有未完成的读还指着这块内存
                    try { if (_h != IntPtr.Zero) CancelIoEx(_h, _rOv); } catch (Exception) { }
                    if (WaitForSingleObject(_rEv, 1000) != WAIT_OBJECT_0) bufLeaked = true;
                    if (!bufLeaked) { try { Marshal.FreeHGlobal(buf); } catch (Exception) { } }
                }
            });
            _th.IsBackground = true;
            _th.Name = "tap-read";
            _th.Start();
        }

        public bool Write(byte[] frame)
        {
            if (_h == IntPtr.Zero || _closed) return false;
            LastWriteCanceled = false;
            ResetEvent(_wEv);

            // 异步写完成前必须让这块内存保持固定：P/Invoke 的临时固定会在返回后立刻解除，
            // 驱动再往里写就是写已回收的堆（表现为 CLR 0xc0000005 / 80131506 的闪退）。
            GCHandle pin = GCHandle.Alloc(frame, GCHandleType.Pinned);
            bool release = true;
            try
            {
                uint w;
                bool ok = WriteFile(_h, pin.AddrOfPinnedObject(), (uint)frame.Length, out w, _wOv);
                if (!ok)
                {
                    int e = Marshal.GetLastWin32Error();
                    if (e != ERROR_IO_PENDING)
                    {
                        Interlocked.Increment(ref WriteFailures);
                        return false;
                    }

                    if (WaitForSingleObject(_wEv, 300) != WAIT_OBJECT_0)
                    {
                        // 驱动 300ms 还没吃下这一帧：取消这次写，丢帧，绝不让队列被它堵死
                        try { CancelIoEx(_h, _wOv); } catch (Exception) { }
                        if (WaitForSingleObject(_wEv, 1000) != WAIT_OBJECT_0)
                        {
                            // 取消都没落地：这块 OVERLAPPED 仍被驱动引用，换一块新的，
                            // 旧的那块故意不释放（泄漏 32 字节，好过访问已释放内存）
                            _wOv = AllocOverlapped(_wEv);
                        }
                        release = false;      // 这次写的缓冲区可能仍被驱动引用，绝不解除固定
                        LastWriteCanceled = true;
                        Interlocked.Increment(ref WriteTimeouts);
                        return false;
                    }

                    uint got;
                    if (!GetOverlappedResult(_h, _wOv, out got, false))
                    {
                        int e2 = Marshal.GetLastWin32Error();
                        if (e2 == ERROR_OPERATION_ABORTED) { LastWriteCanceled = true; Interlocked.Increment(ref WriteTimeouts); }
                        else Interlocked.Increment(ref WriteFailures);
                        release = false;
                        return false;
                    }
                }
                return true;
            }
            finally
            {
                if (release && pin.IsAllocated) pin.Free();
            }
        }

        // 取消该设备上所有挂起的异步 IO（关闭前调用，避免 CloseHandle 卡住）
        public void AbortPendingIo()
        {
            try { if (_h != IntPtr.Zero) CancelIoEx(_h, IntPtr.Zero); } catch (Exception) { }
        }

        public void Close()
        {
            _closed = true;                     // 读写线程看到它就立刻收手
            _run = false;
            var h = _h;
            try { if (h != IntPtr.Zero) CancelIoEx(h, IntPtr.Zero); } catch (Exception) { }

            // 关键：必须等读线程真正退出，再关句柄；否则它会拿着已关闭的句柄/已释放的内存继续调
            // GetOverlappedResult，直接访问违例 → 客户端闪退（就是之前"过一会儿自己没了"的根因之一）
            try { if (_th != null && _th.IsAlive) _th.Join(1500); } catch (Exception) { }

            _h = IntPtr.Zero;
            if (h != IntPtr.Zero) CloseHandle(h);

            // OVERLAPPED 与事件一律不释放：进程退出时由系统回收，杜绝 use-after-free
            _rOv = _wOv = IntPtr.Zero;
        }

        public void Dispose() { Close(); }
    }

    // ------------------------------------------------------------------ 成员
    class Peer
    {
        public byte[] Mac;
        public string Name = "";       // 对方昵称（服务器下发，可空）
        public IPAddress Vip;
        public IPEndPoint Ep;          // 服务器看到的对方公网地址
        public DateTime LastAck = DateTime.MinValue;
        public DateTime RelayUntil = DateTime.MinValue;
        public long Sent, Acked;               // 用 long，长时间运行不会溢出
        public double Rtt = -1;
        public DateTime LastDirectAck = DateTime.MinValue;
        public DateTime ProbeSentAt = DateTime.MinValue;
        public int ProbeTries;
        public DateTime ProbeAt = DateTime.MinValue;
        public int ProbeGap = 3;
        public DateTime LastSeen = DateTime.MinValue;   // 最近一次收到它的任何帧（超时剔除用）

        public bool Direct { get { return (DateTime.UtcNow - LastDirectAck).TotalSeconds < 10; } }
        // 丢包率只统计「探测」这一个口径：以前把每一帧都算进分母，只把 ACK 算进分子，
        // 结果发得越多、显示越像丢包（实测 ping 正常却显示 60%）。
        public int Probes, ProbeAcks;
        public double Loss
        {
            get
            {
                if (Probes < 3) return -1;                 // 样本太少：界面显示「—」，不要瞎报百分比
                double l = 1.0 - (double)ProbeAcks / Probes;
                if (l < 0) l = 0;          // ACK 晚到可能让分子超过分母，夹到 0，绝不出现 -x%
                if (l > 1) l = 1;
                return l;
            }
        }
    }

    class Window
    {
        long _max = -1;
        ulong _bits;
        public DateTime LastOk = DateTime.MinValue;

        public bool Accept(uint seq) { return Accept(seq, DateTime.UtcNow); }

        public bool Accept(uint seq, DateTime now)
        {
            long s = seq;
            // 序号是 uint，跑满 2^32 会回绕；此时 s 会远小于 _max，必须重置窗口，
            // 否则后续所有包都会被当成“太旧”而永久丢弃。
            if (_max > 0x7FFFFFFFL && s < (_max - 0x7FFFFFFFL))
            {
                _max = s;
                _bits = 1;
                return true;
            }
            if (s > _max)
            {
                long shift = s - _max;
                if (shift >= 64) _bits = 1;
                else _bits = ((_bits << (int)shift) | 1UL);
                _max = s;
                LastOk = now;
                return true;
            }
            long diff = _max - s;
            // 对端重启（重连 / 重开客户端）会让 seq 从小值重新开始。
            // 之前会把这些帧全判成"重放"而永久丢弃 —— 表现就是"连上了却 ping 不通"。
            // 回落幅度超过 4096 视为重启，重建窗口（真实重放仍在 64 位窗口内被拦）。
            if (diff > 4096) { _max = s; _bits = 1; LastOk = now; return true; }
            if (diff >= 64)
            {
                // 静默 3 秒以上又收到更小的序号 → 对端重启过，重建窗口
                if (LastOk != DateTime.MinValue && (now - LastOk).TotalSeconds > 3)
                {
                    _max = s; _bits = 1; LastOk = now; return true;
                }
                return false;
            }
            ulong mask = 1UL << (int)diff;
            if ((_bits & mask) != 0) return false;
            _bits |= mask;
            LastOk = now;
            return true;
        }
    }

    // ------------------------------------------------------------------ 配置
    class Cfg
    {
        public string Server = "";
        public string Group = "";
        public string Password = "";
        public string Vip = "";
        public int LocalPort;
        public bool ForceRelay;
        public string TapConn = "";

        public static Cfg Load(string path)
        {
            var c = new Cfg();
            try
            {
                if (!File.Exists(path)) return c;
                foreach (var line in File.ReadAllLines(path))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim();
                    string v = line.Substring(i + 1).Trim();
                    switch (k)
                    {
                        case "server": c.Server = v; break;
                        case "group": c.Group = v; break;
                        case "password": c.Password = v; break;
                        case "vip": c.Vip = v; break;
                        case "port": int.TryParse(v, out c.LocalPort); break;
                        case "relay": c.ForceRelay = v == "1"; break;
                        case "tap": c.TapConn = v; break;
                    }
                }
            }
            catch (Exception) { }
            return c;
        }

        public void Save(string path)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("server=" + Server);
                sb.AppendLine("group=" + Group);
                sb.AppendLine("password=" + Password);
                sb.AppendLine("vip=" + Vip);
                sb.AppendLine("port=" + LocalPort);
                sb.AppendLine("relay=" + (ForceRelay ? "1" : "0"));
                sb.AppendLine("tap=" + TapConn);
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception) { }
        }
    }

    // ------------------------------------------------------------------ 链路
    class Link
    {
        public delegate void StepHandler(string step, bool ok, string detail);
        public delegate void LogHandler(string level, string msg);
        public delegate void PeerHandler();
        public delegate void StateHandler(string state);

        public event StepHandler OnStep;
        public event LogHandler OnLog;
        public string Nick = "";        // 自己的昵称（界面设置，认证后上报）
        public byte[] MyMac { get { return _myMac; } }
        public event PeerHandler OnPeers;
        public event StateHandler OnState;

        readonly object _lk = new object();
        readonly Dictionary<string, Peer> _peers = new Dictionary<string, Peer>();

        Socket _sock;
        IPEndPoint _srv;
        TapDevice _tap;
        Thread _rx, _tick;
        volatile bool _run;
        int _stopped;                                   // 0=运行中 1=已请求停止（幂等）
        readonly System.Threading.ManualResetEvent _cleanEvt =
            new System.Threading.ManualResetEvent(true);
        public volatile bool Stopping;
        uint _seq;
        byte[] _master, _kEnc, _kMac;
        byte[] _myMac;
        readonly Dictionary<string, Window> _rxWins = new Dictionary<string, Window>();

        public Cfg Cfg;
        public string TapName = "";
        string _tapConn = "";
        bool _ipv6OffByUs;
        string _ipv6Note = "";
        string _group, _pass;
        IPAddress _vip;
        int _prefix = 24;   // 虚拟网段位数，默认 /24，可写 10.99.7.7/24
        public string State = "未连接";
        public double SrvRtt = -1;
        public double SrvJitter = -1;   // 服务器往返抖动（指数平滑），<0 表示还没测过
        readonly Queue<DateTime> _echoPend = new Queue<DateTime>();   // 保活 ECHO 的发出时刻
        public string PublicAddr = "";
        public int EchoOk, EchoAll;

        public readonly List<string> History = new List<string>();
        public const int HistoryMax = 2000;

        void Log(string level, string msg)
        {
            lock (History)
            {
                History.Add(level + "\t" + DateTime.Now.ToString("HH:mm:ss.fff") + "\t" + msg);
                if (History.Count > HistoryMax) History.RemoveRange(0, History.Count - HistoryMax);
            }
            var h = OnLog;
            if (h != null) { try { h(level, msg); } catch (Exception) { } }
        }

        void Step(string name, bool ok, string detail)
        {
            var h = OnStep;
            if (h != null) { try { h(name, ok, detail); } catch (Exception) { } }
        }

        void SetState(string s)
        {
            State = s;
            var h = OnState;
            if (h != null) { try { h(s); } catch (Exception) { } }
        }

        public List<Peer> Peers()
        {
            lock (_lk) return new List<Peer>(_peers.Values);
        }

        // ---------------------------------------------------------- 连接
        public bool Start(Cfg cfg, out string err)
        {
            err = null;
            Cfg = cfg;

            // 上一次断开还在后台收尾时，等它做完再连（最多 3 秒），避免两个会话抢同一张网卡
            if (Stopping) _cleanEvt.WaitOne(3000);
            System.Threading.Interlocked.Exchange(ref _stopped, 0);
            try
            {
                if (string.IsNullOrEmpty(cfg.Group)) { err = "组名不能为空"; return false; }
                if (string.IsNullOrEmpty(cfg.Password)) { err = "密码不能为空"; return false; }
                if (!ParseVip(cfg.Vip, out _vip, out _prefix, out err)) return false;
            }
            catch (Exception) { err = "虚拟 IP 格式不对（例 192.168.7.2）"; return false; }

            _group = cfg.Group;
            _pass = cfg.Password;
            _master = H.Sha256("vela|v2|" + _group + "|" + _pass);
            _kEnc = H.Hmac(_master, Encoding.ASCII.GetBytes("data-enc"));
            _kMac = H.Hmac(_master, Encoding.ASCII.GetBytes("data-mac"));

            // 1. 服务器地址
            Step("检查服务器地址", true, cfg.Server);
            IPEndPoint srv;
            if (!ParseEndPoint(cfg.Server, out srv)) { err = "服务器地址格式应为 IP:端口"; return false; }
            _srv = srv;

            // 2. 虚拟网卡（VELA_SKIP_TAP=1 时跳过，供无管理员权限的自动化测试用）
            bool skipTap = Environment.GetEnvironmentVariable("VELA_SKIP_TAP") == "1";
            Step("查找虚拟网卡", true, "…");
            TapInfo pick = null;
            if (skipTap)
            {
                Step("查找虚拟网卡", true, "（测试模式：跳过 TAP）");
            }
            else
            {
                var taps = Tap.List();
                if (taps.Count == 0) { err = "没找到 TAP-Windows 虚拟网卡，请先安装驱动"; Step("查找虚拟网卡", false, "未找到"); return false; }
                foreach (var t in taps) if (!string.IsNullOrEmpty(cfg.TapConn) && t.ConnName == cfg.TapConn) { pick = t; break; }
                if (pick == null) pick = taps[0];   // List() 已按 Score 降序，第一个就是最干净的
                TapName = pick.ConnName + " (" + pick.Desc + ")";
                Log("INFO", "选中网卡：" + pick.ConnName + " | " + pick.Desc + " | 状态 " + Tap.StatusOf(pick)
                    + " | 设备 " + pick.DevicePath);
                Step("查找虚拟网卡", true, TapName);
            }

            // 3. 打开并配置
            if (!skipTap)
            {
            try
            {
                TapDevice.Trace = Log;            // 让网卡层的日志能进客户端日志
                // 断线重连时上一张卡可能还开着（链路异常断开只改了状态、没走 Close），
                // tap 驱动对同一设备第二次独占打开会返回 Win32 31；这里先把它彻底关掉
                if (_tap != null)
                {
                    try { _tap.AbortPendingIo(); } catch (Exception) { }
                    try { _tap.Close(); } catch (Exception) { }
                    _tap = null;
                    Log("INFO", "已释放上一次的虚拟网卡句柄，准备重新打开");
                }
                lock (_lk) { _echoPend.Clear(); }   // 清掉上一轮遗留的保活探针，避免刚连上就被看门狗误判
                _tap = new TapDevice();
                _tap.Open(pick.DevicePath);
                Step("打开虚拟网卡", true, "驱动版本 " + _tap.Version());
                Log(_tap.MediaUp ? "INFO" : "WARN",
                    _tap.MediaUp
                        ? ("虚拟网卡已置为「已连接」状态（ioctl 0x" + _tap.MediaCode.ToString("X8") + "）")
                        : ("虚拟网卡无法置为「已连接」（win32 " + _tap.MediaErr
                           + "），这张网卡会一直显示「已断开」，数据发不出去"));
            }
            catch (Exception e)
            {
                Step("打开虚拟网卡", false, e.Message);
                err = "打开虚拟网卡失败：需要管理员权限，或该网卡正被其他虚拟网卡软件占用";
                return false;
            }

            string nicErr;
            if (!ConfigureNic(pick.ConnName, _vip, _prefix, out nicErr))
            {
                Step("配置虚拟 IP", false, nicErr);
                err = "虚拟网卡配置 IP 失败：" + nicErr;
                return false;
            }
            Step("配置虚拟 IP", true, _vip + "/" + _prefix + " （掩码 " + MaskFromPrefix(_prefix) + "） / MTU " + K.TapMtu);
            if (!string.IsNullOrEmpty(FirewallNote)) Log("INFO", FirewallNote);
            Log("INFO", "已把 " + _vip + " 配置到网卡「" + pick.ConnName + "」，校验通过");
            _tapConn = pick.ConnName;
            _ipv6OffByUs = DisableIpv6OnNic(_tapConn, out _ipv6Note);
            if (_ipv6Note.Length > 0) Log("INFO", _ipv6Note);
            }

            // 4. 身份：优先用 TAP 驱动返回的真实 MAC（Windows 发帧用它），
            //    其次注册表里的网卡 MAC，最后才派生。三者不一致会让对端认不出我们。
            byte[] drvMac = _tap != null ? _tap.Mac : null;
            if (drvMac != null && IsZeroMac(drvMac)) drvMac = null;
            // Windows 发帧时用的就是网卡当前 MAC，必须与对端按 dst 匹配的 MAC 一致。
            // 驱动 ioctl 拿不到时会回落系统网卡信息（先 GUID、再连接名），最后才派生。
            byte[] osMac = pick != null ? (NicMac(pick.Guid) ?? NicMacByName(pick.ConnName)) : null;
            if (osMac != null && (drvMac == null || !H.MacEq(osMac, drvMac)))
            {
                Log("WARN", "驱动 MAC " + (drvMac == null ? "（读取失败）" : H.Mac(drvMac)) + " 与系统网卡 MAC " +
                    H.Mac(osMac) + " 不一致，本次改用系统网卡 MAC（否则对端按 MAC 中转会丢帧、ping 不通）");
                drvMac = null;
            }
            _myMac = osMac ?? drvMac ?? H.DeriveMac(_group, _vip.ToString());
            Log("INFO", "本机虚拟 MAC = " + H.Mac(_myMac) +
                (osMac != null ? "（取自系统网卡）" : drvMac != null ? "（取自网卡驱动）" : "（派生 —— 警告：可能与网卡真实 MAC 不一致）"));

            // 5. 绑定 socket
            try
            {
                _sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                _sock.Bind(new IPEndPoint(IPAddress.Any, cfg.LocalPort));
                _sock.ReceiveTimeout = 300;
                Step("绑定本地端口", true, ((IPEndPoint)_sock.LocalEndPoint).Port.ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception e)
            {
                Step("绑定本地端口", false, e.Message);
                err = "绑定本地 UDP 端口失败，换一个端口试试";
                return false;
            }

            // 6. 握手：HELLO → CHALLENGE → AUTH
            if (!Handshake(out err)) { return false; }

            // 7. 回声验证（真连接才算成功）
            if (!Verify(out err)) { return false; }

            _run = true;
            if (_tap != null)
                _tap.StartRead(OnTapFrame, delegate (string m) { Log("WARN", m); });
            _rx = new Thread(Guard("收包", RxLoop)); _rx.IsBackground = true; _rx.Start();
            _tick = new Thread(Guard("定时", TickLoop)); _tick.IsBackground = true; _tick.Start();
            _tapW = new Thread(Guard("写回", TapWriteLoop)); _tapW.IsBackground = true; _tapW.Start();
            SetState("已连接");
            Step("握手完成", true, "服务器回声 " + EchoOk + "/" + EchoAll + "，RTT " + SrvRtt.ToString("0") + "ms");
            return true;
        }

        static bool ParseEndPoint(string s, out IPEndPoint ep)
        {
            ep = null;
            if (string.IsNullOrEmpty(s)) return false;
            var parts = s.Split(':');
            if (parts.Length != 2) return false;
            int port;
            if (!int.TryParse(parts[1], out port) || port <= 0 || port > 65535) return false;
            IPAddress ip;
            if (!IPAddress.TryParse(parts[0], out ip)) return false;
            ep = new IPEndPoint(ip, port);
            return true;
        }

        bool Handshake(out string err)
        {
            err = null;
            if (_sock == null) { err = "socket 没建立"; return false; }

            Step("连接服务器", true, _srv.ToString());
            byte[] nonce_c = H.Rand(16), nonce_s = null, cookie = null;
            var gb = Encoding.UTF8.GetBytes(_group);
            var hello = H.Concat(nonce_c, new[] { (byte)gb.Length }, gb);

            for (int attempt = 1; attempt <= 5; attempt++)
            {
                SendPacket(K.THello, new byte[6], new byte[6], hello);
                var p = Pump(1500, t => t == K.TChallenge || t == K.TAuthFail);
                if (p == null)
                {
                    Log("WARN", "第 " + attempt + " 次 HELLO 没有回应");
                    continue;
                }
                if (p.Type == K.TAuthFail)
                {
                    int st = p.Payload.Length > 0 ? p.Payload[0] : -1;
                    err = "服务器拒绝：" + K.StatusText(st);
                    Step("连接服务器", false, err);
                    return false;
                }
                if (p.Payload.Length < 40) { err = "服务器 CHALLENGE 格式不对"; return false; }
                if (!H.CtEq(Slice(p.Payload, 0, 16), nonce_c))
                {
                    err = "CHALLENGE 里没有带回我的随机数（可能是伪造应答/网络劫持）";
                    Step("连接服务器", false, err);
                    return false;
                }
                nonce_s = Slice(p.Payload, 16, 16);
                cookie = Slice(p.Payload, 32, 8);
                Step("连接服务器", true, "收到服务器的随机数挑战");
                break;
            }
            if (nonce_s == null) { err = "服务器没有回应（检查地址、端口、安全组 UDP 是否放行）"; Step("连接服务器", false, err); return false; }

            // 认证证明：HMAC(master, "auth|2|" + nonce_c + nonce_s + cookie + mac + vip + group)
            var proof = H.Hmac(_master,
                Encoding.ASCII.GetBytes("auth|2|"),
                nonce_c, nonce_s, cookie, _myMac, _vip.GetAddressBytes(), gb);
            var auth = H.Concat(_myMac, _vip.GetAddressBytes(), new[] { (byte)gb.Length }, gb,
                                proof, nonce_c, nonce_s, cookie);
            // 丢包环境：认证请求/应答任一方丢了都会「没回应」，这里重发最多 4 次（每次等 2 秒）
            Pkt ack = null;
            for (int attempt = 0; attempt < 4 && ack == null; attempt++)
            {
                SendPacket(K.TAuth, _myMac, _myMac, auth);
                ack = Pump(2000, t => t == K.TAuthOk || t == K.TAuthFail);
                if (ack == null && attempt < 3) Log("WARN", "认证请求第 " + (attempt + 1) + " 次没有回应，重发（当前链路有丢包）");
            }
            if (ack == null) { err = "认证请求没有回应（已重发 4 次，链路丢包严重）"; Step("身份认证", false, err); return false; }
            if (ack.Type == K.TAuthFail)
            {
                int st = ack.Payload.Length > 0 ? ack.Payload[0] : -1;
                err = K.StatusText(st);
                Step("身份认证", false, err);
                return false;
            }
            if (ack.Payload.Length >= 8)
            {
                int st = ack.Payload[0];
                if (st != K.SOk) { err = K.StatusText(st); Step("身份认证", false, err); return false; }
                var ip = H.IpFrom(ack.Payload, 2);
                int port = H.U16(ack.Payload, 6);
                PublicAddr = ip + ":" + port;
            }
            Step("身份认证", true, "服务器看到的我 " + PublicAddr);
            Log("INFO", "认证通过，公网地址 " + PublicAddr);
            // 认证通过后立刻上报昵称（空串表示用 MAC 显示）
            if (!string.IsNullOrEmpty(Nick)) SendPacket(K.TName, _myMac, _myMac, Encoding.UTF8.GetBytes(Nick));
            return true;
        }

        // 自适应回声：先打 3 个，全通就收工（不刷包）；有丢再补 3 个，要求 >=4/6
        bool Verify(out string err)
        {
            err = null;
            EchoOk = 0; EchoAll = 0;
            var rtts = new List<double>();

            // 服务器回声测试：3 发不够再补 3 发，仍不够再等 400ms 补 3 发。
            // 原先只要有一发在重连/换 NAT 映射的瞬间丢了就判失败，会把「能连」误报成「连不上」。
            int burst = 3;
            for (int i = 0; i < burst; i++) EchoProbe(rtts);
            if (EchoOk < burst)
            {
                for (int i = 0; i < 3; i++) EchoProbe(rtts);
                burst += 3;
            }
            if (EchoOk < 2)
            {
                System.Threading.Thread.Sleep(400);
                for (int i = 0; i < 3; i++) EchoProbe(rtts);
                burst += 3;
            }
            EchoAll = burst;

            if (rtts.Count > 0)
            {
                double sum = 0; foreach (var r in rtts) sum += r;
                SrvRtt = sum / rtts.Count;
            }
            int need = burst <= 3 ? 2 : 3;   // 6~9 发里至少回 3 发就算链路可用
            if (EchoOk < need)
            {
                err = "服务器只回应了 " + EchoOk + "/" + EchoAll + " 次回声，链路不稳定或端口被中间设备丢弃";
                Step("服务器回声测试", false, err);
                return false;
            }
            Step("服务器回声测试", true, EchoOk + "/" + EchoAll + " 次，平均 " + SrvRtt.ToString("0") + "ms");
            return true;
        }

        void EchoProbe(List<double> rtts)
        {
            var nonce = H.Rand(8);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            SendPacket(K.TEcho, _myMac, _myMac, nonce);
            var p = Pump(700, t => t == K.TEchoAck);
            sw.Stop();
            if (p != null && H.CtEq(Slice(p.Payload, 0, Math.Min(8, p.Payload.Length)), nonce))
            {
                EchoOk++;
                rtts.Add(sw.Elapsed.TotalMilliseconds);
            }
        }

        // ---------------------------------------------------------- 收发
        void SendPacket(byte type, byte[] src, byte[] dst, byte[] payload)
        {
            SendPacketTo(type, src, dst, payload, _srv);
        }

        void SendPacketTo(byte type, byte[] src, byte[] dst, byte[] payload, IPEndPoint to)
        {
            try
            {
                _seq++;
                var pkt = Pkt.Build(type, src, dst, _seq, payload, 0);
                _sock.SendTo(pkt, to);
            }
            catch (Exception e) { Log("WARN", "发送失败: " + e.Message); }
        }

        Pkt Pump(int timeoutMs, Func<byte, bool> stop)
        {
            var end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            var buf = new byte[2048];
            while (DateTime.UtcNow < end)
            {
                try
                {
                    EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                    int n = _sock.ReceiveFrom(buf, ref ep);
                    var p = Pkt.Parse(buf, n);
                    if (p == null) continue;
                    if (stop(p.Type)) return p;
                    Dispatch(p, (IPEndPoint)ep);
                }
                catch (SocketException) { }
                catch (ObjectDisposedException) { return null; }
            }
            return null;
        }

        /// <summary>用保活 ECHO 的往返时间刷新服务器延迟（握手时只测过一次）。</summary>
        void NoteEchoAck()
        {
            DateTime sent;
            lock (_lk)
            {
                if (_echoPend.Count == 0) return;      // 不是我们发的（例如握手段的 Echo）
                sent = _echoPend.Dequeue();
            }
            double ms = (DateTime.UtcNow - sent).TotalMilliseconds;
            if (ms <= 0 || ms > 5000) return;
            if (SrvRtt <= 0) { SrvRtt = ms; SrvJitter = 0; return; }
            double diff = Math.Abs(ms - SrvRtt);
            SrvJitter = SrvJitter < 0 ? diff : SrvJitter * 0.7 + diff * 0.3;
            SrvRtt = SrvRtt * 0.7 + ms * 0.3;          // 指数平滑，避免单次抖动跳变
        }

        void Dispatch(Pkt p, IPEndPoint from)
        {
            switch (p.Type)
            {
                case K.TEchoAck: NoteEchoAck(); break;
                case K.TMembers: OnMembers(p); break;
                case K.TNames: OnNames(p); break;
                case K.TAuthFail:
                    {
                        int st = p.Payload.Length > 0 ? p.Payload[0] : -1;
                        Log("ERROR", "服务器要求重新认证：" + K.StatusText(st));
                        SetState("连接中断");
                        break;
                    }
                case K.TData: OnData(p); break;
                case K.TAck: OnAck(p, from); break;
                case K.TProbe: OnProbe(p, from); break;
            }
        }

        bool _gotNames;

        void OnNames(Pkt p)
        {
            _gotNames = true;
            // payload: count(1) + [mac6 + len1 + name]*
            if (p.Payload.Length < 1) return;
            int n = p.Payload[0], off = 1;
            lock (_lk)
            {
                for (int i = 0; i < n && off + 7 <= p.Payload.Length; i++)
                {
                    var mac = Slice(p.Payload, off, 6);
                    int len = p.Payload[off + 6];
                    if (off + 7 + len > p.Payload.Length) break;
                    string name = Encoding.UTF8.GetString(p.Payload, off + 7, len);
                    off += 7 + len;
                    Peer peer;
                    if (_peers.TryGetValue(H.Mac(mac), out peer)) peer.Name = name;
                }
            }
            var h = OnPeers;
            if (h != null) { try { h(); } catch (Exception) { } }
        }

        void OnMembers(Pkt p)
        {
            if (p.Payload.Length < 1) return;
            int n = p.Payload[0];
            int off = 1;
            var seen = new HashSet<string>();
            lock (_lk)
            {
                for (int i = 0; i < n; i++)
                {
                    if (off + 16 > p.Payload.Length) break;
                    var mac = Slice(p.Payload, off, 6);
                    var vip = H.IpFrom(p.Payload, off + 6);
                    var ip = H.IpFrom(p.Payload, off + 10);
                    int port = H.U16(p.Payload, off + 14);
                    off += 16;
                    string key = H.Mac(mac);
                    if (H.MacEq(mac, _myMac)) continue;
                    seen.Add(key);
                    Peer peer;
                    if (!_peers.TryGetValue(key, out peer))
                    {
                        peer = new Peer { Mac = mac, Vip = vip, LastSeen = DateTime.UtcNow };
                        _peers[key] = peer;
                        Log("INFO", "成员上线 " + key + " " + vip);
                        // 注意：这里不再立刻发免费 ARP。宣告要等连接稳定 2 秒后再发，
                        // 否则会撞上 Windows 的重复地址检测窗口，把自己的地址判成冲突。
                    }
                    if (!ip.Equals(IPAddress.Any) && port > 0)
                    {
                        var ep = new IPEndPoint(ip, port);
                        if (peer.Ep == null || !peer.Ep.Equals(ep))
                        {
                            peer.Ep = ep;
                            peer.LastAck = DateTime.MinValue;   // 地址变了，重新探测
            peer.LastDirectAck = DateTime.MinValue;
            peer.Rtt = -1;
                        }
                    }
                }
                var drop = new List<string>();
                foreach (var kv in _peers) if (!seen.Contains(kv.Key)) drop.Add(kv.Key);
                foreach (var k in drop)
                {
                    _peers.Remove(k);
                    _rxWins.Remove(k);          // 清窗口：对端后重连时 seq 从头来，不该被当成重放
                    Log("INFO", "成员下线 " + k);
                }
            }
            var h = OnPeers;
            if (h != null) { try { h(); } catch (Exception) { } }
        }

        /// <summary>
        /// 向成员广播一条「免费 ARP」（gratuitous ARP）：<我的虚拟IP> 在 <我的虚拟MAC>。
        /// 对端收到后会直接把这条映射写进 ARP 缓存，不用再发询问，也不依赖对方是否应答。
        /// 两台机器上线时各发一次，双向解析就同时完成了。
        /// </summary>
        void AnnounceArpToAll()
        {
            List<Peer> list;
            lock (_lk) { list = new List<Peer>(_peers.Values); }
            foreach (var p in list) TrySendArpProbe(p);
        }

        void TrySendArpProbe(Peer peer)
        {
            try
            {
                if (peer == null || _myMac == null || _vip == null) return;
                var f = new byte[42];
                for (int i = 0; i < 6; i++) { f[i] = 0xFF; f[6 + i] = _myMac[i]; }
                f[12] = 0x08; f[13] = 0x06;                 // ARP
                f[14] = 0x00; f[15] = 0x01; f[16] = 0x08; f[17] = 0x00;
                f[18] = 6; f[19] = 4; f[20] = 0x00; f[21] = 0x02;   // reply = 免费 ARP 宣告
                Buffer.BlockCopy(_myMac, 0, f, 22, 6);      // sha
                Buffer.BlockCopy(_vip.GetAddressBytes(), 0, f, 28, 4);   // spa = 我的虚拟 IP
                Buffer.BlockCopy(peer.Vip.GetAddressBytes(), 0, f, 38, 4); // tpa = 对方虚拟 IP
                var bcast = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };
                SendRaw(peer, BuildData(bcast, f));
                // 同时塞进本机 TAP，让自己的协议栈也更新这条映射
                try { if (_tap != null) _tap.Write(f); } catch (Exception) { }
                Log("INFO", "已向 " + H.Mac(peer.Mac) + " 广播 ARP 宣告：" + _vip + " 在 " + H.Mac(_myMac));
            }
            catch (Exception ex) { Log("WARN", "发 ARP 宣告失败：" + ex.Message); }
        }

        void OnData(Pkt p)
        {
            if (p.Payload.Length < 8 + 16) return;
            Window w;
            lock (_lk)
            {
                string key = H.Mac(p.Src);
                if (!_rxWins.TryGetValue(key, out w))
                {
                    w = new Window();
                    _rxWins[key] = w;
                }
            }
            if (!w.Accept(p.Seq))
            {
                System.Threading.Interlocked.Increment(ref _cReplay);
                Log("DEBUG", "丢弃重放帧 seq=" + p.Seq);
                return;
            }
            System.Threading.Interlocked.Increment(ref _cRecv);
            TouchPeer(p.Src);
            var iv = Slice(p.Payload, 0, 8);
            var ct = Slice(p.Payload, 8, p.Payload.Length - 8 - 16);
            var tag = Slice(p.Payload, p.Payload.Length - 16, 16);
            byte[] pt;
            if (!Open(p, iv, ct, tag, out pt))
            {
                System.Threading.Interlocked.Increment(ref _cBadTag);
                Log("WARN", "收到无法验证的数据帧（丢弃）len=" + p.Payload.Length);
                return;
            }
            if (_cLogIn < 3 && pt.Length >= 14)
            {
                _cLogIn++;
                Log("INFO", "← 收到帧 len=" + pt.Length + " dst=" + H.Mac(Slice(pt, 0, 6))
                    + " type=0x" + (((pt[12] << 8) | pt[13]).ToString("x4")));
            }
            // 对方在问「谁是 <我的虚拟IP>」时，由我们自己回一条 ARP 应答，
            // 不依赖 Windows 协议栈（它在虚拟网卡上的行为并不可靠）。
            AnswerArpIfAsked(pt);

            var fh = FrameReceived;
            if (fh != null && pt.Length > 0) { try { fh(pt); } catch (Exception) { } }

            if (_tap != null && pt.Length > 0)
            {
                lock (_tapQlk)
                {
                    if (_tapQ.Count >= 512)
                    {
                        _tapQ.Dequeue();                     // 队列爆了丢最老的，宁可丢帧也不卡收包
                        System.Threading.Interlocked.Increment(ref _cWriteErr);
                    }
                    _tapQ.Enqueue(pt);
                    if (_tapQ.Count == 64)
                        Log("WARN", "写回队列积压到 64 帧：虚拟网卡写入受阻（收包仍在继续，但会丢帧）");
                    System.Threading.Monitor.PulseAll(_tapQlk);
                }
            }
        }

        void OnProbe(Pkt p, IPEndPoint from)
        {
            SendPacketTo(K.TAck, _myMac, p.Src, p.Payload, from);
        }

        void OnAck(Pkt p, IPEndPoint from)
        {
            lock (_lk)
            {
                foreach (var peer in _peers.Values)
                {
                    if (!H.MacEq(peer.Mac, p.Src)) continue;
                    peer.LastAck = DateTime.UtcNow;
                    peer.Acked++;
                    peer.ProbeAcks++;
                    // 只有从对端公网地址直接回来的应答才算直连；
                    // 经服务器转发的应答不能用来确认对端地址，否则会把服务器地址当对端。
                    if (_srv == null || !from.Equals(_srv))
                    {
                        peer.LastDirectAck = DateTime.UtcNow;
                        peer.Ep = from;
                    }
                    // 延迟对两种路径都照实测量：直连是单程往返，中转为「我→服务器→对方→服务器→我」的整程往返
                    if (peer.ProbeSentAt != DateTime.MinValue)
                    {
                        double ms = (DateTime.UtcNow - peer.ProbeSentAt).TotalMilliseconds;
                        if (ms > 0 && ms < 5000) peer.Rtt = ms;
                    peer.ProbeTries = 0;
                        peer.ProbeSentAt = DateTime.MinValue;
                    }
                    break;
                }
            }
            var h = OnPeers;
            if (h != null) { try { h(); } catch (Exception) { } }
        }

        /// <summary>局域网发现类组播：mDNS(224.0.0.251) / LLMNR(224.0.0.252) / SSDP(239.255.255.250)。</summary>
        static bool IsDiscoveryMulticast(byte[] mac)
        {
            if (mac == null || mac.Length < 6) return false;
            // 01:00:5e:00:00:fb  mDNS
            if (mac[0] == 0x01 && mac[1] == 0x00 && mac[2] == 0x5e && mac[3] == 0x00 && mac[4] == 0x00 && mac[5] == 0xfb) return true;
            // 01:00:5e:00:00:fc  LLMNR
            if (mac[0] == 0x01 && mac[1] == 0x00 && mac[2] == 0x5e && mac[3] == 0x00 && mac[4] == 0x00 && mac[5] == 0xfc) return true;
            // 01:00:5e:7f:ff:fa  SSDP / WS-Discovery
            if (mac[0] == 0x01 && mac[1] == 0x00 && mac[2] == 0x5e && mac[3] == 0x7f && mac[4] == 0xff && mac[5] == 0xfa) return true;
            return false;
        }

        /// <summary>收到 ARP 请求且问的是我的虚拟 IP 时，直接替他回一条应答（同时喂给自己的协议栈）。</summary>
        void AnswerArpIfAsked(byte[] f)
        {
            try
            {
                if (f == null || f.Length < 42 || _myMac == null || _vip == null) return;
                if ((f[12] != 0x08) || (f[13] != 0x06)) return;      // 不是 ARP
                if (f[20] != 0 || f[21] != 1) return;                // 不是 request
                var mine = _vip.GetAddressBytes();
                if (f[38] != mine[0] || f[39] != mine[1] || f[40] != mine[2] || f[41] != mine[3]) return;   // 问的不是我

                var r = new byte[42];
                Buffer.BlockCopy(f, 22, r, 0, 6);                    // 目的 = 请求方 MAC
                for (int i = 0; i < 6; i++) r[6 + i] = _myMac[i];
                r[12] = 0x08; r[13] = 0x06;
                r[14] = 0x00; r[15] = 0x01; r[16] = 0x08; r[17] = 0x00;
                r[18] = 6; r[19] = 4; r[20] = 0x00; r[21] = 0x02;
                Buffer.BlockCopy(_myMac, 0, r, 22, 6);
                Buffer.BlockCopy(_vip.GetAddressBytes(), 0, r, 28, 4);
                Buffer.BlockCopy(f, 22, r, 32, 6);                   // tha = 请求方 MAC
                Buffer.BlockCopy(f, 28, r, 38, 4);                   // tpa = 请求方 IP

                Peer peer = null;
                lock (_lk)
                {
                    foreach (var v in _peers.Values) if (H.MacEq(v.Mac, Slice(r, 0, 6))) { peer = v; break; }
                }
                if (peer != null) SendRaw(peer, BuildData(Slice(r, 0, 6), r));
                try { if (_tap != null) _tap.Write(r); } catch (Exception) { }
                Log("INFO", "回答 ARP 询问：" + _vip + " 在 " + H.Mac(_myMac));
            }
            catch (Exception) { }
        }

        // ---- 数据面计数（诊断用）：从 TAP 读出 / 发往网络 / 从网络收到 / 写回 TAP
        long _cTapIn, _cTapOut, _cSent, _cRecv, _cBadTag, _cReplay, _cWriteErr, _cSlowWrite, _cDropMcast, _cMcastFwd;
        // 写回 TAP 走独立线程：TAP 队列满时 WriteFile 会阻塞，
        // 直接写在收包线程里会把整个收包循环卡住（表现为探测延迟飙到秒级、数据断流）。
        readonly Queue<byte[]> _tapQ = new Queue<byte[]>();
        readonly object _tapQlk = new object();
        Thread _tapW;
        int _cLogIn, _cLogOut, _cLogRoute;

        void OnTapFrame(byte[] frame)
        {
            if (!_run) return;
            if (frame.Length < 14) return;
            if (frame.Length > K.MaxPayload - 24)
            {
                Log("WARN", "帧太大被丢弃：" + frame.Length + " 字节（MTU 设置过高？）");
                return;
            }
            var dst = new byte[6];
            Buffer.BlockCopy(frame, 0, dst, 0, 6);

            System.Threading.Interlocked.Increment(ref _cTapIn);
            if (_cLogOut < 3 && dst.Length == 6)
            {
                _cLogOut++;
                int et = frame.Length >= 14 ? ((frame[12] << 8) | frame[13]) : 0;
                Log("INFO", "TAP→ 读出帧 len=" + frame.Length + " dst=" + H.Mac(dst)
                    + " type=0x" + et.ToString("x4"));
                if (et == 0x0806 && frame.Length >= 42)
                    Log("INFO", "  ARP " + (frame[21] == 1 ? "请求" : (frame[21] == 2 ? "应答" : "?"))
                        + " who-has " + new System.Net.IPAddress(new byte[] { frame[38], frame[39], frame[40], frame[41] })
                        + " tell " + new System.Net.IPAddress(new byte[] { frame[28], frame[29], frame[30], frame[31] }));
            }

            bool isBcast = H.IsBcast(dst);
            if (!isBcast && (dst[0] & 1) == 1)
            {
                if (IsDiscoveryMulticast(dst))
                {
                    // 局域网发现类组播（mDNS / LLMNR / SSDP）：游戏"局域网列表"靠它们找房间，
                    // 直接丢掉会让对端刷不出房间，所以按广播转发出去。
                    isBcast = true;
                    System.Threading.Interlocked.Increment(ref _cMcastFwd);
                }
                else
                {
                    // 其余组播（33:33 的 IPv6 ND 噪声等）：对端只认广播与单播，转了也是白扔
                    System.Threading.Interlocked.Increment(ref _cDropMcast);
                    return;
                }
            }

            var targets = new List<Peer>();
            lock (_lk)
            {
                if (isBcast)
                {
                    targets.AddRange(_peers.Values);
                }
                else
                {
                    foreach (var peer in _peers.Values)
                        if (H.MacEq(peer.Mac, dst)) targets.Add(peer);
                    if (targets.Count == 0)
                    {
                        // 还不认识这个 MAC：像交换机一样泛洪
                        targets.AddRange(_peers.Values);
                    }
                }
            }
            if (targets.Count == 0) return;

            foreach (var peer in targets)
            {
                bool direct = peer.Direct && !Cfg.ForceRelay && DateTime.UtcNow >= peer.RelayUntil;
                if (_cLogRoute < 3)
                {
                    _cLogRoute++;
                    string route = (direct && peer.Ep != null)
                        ? ("直连 " + peer.Ep)
                        : ("中转 " + (_srv == null ? "?" : _srv.ToString()));
                    Log("INFO", "  → 发出 dst=" + H.Mac(dst) + " 走" + route
                        + "（Direct=" + peer.Direct + " RelayUntil=" + peer.RelayUntil.ToString("HH:mm:ss") + "）");
                }
                SendRaw(peer, BuildData(dst, frame));
            }
        }

        void SendRaw(Peer peer, byte[] raw)
        {
            bool direct = peer.Direct && !Cfg.ForceRelay && DateTime.UtcNow >= peer.RelayUntil;
            var to = direct ? peer.Ep : _srv;
            if (to == null) return;
            try
            {
                _sock.SendTo(raw, to);
                System.Threading.Interlocked.Increment(ref _cSent);
                peer.Sent++;                      // 仅用于日志里的数据帧计数
            }
            catch (Exception) { }
        }

        /// <summary>后台线程兜底：任何未处理异常都只记日志、不让进程直接消失。</summary>
        ThreadStart Guard(string name, ThreadStart body)
        {
            return delegate
            {
                try { body(); }
                catch (Exception ex)
                {
                    Log("ERROR", name + "线程异常退出：" + ex.GetType().Name + " " + ex.Message);
                    try { SetState("异常断开"); } catch (Exception) { }
                }
            };
        }

        void RxLoop()
        {
            var buf = new byte[2048];
            while (_run)
            {
                try
                {
                    EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                    int n = _sock.ReceiveFrom(buf, ref ep);
                    var p = Pkt.Parse(buf, n);
                    if (p != null) Dispatch(p, (IPEndPoint)ep);
                }
                catch (SocketException) { }
                catch (ObjectDisposedException) { break; }
                catch (Exception e) { Log("WARN", "收包异常: " + e.Message); }
            }
        }

        // 手动触发一次探测（成员列表右键「刷新延迟」用）
        /// <summary>把昵称发给服务器（认证通过后调用；空串= 清空昵称）。</summary>
        public void SendNick(string name)
        {
            try { if (_run && _myMac != null) SendPacket(K.TName, _myMac, _myMac, Encoding.UTF8.GetBytes(name ?? "")); }
            catch (Exception) { }
        }

        public void PingPeers(byte[] mac)
        {
            lock (_lk)
            {
                foreach (var p in _peers.Values)
                {
                    if (mac != null && mac.Length == 6 && !H.MacEq(p.Mac, mac)) continue;
                    p.ProbeAt = DateTime.MinValue;
                    p.ProbeGap = 3;
                }
            }
        }

        // 只做「从队列取帧 → 写进虚拟网卡」，与收包/探测完全解耦
        void TapWriteLoop()
        {
            if (_tap != null) _tap.NoteWriterThread();
            while (_run)
            {
                byte[] f = null;
                lock (_tapQlk)
                {
                    if (_tapQ.Count == 0) System.Threading.Monitor.Wait(_tapQlk, 200);
                    if (_tapQ.Count > 0) f = _tapQ.Dequeue();
                }
                if (f == null) continue;
                try
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    bool ok = _tap != null && _tap.Write(f);
                    sw.Stop();
                    if (sw.ElapsedMilliseconds > 500)
                    {
                        long slow = System.Threading.Interlocked.Increment(ref _cSlowWrite);
                        if (slow <= 3) Log("WARN", "写回虚拟网卡耗时 " + sw.ElapsedMilliseconds + "ms（TAP 队列可能被堵住）");
                    }
                    if (ok) System.Threading.Interlocked.Increment(ref _cTapOut);
                    else if (_tap != null && _tap.LastWriteCanceled)
                    {
                        long n = System.Threading.Interlocked.Increment(ref _cSlowWrite);
                        if (n <= 3) Log("WARN", "写回被取消：驱动超过 300ms 没返回，本帧丢弃（累计 " + _tap.WriteTimeouts + " 次）");
                    }
                    else
                    {
                        long n = System.Threading.Interlocked.Increment(ref _cWriteErr);
                        if (n <= 2) Log("WARN", "写回虚拟网卡失败（第 " + n + " 次）len=" + f.Length);
                    }
                }
                catch (Exception e)
                {
                    long n = System.Threading.Interlocked.Increment(ref _cWriteErr);
                    if (n <= 2) Log("WARN", "写回虚拟网卡异常：" + e.Message);
                }
            }
        }

        // 低打扰心跳：服务器保活 8 秒一次；对端探测按需，失败后指数退避到 16 秒
        /// <summary>记下这个 MAC 还活着（任何帧都算），供超时剔除用。</summary>
        void TouchPeer(byte[] mac)
        {
            lock (_lk)
            {
                Peer peer;
                if (_peers.TryGetValue(H.Mac(mac), out peer)) peer.LastSeen = DateTime.UtcNow;
            }
        }

        /// <summary>收到一条对端原始以太网帧（已解密）。测试与「传输」页可以订阅。</summary>
        public event Action<byte[]> FrameReceived;

        /// <summary>把一帧当成「从虚拟网卡读到」注入，走真实发送路径（测试用，需要有连接）。</summary>
        public bool TestInjectTap(byte[] frame)
        {
            if (State != "已连接" || frame == null) return false;
            OnTapFrame(frame);
            return true;
        }

        void TickLoop()
        {
            int t = 0;
            while (_run)
            {
                Thread.Sleep(500);
                t++;
                if (t % 16 == 0)   // 每 8 秒保活一次：既刷新 NAT 映射，又不制造流量
                {
                    lock (_lk) { if (_echoPend.Count < 6) _echoPend.Enqueue(DateTime.UtcNow); }
                    SendPacket(K.TEcho, _myMac, _myMac, H.Rand(8));
                }
                if (t % 20 == 0)   // 每 10 秒一行数据面统计（全 0 也打，便于确认「一帧都没读到」）
                {
                    Log("INFO", "数据面 10s：TAP读出 " + _cTapIn + " · 发出 " + _cSent
                        + " · 收到 " + _cRecv + " · 写回 " + _cTapOut
                        + " · 验签失败 " + _cBadTag + " · 重放丢弃 " + _cReplay
                        + " · 写回失败 " + _cWriteErr + " · 写回超时 " + (_tap == null ? 0 : _tap.WriteTimeouts)
                        + " · 组播忽略 " + _cDropMcast + " · 发现组播转发 " + _cMcastFwd);
                }
                // 地址体检：地址被系统或别的程序抽走时，界面会显示已连接但实际不通
                // 连接 2 秒后统一发一次免费 ARP 宣告（已过 DAD 窗口）；
                // 之后每 30 秒补一次，照顾「对方比我晚连上」的情况。
                if (State == "已连接" && (t == 4 || (t > 4 && t % 60 == 0))) AnnounceArpToAll();

                // 昵称自愈：每 30 秒重报一次（幂等），并在迟迟收不到昵称表时提示服务端可能没更新
                if (State == "已连接" && t % 60 == 0 && !string.IsNullOrEmpty(Nick)) SendNick(Nick);
                if (State == "已连接" && t == 16 && !_gotNames)
                    Log("WARN", "连上 8 秒仍未收到昵称表：服务端可能还是旧版（需更新 server 并重启）");

                // 保活看门狗：连续 3 次（约 24 秒）没有收到回应，判定链路已死，交给界面自动重连
                // t>40（约 20 秒）才开始判定：新连接刚建立时，上一轮的探针/应答可能还在路上，
                // 过早判定会「刚连上就被踢掉重连」
                if (t % 20 == 5 && t > 40 && State == "已连接")
                {
                    int pend; lock (_lk) pend = _echoPend.Count;
                    // 丢包高的网络里，连续 3 次（24 秒）误判概率不低：放宽到 5 次（40 秒）
                    if (pend >= 5) { Log("WARN", "连续 " + pend + " 次保活没有回应，判定链路已断"); SetState("异常断开"); }
                }

                if (t % 20 == 10 && State == "已连接" && !string.IsNullOrEmpty(_tapConn))
                {
                    string other;
                    if (!NicHasIpOn(_tapConn, _vip.ToString(), out other))
                        Log("WARN", "虚拟 IP " + _vip + " 已不在「" + _tapConn + "」上"
                            + (other != null ? "（跑到了「" + other + "」）" : "")
                            + " —— 现在肯定 ping 不通，请重新点一次「连接」");
                }

                var now = DateTime.UtcNow;
                lock (_lk)
                {
                    // 对端静默太久就摘掉（超时自动摘除），避免"人已下线还显示在线"
                    if (t % 20 == 0)
                    {
                        List<string> dead = null;
                        foreach (var kv in _peers)
                        {
                            var ps = kv.Value;
                            if (ps.LastSeen == DateTime.MinValue) continue;
                            if ((now - ps.LastSeen).TotalSeconds <= 90) continue;
                            if (dead == null) dead = new List<string>();
                            dead.Add(kv.Key);
                        }
                        if (dead != null)
                            foreach (var k in dead)
                            {
                                _peers.Remove(k);
                                _rxWins.Remove(k);
                                Log("INFO", "成员超时下线 " + k + "（90 秒没有任何帧）");
                            }
                    }

                    foreach (var peer in _peers.Values)
                    {
                        if (peer.Ep == null) continue;
                        if (now < peer.ProbeAt) continue;              // 退避期内，不打扰
                        peer.ProbeSentAt = now;
                        if (peer.ProbeTries < 1000) peer.ProbeTries++;
                        // 直连：直接打对端公网地址；中转：打服务器，让服务器转发给对端
                        IPEndPoint probeTo = (peer.Direct || _srv == null) ? peer.Ep : _srv;
                        if (peer.Probes >= 20) { peer.Probes = 0; peer.ProbeAcks = 0; }   // 滑动窗口
                        SendPacketTo(K.TProbe, _myMac, peer.Mac, H.Rand(8), probeTo);
                        peer.Probes++;
                        // 中转期间仍定期试一次直连，打通了就自动升级
                        if (!peer.Direct && peer.Ep != null && _srv != null && (t % 8) == 0)
                        {
                            // 直连试探只用于“能否打洞”，不计入丢包分母：
                            // 在中转场景下它注定失败，算进去会平白贡献 10%+ 的假丢包。
                            SendPacketTo(K.TProbe, _myMac, peer.Mac, H.Rand(8), peer.Ep);
                        }
                        // 丢得厉害就走中转（用探测口径，不用数据帧）
                        if (peer.Loss > 0.2 && peer.Direct) peer.RelayUntil = DateTime.UtcNow.AddSeconds(30);
                        // 探测节奏：还没通过就 3 秒一次（快速定档），通了之后 20 秒一次（安静）
                        peer.ProbeGap = peer.LastAck == DateTime.MinValue ? 3 : 20;
                        peer.ProbeAt = now.AddSeconds(peer.ProbeGap);
                    }
                }
            }
        }

        // ---------------------------------------------------------- 加密
        // 线上格式：头(34) | iv(8) | 密文 | tag(16)
        // 密钥流 = HMAC-SHA256(kEnc, iv || 计数器)；tag = HMAC-SHA256(kMac, 头 || iv || 密文)[:16]
        byte[] BuildData(byte[] dst, byte[] frame)
        {
            var iv = H.Rand(8);
            var ct = H.Xor(_kEnc, iv, frame);
            _seq++;
            var hdr = new Pkt().HeaderBytes(K.TData, _myMac, dst, _seq, 8 + ct.Length + 16);
            var tag = Link.Slice(H.Hmac(_kMac, hdr, iv, ct), 0, 16);
            return H.Concat(hdr, iv, ct, tag);
        }

        bool Open(Pkt p, byte[] iv, byte[] ct, byte[] tag, out byte[] plain)
        {
            plain = null;
            var want = Link.Slice(H.Hmac(_kMac, p.Raw, iv, ct), 0, 16);
            if (!H.CtEq(want, tag)) return false;
            plain = H.Xor(_kEnc, iv, ct);
            return true;
        }

        public static byte[] Slice(byte[] b, int off, int len)
        {
            if (b == null) return new byte[0];
            if (off < 0) off = 0;
            if (off > b.Length) return new byte[0];
            if (len < 0) len = 0;
            if (off + len > b.Length) len = b.Length - off;
            var r = new byte[len];
            Buffer.BlockCopy(b, off, r, 0, len);
            return r;
        }

        // ---------------------------------------------------------- 网卡配置
        /// <summary>解析虚拟 IP，允许写成 "10.99.7.7" 或 "10.99.7.7/24"（默认 /24）。</summary>
        public static bool ParseVip(string s, out IPAddress ip, out int prefix, out string err)
        {
            ip = null; prefix = 24; err = null;
            if (string.IsNullOrWhiteSpace(s)) { err = "虚拟 IP 不能为空"; return false; }
            s = s.Trim();
            var parts = s.Split('/');
            if (parts.Length > 2) { err = "格式应为 10.99.7.7 或 10.99.7.7/24"; return false; }
            IPAddress a;
            if (!IPAddress.TryParse(parts[0].Trim(), out a) || a.AddressFamily != AddressFamily.InterNetwork)
            { err = "虚拟 IP 必须是 IPv4 地址，例如 10.99.7.7"; return false; }
            if (parts.Length == 2)
            {
                int bits;
                if (!int.TryParse(parts[1].Trim(), out bits) || bits < 8 || bits > 30)
                { err = "网段位数应在 8–30 之间（默认 24，例如 /24）"; return false; }
                prefix = bits;
            }
            ip = a;
            return true;
        }

        /// <summary>把 /n 转成点分掩码，例如 24 → 255.255.255.0。</summary>
        public static string MaskFromPrefix(int bits)
        {
            if (bits >= 32) return "255.255.255.255";
            if (bits <= 0) return "0.0.0.0";
            uint m = 0xFFFFFFFFu << (32 - bits);
            return ((m >> 24) & 255) + "." + ((m >> 16) & 255) + "." + ((m >> 8) & 255) + "." + (m & 255);
        }

        static bool ConfigureNic(string conn, IPAddress ip, int prefix, out string err)
        {
            err = null;

            // 先关掉重复地址检测（DAD）：TAP 是点对点链路，DAD 会把我们自己的免费 ARP 宣告
            // 当成「别人已经占了这个地址」，于是地址被判成 Duplicate —— 看着设上了、实际不可用，
            // 表现就是「连自己都 ping 不通」。关掉它，地址直接进 Preferred。
            Run("netsh", "interface ipv4 set interface \"" + conn + "\" dadtransmits=0");
            string o1 = Run("netsh", "interface ipv4 set address name=\"" + conn + "\" static " +
                ip + " " + MaskFromPrefix(prefix));
            Run("netsh", "interface ipv4 set subinterface \"" + conn + "\" mtu=" + K.TapMtu + " store=persistent");

            // netsh 退出码不可靠（网卡名不对 / 网卡被禁用 / 无权限都可能是 0 或非 0），
            // 真正以「这个地址有没有落到网卡上」为准，最多等 2.5 秒。
            string otherNic;
            for (int i = 0; i < 10; i++)
            {
                if (NicHasIpOn(conn, ip.ToString(), out otherNic))
                {
                    FirewallNote = EnsureFirewall(ip);

                    // 「地址在」不等于「地址能用」：Duplicate 状态下 ping 自己也不通。
                    // 这里用系统 ping 真打一次；失败就删掉重设一遍再试。
                    if (!PingSelf(ip))
                    {
                        TapDevice.TracePub("WARN", "虚拟 IP " + ip + " 设上了但 ping 不通，判定为重复地址，正在重置");
                        Run("netsh", "interface ipv4 delete address name=\"" + conn + "\" addr=" + ip);
                        System.Threading.Thread.Sleep(200);
                        Run("netsh", "interface ipv4 set address name=\"" + conn + "\" static " +
                            ip + " " + MaskFromPrefix(prefix));
                        System.Threading.Thread.Sleep(600);
                        if (!PingSelf(ip))
                        {
                            TapDevice.TracePub("WARN", "虚拟 IP " + ip + " 仍然 ping 不通（重复地址检测冲突）；"
                                + "请在服务器上确认没有别的机器占用这个 IP，或换一个虚拟 IP");
                        }
                        else TapDevice.TracePub("INFO", "重置后虚拟 IP " + ip + " 已可用");
                    }
                    return true;
                }
                System.Threading.Thread.Sleep(250);
            }
            NicHasIpOn(conn, ip.ToString(), out otherNic);
            if (otherNic != null)
            {
                err = "地址 " + ip + " 落在「" + otherNic + "」上，不是当前用的「" + conn + "」"
                    + " —— 多半是别的虚拟网卡（加速器 / 旧版残留）还占着这个 IP，"
                    + "请在「驱动状态」里换一张网卡，或把那张网卡的 IP 改掉";
                return false;
            }
            err = "网卡「" + conn + "」没有拿到 " + ip
                + (string.IsNullOrEmpty(NicIpReason) ? "" : "；" + NicIpReason)
                + (string.IsNullOrEmpty(o1) ? "" : "（netsh: " + o1.Trim() + "）");
            return false;
        }

        // ---------------------------------------------------- 对系统的改动 & 还原
        /// <summary>连接时关掉虚拟网卡的 IPv6（省掉 9 帧/秒的邻居发现噪声），返回是否由我们关的。</summary>
        static bool DisableIpv6OnNic(string conn, out string note)
        {
            note = "";
            int code;
            string o = RunEx("netsh", "interface ipv6 set interface \"" + conn + "\" disabled", out code);
            if (code == 0)
            {
                note = "已在虚拟网卡上关闭 IPv6（断开时恢复）";
                return true;
            }
            note = "IPv6 未关闭（netsh 返回 " + code + (string.IsNullOrEmpty(o) ? "" : "：" + o.Trim()) + "），不影响使用";
            return false;
        }

        /// <summary>断开时把我们对系统做的改动还原：IPv6 恢复原状、删掉我们设的静态 IP。</summary>
        void RestoreSystemChanges()
        {
            if (string.IsNullOrEmpty(_tapConn)) return;

            if (_ipv6OffByUs)
            {
                int code;
                RunEx("netsh", "interface ipv6 set interface \"" + _tapConn + "\" enabled", out code);
                Log(code == 0 ? "INFO" : "WARN",
                    code == 0 ? "已恢复虚拟网卡的 IPv6 设置" : "恢复 IPv6 失败（netsh 返回 " + code + "），可在网络适配器里手动启用");
                _ipv6OffByUs = false;
            }

            // 故意不删虚拟 IP：删掉后网卡会回落到 169.254.x（自动私有地址），
            // 表现就是「界面显示已连接、却连自己都 ping 不通」，极难排查。
            // 留着没有副作用——下次连接会直接覆盖它。
            Log("INFO", "断开完成（保留虚拟 IP " + _vip + "，下次连接会直接覆盖）");
            _tapConn = "";
        }

        /// <summary>用系统 ping 打自己一次，确认地址真的可用（Duplicate 状态会失败）。</summary>
        static bool PingSelf(IPAddress ip)
        {
            try
            {
                int code;
                RunEx("ping", "-n 1 -w 600 " + ip, out code);
                return code == 0;
            }
            catch (Exception) { return true; }   // 拿不到退出码时不误判
        }

        /// <summary>上一步防火墙处理结果，供调用方记日志。</summary>
        public static string FirewallNote = "";

        /// <summary>
        /// 放行虚拟网段：新建的 TAP 网卡通常被 Windows 归到「公用网络」，
        /// 默认策略会丢掉别人发来的所有入站包（ping、游戏、文件传输都算）。
        /// 这里按网段加一条入站放行，带 ICMP 允许。
        /// </summary>
        static string EnsureFirewall(IPAddress vip)
        {
            var b = vip.GetAddressBytes();
            string subnet = b[0] + "." + b[1] + "." + b[2] + ".0/24";
            const string name = "Vela 虚拟网放行";
            int code;
            RunEx("netsh", "advfirewall firewall show rule name=\"" + name + "\"", out code);
            if (code == 0) return "防火墙已有放行规则（" + subnet + "）";

            string o1 = RunEx("netsh", "advfirewall firewall add rule name=\"" + name +
                "\" dir=in action=allow protocol=any remoteip=" + subnet + " profile=any", out code);
            if (code != 0)
                return "未能添加防火墙放行规则：" + (string.IsNullOrEmpty(o1) ? "netsh 返回 " + code : o1.Trim());

            RunEx("netsh", "advfirewall firewall add rule name=\"" + name + " ICMP\" dir=in action=allow " +
                "protocol=icmpv4:8,any remoteip=" + subnet + " profile=any", out code);
            return "已放行虚拟网段 " + subnet + "（入站全协议 + ICMP）";
        }

        static string RunEx(string exe, string args, out int code)
        {
            code = -1;
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(exe, args);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (var p = System.Diagnostics.Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    string e = p.StandardError.ReadToEnd();
                    p.WaitForExit(6000);
                    code = p.ExitCode;
                    return ((o ?? "") + (e ?? "")).Trim();
                }
            }
            catch (Exception ex) { return ex.Message; }
        }

        static string Run(string exe, string args)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(exe, args);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (var p = System.Diagnostics.Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    string e = p.StandardError.ReadToEnd();
                    p.WaitForExit(4000);
                    string txt = ((o ?? "") + (e ?? "")).Trim();
                    return txt;
                }
            }
            catch (Exception ex) { return ex.Message; }
        }

        static byte[] NicMacByName(string connName)
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (string.Equals(ni.Name, connName, StringComparison.OrdinalIgnoreCase))
                    {
                        var b = ni.GetPhysicalAddress().GetAddressBytes();
                        if (b.Length == 6 && !IsZeroMac(b)) return b;
                    }
                }
            }
            catch (Exception) { }
            return null;
        }
        static bool IsZeroMac(byte[] m)
        {
            for (int i = 0; i < 6; i++) if (m[i] != 0) return false;
            return true;
        }

        static byte[] NicMac(string guid)
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (string.Equals(ni.Id, guid, StringComparison.OrdinalIgnoreCase))
                    {
                        var b = ni.GetPhysicalAddress().GetAddressBytes();
                        if (b.Length == 6) return b;
                    }
                }
            }
            catch (Exception) { }
            return null;
        }

        // ---------------------------------------------------------- 自检
        public string Diagnose(StepHandler report)
        {
            var sb = new StringBuilder();
            int ok = 0, bad = 0;
            Action<string, bool, string> R = (n, o, d) =>
            {
                if (o) ok++; else bad++;
                sb.AppendLine((o ? "[ OK ] " : "[FAIL] ") + n + (string.IsNullOrEmpty(d) ? "" : " —— " + d));
                if (report != null) { try { report(n, o, d); } catch (Exception) { } }
            };

            Cfg cfg = Cfg;
            if (cfg == null) { R("读取配置", false, "没有配置"); return sb.ToString(); }

            // 1 参数
            bool pOk = !string.IsNullOrEmpty(cfg.Server) && !string.IsNullOrEmpty(cfg.Group)
                       && !string.IsNullOrEmpty(cfg.Password) && !string.IsNullOrEmpty(cfg.Vip);
            IPEndPoint srv = null;
            bool epOk = pOk && ParseEndPoint(cfg.Server, out srv);
            IPAddress vip = null;
            bool vipOk = false;
            try { vip = IPAddress.Parse(cfg.Vip); vipOk = vip.AddressFamily == AddressFamily.InterNetwork; }
            catch (Exception) { }
            R("参数格式", pOk && epOk && vipOk,
              pOk && epOk && vipOk ? cfg.Server + " / 组 " + cfg.Group + " / " + cfg.Vip
                                   : "服务器要写成 IP:端口，虚拟 IP 要写 IPv4");
            if (!(pOk && epOk && vipOk)) return sb.ToString();

            {
                bool bound; string detail;
                CheckVipBound(cfg.Vip, out bound, out detail);
                R("虚拟 IP 是否生效", bound, detail);
            }

            // 连接中只做只读自检：绝不碰 _sock / _master / _srv，也不发 AUTH
            // （旧实现会替换套接字与密钥、并用同一 MAC 重新认证，会把在线会话顶掉）
            if (State == "已连接")
            {
                R("虚拟网卡", true, _tap != null ? "正在被当前连接使用（跳过独占打开）" : "当前连接已持有");

                Socket probe = null;
                try
                {
                    probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                    probe.Bind(new IPEndPoint(IPAddress.Any, 0));
                    probe.ReceiveTimeout = 1200;
                    var n2 = H.Rand(16);
                    var gb2 = Encoding.UTF8.GetBytes(_group);
                    var hello2 = H.Concat(n2, new[] { (byte)gb2.Length }, gb2);
                    var sw2 = System.Diagnostics.Stopwatch.StartNew();
                    probe.SendTo(Pkt.Build(K.THello, new byte[6], new byte[6], 1, hello2, 0), srv);
                    var buf2 = new byte[2048];
                    EndPoint any = new IPEndPoint(IPAddress.Any, 0);
                    int rl = probe.ReceiveFrom(buf2, ref any);
                    sw2.Stop();
                    var p2 = Pkt.Parse(buf2, rl);
                    bool okc = p2 != null && p2.Type == K.TChallenge;
                    R("服务器可达", okc, okc
                        ? "HELLO 往返 " + sw2.Elapsed.TotalMilliseconds.ToString("0") + "ms（只探测，不认证）"
                        : "收到意外应答，类型 " + (p2 == null ? "无法解析" : p2.Type.ToString()));
                }
                catch (Exception e)
                {
                    R("服务器可达", false, "探测失败：" + e.Message);
                }
                finally { if (probe != null) { try { probe.Close(); } catch (Exception) { } } }

                R("服务器回声（当前连接）", EchoOk >= 3,
                  EchoAll > 0 ? EchoOk + "/" + EchoAll + " 次，服务器往返 " + SrvRtt.ToString("0") + "ms" : "还没有回声数据");

                int pc = _peers.Count, dc = 0;
                foreach (var q in _peers.Values) if (q.Direct) dc++;
                R("组内成员", true, pc == 0 ? "当前没有其他成员" : pc + " 位其他成员，直连 " + dc + "/" + pc);

                bool ipSet2 = NicHasIp(vip.ToString());
                R("本机虚拟网卡已配置 IP", ipSet2, ipSet2 ? vip + " 已生效" : "还没配上（连接时才会配置）");

                R("总结", bad == 0,
                  bad == 0 ? "连接状态正常（在线自检，未干预链路）" : (bad + " 项异常，见上面逐条原因"));
                return sb.ToString();
            }

            _group = cfg.Group; _pass = cfg.Password;
            _vip = vip;
            _master = H.Sha256("vela|v2|" + _group + "|" + _pass);
            _kEnc = H.Hmac(_master, Encoding.ASCII.GetBytes("data-enc"));
            _kMac = H.Hmac(_master, Encoding.ASCII.GetBytes("data-mac"));
            _srv = srv;

            // 2 虚拟网卡
            var taps = Tap.List();
            R("找到 TAP 虚拟网卡", taps.Count > 0, taps.Count > 0 ? taps.Count + " 块" : "没有，请先装 tap-windows 驱动");
            TapInfo pick = null;
            if (taps.Count > 0)
            {
                foreach (var t in taps) if (!string.IsNullOrEmpty(cfg.TapConn) && t.ConnName == cfg.TapConn) { pick = t; break; }
                if (pick == null) foreach (var t in taps) if (t.Desc.IndexOf("TAP-Windows Adapter V9", StringComparison.OrdinalIgnoreCase) >= 0) { pick = t; break; }
                if (pick == null) pick = taps[0];
                R("选用网卡", true, pick.ConnName + " / " + pick.Desc);
            }

            // 3 打开 TAP
            TapDevice tap = null;
            if (pick != null)
            {
                try
                {
                    tap = new TapDevice();
                    tap.Open(pick.DevicePath);
                    R("打开 TAP 设备", true, "驱动 " + tap.Version());
                }
                catch (Exception e)
                {
                    R("打开 TAP 设备", false, e.Message + "（需要管理员运行，或网卡被其他虚拟网卡软件占用）");
                }
            }

            // 4 绑定 UDP
            Socket sock = null;
            try
            {
                sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                sock.Bind(new IPEndPoint(IPAddress.Any, cfg.LocalPort));
                sock.ReceiveTimeout = 300;
                _sock = sock;
                R("绑定本地 UDP 端口", true, ((IPEndPoint)sock.LocalEndPoint).Port.ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception e)
            {
                R("绑定本地 UDP 端口", false, e.Message);
                if (tap != null) tap.Close();
                return sb.ToString();
            }

            _myMac = pick != null ? (NicMac(pick.Guid) ?? H.DeriveMac(_group, _vip.ToString()))
                                  : H.DeriveMac(_group, _vip.ToString());

            // 5 HELLO / CHALLENGE
            var nonce_c = H.Rand(16);
            byte[] nonce_s = null, cookie = null;
            var gb = Encoding.UTF8.GetBytes(_group);
            var hello = H.Concat(nonce_c, new[] { (byte)gb.Length }, gb);
            int tries = 0; double helloMs = -1;
            for (int i = 0; i < 3; i++)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                SendPacket(K.THello, new byte[6], new byte[6], hello);
                var p = Pump(1000, t => t == K.TChallenge || t == K.TAuthFail);
                sw.Stop();
                if (p == null) continue;
                if (p.Type == K.TAuthFail)
                {
                    int st = p.Payload.Length > 0 ? p.Payload[0] : -1;
                    R("服务器应答 HELLO", false, "服务器直接拒绝：" + K.StatusText(st));
                    break;
                }
                if (p.Payload.Length >= 40 && H.CtEq(Link.Slice(p.Payload, 0, 16), nonce_c))
                {
                    tries++;
                    helloMs = helloMs < 0 ? sw.Elapsed.TotalMilliseconds : Math.Min(helloMs, sw.Elapsed.TotalMilliseconds);
                    nonce_s = Link.Slice(p.Payload, 16, 16);
                    cookie = Link.Slice(p.Payload, 32, 8);
                }
            }
            R("服务器应答 HELLO", tries > 0, tries > 0 ? tries + "/3 次，最快 " + helloMs.ToString("0") + "ms（UDP 通）"
                                                       : "没回应：地址/端口错，或安全组没放行 UDP");
            if (nonce_s == null)
            {
                if (tap != null) tap.Close();
                sock.Close();
                _sock = null;
                return sb.ToString();
            }

            // 6 认证
            var proof = H.Hmac(_master, Encoding.ASCII.GetBytes("auth|2|"), nonce_c, nonce_s, cookie,
                               _myMac, _vip.GetAddressBytes(), gb);
            var auth = H.Concat(_myMac, _vip.GetAddressBytes(), new[] { (byte)gb.Length }, gb,
                                proof, nonce_c, nonce_s, cookie);
            SendPacket(K.TAuth, _myMac, _myMac, auth);
            var ack = Pump(2500, t => t == K.TAuthOk || t == K.TAuthFail);
            bool authOk = ack != null && ack.Type == K.TAuthOk && ack.Payload.Length >= 8 && ack.Payload[0] == K.SOk;
            string authDetail;
            if (ack == null) authDetail = "服务器没有回应认证请求";
            else if (ack.Type == K.TAuthFail) authDetail = K.StatusText(ack.Payload.Length > 0 ? ack.Payload[0] : -1);
            else if (ack.Payload.Length >= 8 && ack.Payload[0] != K.SOk) authDetail = K.StatusText(ack.Payload[0]);
            else authDetail = "服务器看到的我 " + H.IpFrom(ack.Payload, 2) + ":" + H.U16(ack.Payload, 6);
            R("身份认证（密码）", authOk, authDetail);

            var diagPeers = new List<Peer>();
            if (authOk)
            {
                // 7 回声
                int okEcho = 0; double sum = 0;
                for (int i = 0; i < 5; i++)
                {
                    var nonce = H.Rand(8);
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    SendPacket(K.TEcho, _myMac, _myMac, nonce);
                    var p = Pump(600, t => t == K.TEchoAck);
                    sw.Stop();
                    if (p != null && p.Payload.Length >= 8 && H.CtEq(Link.Slice(p.Payload, 0, 8), nonce))
                    {
                        okEcho++; sum += sw.Elapsed.TotalMilliseconds;
                    }
                }
                R("服务器回声测试", okEcho >= 4,
                  okEcho + "/5 次" + (okEcho > 0 ? "，平均 " + (sum / okEcho).ToString("0") + "ms" : "，链路/端口有问题"));

                // 8 成员
                var mp = Pump(1200, t => t == K.TMembers);
                int cnt = (mp != null && mp.Payload.Length > 0) ? mp.Payload[0] : -1;
                R("组内成员列表", cnt >= 0, cnt >= 0 ? cnt + " 位其他成员" : "没收到成员表（可能晚到，不影响）");

                // 9 本机网卡 IP
                bool ipSet = NicHasIp(vip.ToString());
                R("本机虚拟网卡已配置 IP", ipSet, ipSet ? vip + " 已生效" : "还没配上（连接时才会配置）");
            }

            // 10 结论
            R("总结", bad == 0, bad == 0 ? "全部正常，可以连接" : (bad + " 项异常，见上面逐条原因"));

            if (tap != null) tap.Close();
            try { sock.Close(); } catch (Exception) { }
            _sock = null;
            return sb.ToString();
        }

        // 上一轮 NicHasIp 只查地址、不查网卡状态，结果「地址写进注册表但网卡没启用」也会判成功
        public static string NicIpReason = "";

        /// <summary>只认「这张网卡」上的地址：避免别的虚拟网卡残留着同一个 IP 时误判成功。</summary>
        /// <summary>虚拟 IP 到底有没有真正生效：地址在不在、接口是不是 Up。
        /// ping 自己不通，九成是「地址写进去了但接口是未连接状态」。</summary>
        static void CheckVipBound(string vip, out bool ok, out string detail)
        {
            ok = false; detail = "";
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    bool has = false;
                    try
                    {
                        foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                            if (ua.Address.ToString() == vip) { has = true; break; }
                    }
                    catch (Exception) { continue; }
                    if (!has) continue;

                    if (ni.OperationalStatus == OperationalStatus.Up)
                    {
                        ok = true;
                        detail = "已绑定在「" + ni.Name + "」，接口状态 Up —— 本机 ping " + vip + " 应该能通";
                    }
                    else
                    {
                        detail = "地址写在「" + ni.Name + "」上，但接口状态是「"
                            + ni.OperationalStatus + "」（未连接）—— 虚拟网卡没被置为已连接，"
                            + "所以连自己都 ping 不通；请点「连接」重试，并把日志里「媒体状态」那行发给我们";
                    }
                    return;
                }
                detail = "系统里没有任何网卡持有 " + vip + " —— 地址没配上去";
            }
            catch (Exception ex) { detail = "检查失败：" + ex.Message; }
        }

        static bool NicHasIpOn(string conn, string ip, out string other)
        {
            other = null;
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    bool has = false;
                    try
                    {
                        foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                            if (ua.Address.ToString() == ip) { has = true; break; }
                    }
                    catch (Exception) { continue; }
                    if (!has) continue;
                    if (string.Equals(ni.Name, conn, StringComparison.OrdinalIgnoreCase))
                        return ni.OperationalStatus == OperationalStatus.Up;
                    if (other == null) other = ni.Name;
                }
            }
            catch (Exception) { }
            return false;
        }

        static bool NicHasIp(string ip)
        {
            NicIpReason = "";
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    try
                    {
                        bool has = false;
                        foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                            if (ua.Address.ToString() == ip) { has = true; break; }
                        if (!has) continue;
                        if (ni.OperationalStatus == OperationalStatus.Up) return true;
                        NicIpReason = "地址已写入「" + ni.Name + "」，但网卡状态是「" + ni.OperationalStatus
                                    + "」，这个状态收发不了报文";
                        return false;
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
            return false;
        }

        // ---------------------------------------------------------- 停止
        // 断开：UI 线程只做“发信号”，真正的收尾（关 socket、关 TAP 句柄）放后台。
        // 原因：TAP 驱动卡住时 CloseHandle 会阻塞十几秒，之前的实现直接在 UI 线程里调，
        // 点「断开」和点「关闭」都会整窗无响应。
        public void Stop()
        {
            if (System.Threading.Interlocked.Exchange(ref _stopped, 1) == 1) return;
            _run = false;
            SetState("未连接");          // 状态立刻落地（纯内存操作，不碰任何 IO）
            Stopping = true;
            _cleanEvt.Reset();
            System.Threading.ThreadPool.QueueUserWorkItem(delegate { Cleanup(); });
        }

        // 退出程序时用：只发个 BYE 就走，不关句柄、不等清理（进程退出时系统会收）
        public void StopForExit()
        {
            _run = false;
            try { if (_sock != null) SendPacket(K.TBye, _myMac ?? new byte[6], new byte[6], new byte[0]); } catch (Exception) { }
        }

        void Cleanup()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try { if (_sock != null) SendPacket(K.TBye, _myMac ?? new byte[6], new byte[6], new byte[0]); } catch (Exception) { }
            Thread.Sleep(60);
            try
            {
                if (_tap != null) _tap.AbortPendingIo();     // 先把卡住的读写取消掉，CloseHandle 才快
            }
            catch (Exception) { }
            try { if (_sock != null) _sock.Close(); } catch (Exception) { }
            try { lock (_tapQlk) { _tapQ.Clear(); System.Threading.Monitor.PulseAll(_tapQlk); } } catch (Exception) { }
            try { if (_tap != null) _tap.Close(); } catch (Exception) { }
            lock (_lk) _peers.Clear();
            RestoreSystemChanges();
            sw.Stop();
            if (sw.ElapsedMilliseconds > 2000)
                Log("WARN", "断开清理耗时 " + sw.ElapsedMilliseconds + "ms（TAP 驱动响应慢）");
            Stopping = false;
            _cleanEvt.Set();
        }
    }
}
