// mirror_shot.cs —— 截「更新源」窗口（深/浅两种主题）
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Vela
{
    public static class MirrorShot
    {
        [STAThread]
        public static int Main(string[] args)
        {
            string outPath = args.Length > 0 ? args[0] : "dialog-mirror.png";
            bool light = Array.IndexOf(args, "light") >= 0;
            Environment.SetEnvironmentVariable("VELA_NO_TRAY", "1");
            ClientPrefs.Set("theme", light ? "light" : "dark");
            Application.EnableVisualStyles();
            if (light) T.Apply(true);
            Application.SetCompatibleTextRenderingDefault(false);

            using (var f = new MirrorForm())
            {
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(-2200, 50);
                f.Show();
                for (int i = 0; i < 30; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }

                using (var bmp = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                    bmp.Save(outPath, ImageFormat.Png);
                    Console.WriteLine("saved " + outPath);
                }
                f.Close();
            }
            return 0;
        }
    }
}
