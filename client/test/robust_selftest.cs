using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Vela;

namespace Vela
{
    /// <summary>稳健性自测：边界长度、序号回绕、计数器与 ETA 收敛、版本库增删。</summary>
    static class RobustSelfTest
    {
        static int pass, fail;

        static void Check(string name, bool ok, string detail)
        {
            if (ok) { pass++; Console.WriteLine("[PASS] " + name); }
            else { fail++; Console.WriteLine("[FAIL] " + name + "  -> " + detail); }
        }

        static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("=== Vela 稳健性自测 ===");

            // 1. 报文解析：长度越界、过短、magic 错、垃圾数据
            byte[] buf = new byte[64];
            Buffer.BlockCopy(K.Magic, 0, buf, 0, 4);
            buf[4] = K.Proto; buf[5] = K.THello;
            H.PutU16(buf, 32, 0xFFFF);                     // 声称的负载远超实际
            var p = Pkt.Parse(buf, 64);
            Check("超长负载被裁剪而不是越界", p != null && p.Payload.Length == 64 - K.HdrLen,
                  p == null ? "parse=null" : ("plen=" + p.Payload.Length));

            Check("长度小于头部返回 null", Pkt.Parse(buf, 10) == null, "应返回 null");
            Check("null 缓冲不崩", Pkt.Parse(null, 0) == null, "应返回 null");
            byte[] junk = new byte[40];
            for (int i = 0; i < junk.Length; i++) junk[i] = (byte)(i * 37 + 11);
            Check("随机垃圾包不崩", Pkt.Parse(junk, junk.Length) == null, "应返回 null");

            // 2. 组包：负载过大时显式报错，而不是静默截断长度
            bool threw = false;
            try { Pkt.Build(K.TData, new byte[6], new byte[6], 1, new byte[70000], 0); }
            catch (ArgumentException) { threw = true; }
            Check("负载超过 65535 抛异常", threw, "应当抛 ArgumentException");

            // 3. 重放窗口：正常、重复、太旧、序号回绕
            var w = new Window();
            Check("首次接受", w.Accept(100), "应 true");
            Check("重复丢弃", !w.Accept(100), "应 false");
            Check("乱序接受", w.Accept(98), "应 true");
            Check("太旧丢弃", !w.Accept(10), "应 false");
            bool ok = true;
            for (uint s = 0xFFFFFFF0; s < 0xFFFFFFF8; s++) ok &= w.Accept(s);
            Check("接近回绕仍接受", ok, "应全部 true");
            Check("回绕后接受", w.Accept(5), "回绕必须被识别并重置窗口");
            Check("回绕后重复丢弃", !w.Accept(5), "应 false");

            // 4. ETA / 计数收敛（除零、负数、超大）
            Check("ETA 除零", TransferHub.EtaSeconds(1000, 0) == 0, "速度 0 应返回 0");
            Check("ETA 负数", TransferHub.EtaSeconds(-5, 10) == 0, "剩余为负应返回 0");
            Check("ETA 封顶", TransferHub.EtaSeconds(long.MaxValue, 1) == 86400, "应封顶 86400");
            Check("ETA 正常", TransferHub.EtaSeconds(1000, 100) == 10, "应为 10");

            // 5. 版本号比较
            Check("版本比较 1.0.1 > 1.0.0", Updater.Compare("1.0.1", "1.0.0") > 0, "应 > 0");
            Check("版本比较相等", Updater.Compare("1.0.0", "1.0.0") == 0, "应 = 0");
            Check("版本比较前缀", Updater.Compare("1.0", "1.0.0") == 0, "缺省位按 0 处理");
            Check("版本比较非数字", Updater.Compare("1.0.beta", "1.0.0") == 0, "非数字按 0");

            // 6. 版本留存：导入、列表、清理、缺失版本报错
            string tmpRoot = Path.Combine(Path.GetTempPath(), "vela-verstore-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tmpRoot);
            string fake = Path.Combine(tmpRoot, "Vela-fake.exe");
            File.WriteAllBytes(fake, new byte[] { 0x4D, 0x5A, 1, 2, 3, 4 });

            List<VersionEntry> before = VersionStore.List();
            string err;
            var e1 = VersionStore.Import(fake, "9.9.1", "测试", out err);
            var e2 = VersionStore.Import(fake, "9.9.2", "测试", out err);
            var e3 = VersionStore.Import(fake, "9.9.3", "测试", out err);
            var e4 = VersionStore.Import(fake, "9.9.4", "测试", out err);
            Check("版本导入成功", e1 != null && e4 != null && e1.Size > 0, err ?? "e1/e4 为空");
            Check("导入去重", VersionStore.Import(fake, "9.9.1", "测试", out err) != null, "重复导入应返回已有条目");
            List<VersionEntry> list = VersionStore.List();
            bool hasNewest = true;
            foreach (var v in new string[] { "9.9.2", "9.9.3", "9.9.4" })
                hasNewest &= list.Exists(delegate (VersionEntry x) { return x.Version == v; });
            Check("最近三个版本都在库里", hasNewest, "缺少条目");
            Check("最旧的被自动清理", !list.Exists(delegate (VersionEntry x) { return x.Version == "9.9.1"; }),
                  "9.9.1 应被 Prune 掉（只保留最近 " + VersionStore.Keep + " 个）");
            Check("保留上限生效", list.FindAll(delegate (VersionEntry x) { return x.Version.StartsWith("9.9."); }).Count <= VersionStore.Keep + 1,
                  "9.9.x 条目数 " + list.FindAll(delegate (VersionEntry x) { return x.Version.StartsWith("9.9."); }).Count);
            Check("不存在版本回退报错", !VersionStore.Activate("0.0.0-nope", out err) && err != null, "应失败并给出原因");

            // 清理测试条目
            foreach (var v in list)
                if (v.Version.StartsWith("9.9."))
                {
                    try { Directory.Delete(Path.GetDirectoryName(v.ExePath), true); } catch (Exception) { }
                }
            // 重建索引（把测试条目去掉）
            var keep = new List<VersionEntry>();
            foreach (var v in VersionStore.List()) if (!v.Version.StartsWith("9.9.")) keep.Add(v);
            try
            {
                var idx = Path.Combine(Paths.VersionsDir(), "index.txt");
                var sb = new StringBuilder();
                foreach (var v in keep)
                    sb.Append(v.Version).Append('|').Append(v.Sha256).Append('|').Append(v.Size)
                      .Append('|').Append(v.InstalledAt).Append('|').Append(v.Source).Append("\r\n");
                File.WriteAllText(idx, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception) { }
            try { Directory.Delete(tmpRoot, true); } catch (Exception) { }

            // 7. 偏好读写（“本版本不再提醒”）
            ClientPrefs.Set("skipupdate", "9.9.9");
            Check("偏好写后读", ClientPrefs.IsSkipped("9.9.9"), "应命中");
            Check("偏好不同版本不命中", !ClientPrefs.IsSkipped("9.9.8"), "不应命中");
            ClientPrefs.Unskip();
            Check("偏好可清除", !ClientPrefs.IsSkipped("9.9.9"), "应已清除");
            // ---- 更新镜像地址推导 ----
            string oldMirror = ClientPrefs.Get("mirror", "");
            ClientPrefs.Set("mirror", "");
            Check("无镜像时检查更新用官方地址",
                  Vela.Updater.Mirrorize("https://github.com/a/b") == "https://github.com/a/b",
                  "期望原样返回");
            ClientPrefs.Set("mirror", "http://m:8080/");
            Check("配置镜像后前置镜像前缀",
                  Vela.Updater.Mirrorize("https://github.com/a/b") == "http://m:8080/https://github.com/a/b",
                  "期望前缀 + 原地址");
            Check("已是镜像地址不重复拼接",
                  Vela.Updater.Mirrorize("http://m:8080/dl/v1.2.2/Vela.exe") == "http://m:8080/dl/v1.2.2/Vela.exe",
                  "期望不拼接");
            Check("非 http 地址不改写", Vela.Updater.Mirrorize("ftp://x/y") == "ftp://x/y", "期望原样返回");
            ClientPrefs.Set("mirror", oldMirror);

            var api = Vela.Updater.ParseApiLatest("{\"tag_name\":\"v1.2.5\",\"name\":\"v1.2.5\"}");
            Check("API 最新版解析出版本号", api != null && api.Version == "1.2.5", api == null ? "null" : api.Version);
            Check("API 最新版推导下载地址", api != null && api.Url.EndsWith("/releases/download/v1.2.5/Vela.exe"),
                api == null ? "null" : api.Url);
            Check("API 空响应返回 null", Vela.Updater.ParseApiLatest("") == null, "应为 null");


            Console.WriteLine();
            Console.WriteLine("结果: " + pass + " 通过 / " + fail + " 失败");
            return fail == 0 ? 0 : 1;
        }
    }
}
