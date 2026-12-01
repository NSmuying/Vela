// ui_shot.cs —— 把五个页面各渲染成 PNG，用来检查界面观感（同时可作为 README 截图）
// 编译：csc /nologo /target:exe /codepage:65001 /main:Vela.UiShot /out:ui_shot.exe /reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll Vela.Brand.cs Vela.Core.cs Vela.Update.cs Vela.Transfer.cs Vela.UI.cs test\ui_shot.cs
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Vela
{
    public static class UiShot
    {

        static void Dump(Control c, int depth)
        {
            Console.WriteLine(new string(' ', depth * 2) + c.GetType().Name + "  bounds=" + c.Bounds +
                              "  client=" + c.ClientSize);
            foreach (Control ch in c.Controls) Dump(ch, depth + 1);
        }

        [STAThread]
        public static int Main(string[] args)
        {
            string outDir = args.Length > 0 ? args[0] : "shots";
            Directory.CreateDirectory(outDir);
            Environment.SetEnvironmentVariable("VELA_NO_TRAY", "1");
            bool themeSet = false;
            for (int k = 1; k < args.Length; k++)
            {
                if (args[k] == "light") { ClientPrefs.Set("theme", "light"); themeSet = true; }
                if (args[k] == "dark") { ClientPrefs.Set("theme", "dark"); themeSet = true; }
            }
            if (!themeSet) ClientPrefs.Set("theme", "dark");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var f = new MainForm();
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-2200, 50);
            f.Show();
            for (int i = 0; i < 40; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }

            if (args.Length > 2 && args[1] != "dump")
            {
                f.ClientSize = new Size(int.Parse(args[1]), int.Parse(args[2]));
                for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                Console.WriteLine("resized to " + f.ClientSize);
            }

            if (args.Length > 1 && args[1] == "dump")
            {
                Dump(f, 0);
                f.Close();
                return 0;
            }

            string[] names = { "home", "connect", "transfer", "diag", "log", "help", "about" };
            var nav = typeof(MainForm).GetMethod("Navigate", BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < names.Length; i++)
            {
                nav.Invoke(f, new object[] { i });
                for (int k = 0; k < 20; k++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                using (var bmp = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                    string p = Path.Combine(outDir, names[i] + ".png");
                    bmp.Save(p, ImageFormat.Png);
                    Console.WriteLine("saved " + p);
                }
            }
            f.Close();
            return 0;
        }
    }
}
