// hover_shot.cs —— 模拟鼠标停在「驱动状态」卡上，截一张浮起效果的图
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Vela
{
    public static class HoverShot
    {
        [STAThread]
        public static int Main(string[] args)
        {
            string outPath = args.Length > 0 ? args[0] : "home-hover.png";
            Environment.SetEnvironmentVariable("VELA_NO_TRAY", "1");
            bool light = Array.IndexOf(args, "light") >= 0;
            ClientPrefs.Set("theme", light ? "light" : "dark");
            Application.EnableVisualStyles();
            if (light) T.Apply(true);
            Application.SetCompatibleTextRenderingDefault(false);

            var f = new MainForm();
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-2200, 50);
            f.Show();
            for (int i = 0; i < 40; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }

            var nav = typeof(MainForm).GetMethod("Navigate", BindingFlags.NonPublic | BindingFlags.Instance);
            nav.Invoke(f, new object[] { 0 });

            var cardField = typeof(MainForm).GetField("_cDrv", BindingFlags.NonPublic | BindingFlags.Instance);
            var card = cardField.GetValue(f) as Control;
            if (card == null) { Console.WriteLine("no _cDrv"); return 2; }

            var enter = typeof(Control).GetMethod("OnMouseEnter", BindingFlags.NonPublic | BindingFlags.Instance);
            enter.Invoke(card, new object[] { EventArgs.Empty });

            for (int i = 0; i < 40; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(16); }

            using (var bmp = new Bitmap(f.Width, f.Height))
            {
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(outPath, ImageFormat.Png);
                Console.WriteLine("saved " + outPath);
            }
            f.Close();
            return 0;
        }
    }
}
