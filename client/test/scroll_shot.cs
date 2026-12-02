using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Vela
{
    // 验证：把「成员」列拉宽后，横向滚动条能带动表头一起移动
    static class ScrollShot
    {
        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [STAThread]
        static int Main(string[] args)
        {
            string dir = args.Length > 0 ? args[0] : @"D:\agentplay\p2p\Vela\docs\screenshots";
            ClientPrefs.Set("theme", "light");
            Application.EnableVisualStyles();
            T.Apply(true);

            var f = new MainForm();
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(0, 0);
            f.Show();
            Application.DoEvents();
            System.Threading.Thread.Sleep(300);

            var lv = Find(f, typeof(ListView)) as ListView;
            if (lv == null) { Console.WriteLine("NO LISTVIEW"); return 1; }
            for (Control c = lv; c != null; c = c.Parent) c.Visible = true;   // 直接露出连接页
            Application.DoEvents();

            lv.Columns[0].Width = 620;     // 把第一列拉得很宽，制造横向溢出
            Application.DoEvents();

            using (var bmp = new Bitmap(f.Width, f.Height))
            {
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(System.IO.Path.Combine(dir, "scroll-0.png"), ImageFormat.Png);
            }

            SendMessage(lv.Handle, 0x1010 /*LVM_SCROLL*/, (IntPtr)260, IntPtr.Zero);   // 横向滚 260px
            Application.DoEvents();
            System.Threading.Thread.Sleep(200);

            using (var bmp = new Bitmap(f.Width, f.Height))
            {
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(System.IO.Path.Combine(dir, "scroll-1.png"), ImageFormat.Png);
            }

            Console.WriteLine("saved scroll-0 / scroll-1");
            f.Close();
            return 0;
        }

        static Control Find(Control root, Type t)
        {
            foreach (Control c in root.Controls)
            {
                if (t.IsInstanceOfType(c)) return c;
                var r = Find(c, t);
                if (r != null) return r;
            }
            return null;
        }
    }
}
