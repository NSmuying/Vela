// nat_shot.cs —— 用一条示例结果渲染「诊断 → NAT 类型」视图，检查观感
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;
using System.IO;

namespace Vela
{
    public static class NatShot
    {
        [STAThread]
        public static int Main(string[] args)
        {
            string outFile = args.Length > 0 ? args[0] : "diag-nat.png";
            Environment.SetEnvironmentVariable("VELA_NO_TRAY", "1");
            ClientPrefs.Set("theme", "dark");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var f = new MainForm();
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-2200, 50);
            f.Show();
            for (int i = 0; i < 40; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }

            var nav = typeof(MainForm).GetMethod("Navigate", BindingFlags.NonPublic | BindingFlags.Instance);
            nav.Invoke(f, new object[] { 3 });
            for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }

            var r = new NatResult
            {
                Kind = "锥形（端口不保持）",
                PunchLevel = 1,
                Stable = true,
                PortPreserving = false,
                DestDependent = false,
                ElapsedMs = 1420,
                Advice = "映射稳定但端口被改写，打洞有一定概率。",
                Detail = "映射稳定性    ✓ 稳定（3 次一致）\n" +
                         "端口保持      ✗ 否（本地 51234 → 观测 61022）\n" +
                         "随目的地变化  ✗ 否\n" +
                         "过滤行为      — 需组内其他成员配合深度检测"
            };
            var hook = typeof(MainForm).GetMethod("TestShowNat");
            hook.Invoke(f, new object[] { r });
            for (int i = 0; i < 15; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }

            using (var bmp = new Bitmap(f.Width, f.Height))
            {
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(Path.GetFullPath(outFile), ImageFormat.Png);
            }
            Console.WriteLine("saved " + Path.GetFullPath(outFile));
            f.Close();
            return 0;
        }
    }
}
