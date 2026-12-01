using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Vela
{
    /// <summary>一条保存下来的服务器记录。</summary>
    internal class ServerEntry
    {
        public string Name = "";
        public string Host = "";
        public int Port = 9528;
        public int Rtt = -1;          // 最近一次测速结果，-1 表示未知

        public string Address { get { return Host + ":" + Port; } }
        public string Latency { get { return Rtt < 0 ? "未测速" : Rtt + " ms"; } }

        public static ServerEntry Parse(string line)
        {
            if (string.IsNullOrEmpty(line)) return null;
            var parts = line.Split('|');
            if (parts.Length < 2) return null;
            var e = new ServerEntry();
            e.Name = parts[0].Trim();
            string addr = parts[1].Trim();
            int tmp;
            if (parts.Length >= 3 && int.TryParse(parts[2].Trim(), out tmp)) e.Port = tmp;
            int idx = addr.LastIndexOf(':');
            if (idx > 0 && int.TryParse(addr.Substring(idx + 1), out tmp))
            {
                e.Host = addr.Substring(0, idx);
                e.Port = tmp;
            }
            else e.Host = addr;
            if (e.Name.Length == 0) e.Name = e.Host;
            return e.Host.Length == 0 ? null : e;
        }

        public string Serialize()
        {
            return Name.Replace("|", " ") + "|" + Address;
        }
    }

    /// <summary>服务器地址簿，保存在程序数据目录的 servers.txt。</summary>
    internal static class ServerBook
    {
        static readonly List<ServerEntry> _items = new List<ServerEntry>();
        static bool _loaded;

        public static List<ServerEntry> Items
        {
            get { Ensure(); return _items; }
        }

        static string FilePath
        {
            get { return Path.Combine(Paths.DataDir(), "servers.txt"); }
        }

        static void Ensure()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    var e = ServerEntry.Parse(line);
                    if (e != null && Find(e.Host, e.Port) == null) _items.Add(e);
                }
            }
            catch (Exception) { }
        }

        public static void Save()
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var e in _items) sb.AppendLine(e.Serialize());
                File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(true));
            }
            catch (Exception) { }
        }

        public static ServerEntry Find(string host, int port)
        {
            foreach (var e in _items)
                if (string.Equals(e.Host, host, StringComparison.OrdinalIgnoreCase) && e.Port == port) return e;
            return null;
        }

        /// <summary>把 "host:port" 记入地址簿；已存在则只刷新端口。</summary>
        public static ServerEntry Remember(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            text = text.Trim();
            string host = text;
            int port = 9528;
            int idx = text.LastIndexOf(':');
            int tmp;
            if (idx > 0 && int.TryParse(text.Substring(idx + 1), out tmp)) { host = text.Substring(0, idx); port = tmp; }
            if (host.Length == 0) return null;

            var e = Find(host, port);
            if (e != null) return e;
            e = new ServerEntry { Name = host, Host = host, Port = port };
            _items.Insert(0, e);
            Save();
            return e;
        }

        public static void Add(ServerEntry e)
        {
            if (e == null || e.Host.Length == 0) return;
            if (Find(e.Host, e.Port) == null) _items.Insert(0, e);
            Save();
        }

        public static void Remove(ServerEntry e)
        {
            if (e == null) return;
            _items.Remove(e);
            Save();
        }
    }

    /// <summary>测速：发一个 HELLO，收到任意应答即算通，返回往返毫秒数。</summary>
    internal static class Latency
    {
        public static int Probe(string host, int port, string group)
        {
            try
            {
                var addr = IPAddress.Parse(host);
                using (var u = new UdpClient())
                {
                    u.Client.ReceiveTimeout = 1500;
                    u.Client.SendTimeout = 1500;
                    u.Connect(new IPEndPoint(addr, port));

                    var nonce = H.Rand(16);
                    var gb = Encoding.UTF8.GetBytes(string.IsNullOrEmpty(group) ? "probe" : group);
                    if (gb.Length > 200) { var t = new byte[200]; Array.Copy(gb, t, 200); gb = t; }
                    var hello = H.Concat(nonce, new byte[] { (byte)gb.Length }, gb);
                    var pkt = Pkt.Build(K.THello, new byte[6], new byte[6], 1, hello, 0);

                    var sw = Stopwatch.StartNew();
                    u.Send(pkt, pkt.Length);
                    IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    u.Receive(ref from);
                    sw.Stop();
                    return (int)sw.ElapsedMilliseconds;
                }
            }
            catch (Exception) { return -1; }
        }
    }
}
