using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;

namespace Vela
{
    // 用假成员行验证「组内成员」表的列宽与显示，便于截图核对
    internal static class PeekPeers
    {
        [STAThread]
        static void Main(string[] args)
        {
            Environment.SetEnvironmentVariable("VELA_NO_TRAY", "1");
            ClientPrefs.Set("theme", args.Length > 1 && args[1] == "light" ? "light" : "dark");
            T.Apply(args.Length > 1 && args[1] == "light");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string dir = args.Length > 0 ? args[0] : ".";
            var f = new MainForm();
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-2200, 60);
            f.Show();
            Application.DoEvents();
            System.Threading.Thread.Sleep(250);
            Application.DoEvents();
            typeof(MainForm).GetMethod("Navigate", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(f, new object[] { 1 });
            Application.DoEvents();

            var lv = (ListView)typeof(MainForm).GetField("_lvPeers", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(f);
            lv.Items.Clear();
            lv.Items.Add(new ListViewItem(new string[] { "30:fb:1a:2b:3c:4d", "192.168.4.3", "中转", "经服务器", "0%" }));
            lv.Items.Add(new ListViewItem(new string[] { "8c:de:52:11:aa:07", "192.168.4.5", "直连", "21 ms", "0%" }));

            var lbl = (Label)typeof(MainForm).GetField("_lblMyAddr", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(f);
            lbl.Text = "我的虚拟 IP 192.168.4.7    直连 1/2";

            Application.DoEvents();
            var bmp = new Bitmap(f.ClientSize.Width, f.ClientSize.Height);
            f.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
            string p = System.IO.Path.Combine(dir, "peek-peers.png");
            bmp.Save(p, ImageFormat.Png);
            bmp.Dispose();
            Console.WriteLine("saved " + p);
        }
    }
}
