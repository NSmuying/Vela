using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Vela
{
    // 真实窗口截图（PrintWindow），能拍到原生 ListView / 表头；DrawToBitmap 拍不到
    static class LiveShot
    {
        [DllImport("user32.dll")]
        static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

        static Control FindLv(Control root)
        {
            foreach (Control c in root.Controls)
            {
                if (c is ListView) return c;
                var r = FindLv(c);
                if (r != null) return r;
            }
            return null;
        }

        [STAThread]
        static int Main(string[] args)
        {
            string outPath = args.Length > 0 ? args[0] : @"D:\agentplay\p2p\Vela\docs\screenshots\live-connect.png";
            bool light = Array.IndexOf(args, "light") >= 0;
            ClientPrefs.Set("theme", light ? "light" : "dark");
            Application.EnableVisualStyles();
            if (light) T.Apply(true);

            var f = new MainForm();
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(0, 0);
            f.Show();
            Application.DoEvents();
            System.Threading.Thread.Sleep(400);

            var nav = typeof(MainForm).GetMethod("Navigate", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            if (nav != null) nav.Invoke(f, new object[] { 1 });
            Application.DoEvents();
            System.Threading.Thread.Sleep(400);

            using (var bmp = new Bitmap(f.Width, f.Height))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    PrintWindow(f.Handle, hdc, 2);   // PW_RENDERFULLCONTENT
                    g.ReleaseHdc(hdc);
                }
                bmp.Save(outPath, ImageFormat.Png);
            }
            Console.WriteLine("saved " + outPath);
            var lv = FindLv(f) as ListView;
            if (lv != null)
            {
                Console.WriteLine("LV parent=" + lv.Parent.GetType().Name + "@" + lv.Parent.Bounds +
                                  " bounds=" + lv.Bounds + " vis=" + lv.Visible +
                                  " handle=" + lv.IsHandleCreated + " items=" + lv.Items.Count +
                                  " hdr=" + lv.HeaderStyle + " font=" + lv.Font.Size);
                Console.WriteLine("   card vis=" + lv.Parent.Visible + " cardH=" + lv.Parent.Height);
            }
            else Console.WriteLine("LV not found");
            f.Close();
            return 0;
        }
    }
}
