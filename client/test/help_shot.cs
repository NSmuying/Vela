using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;

namespace Vela
{
    internal static class HelpShot
    {
        [STAThread]
        static void Main(string[] args)
        {
            Environment.SetEnvironmentVariable("VELA_NO_TRAY", "1");
            Environment.SetEnvironmentVariable("VELA_HUB_OFF", "1");
            ClientPrefs.Set("theme", "dark");
            Application.EnableVisualStyles();

            string dir = args.Length > 0 ? args[0] : ".";
            int w = args.Length > 2 ? int.Parse(args[1]) : 900;
            int h = args.Length > 2 ? int.Parse(args[2]) : 588;

            using (var f = new MainForm())
            {
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(-2400, 40);
                f.ClientSize = new Size(w, h);
                f.Show();
                Application.DoEvents();

                typeof(MainForm).GetMethod("Navigate", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(f, new object[] { 5 });
                Application.DoEvents();

                var fld = typeof(MainForm).GetField("_help", BindingFlags.NonPublic | BindingFlags.Instance);
                var help = (HelpView)fld.GetValue(f);
                var flow = help.Flow;

                int[] offsets = { 0, 700, 1500, 2400, 3300 };
                for (int i = 0; i < offsets.Length; i++)
                {
                    flow.AutoScrollPosition = new Point(0, offsets[i]);
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(120);
                    Application.DoEvents();

                    var bmp = new Bitmap(f.ClientSize.Width, f.ClientSize.Height);
                    f.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    string path = System.IO.Path.Combine(dir, "help-scroll-" + i + ".png");
                    bmp.Save(path, ImageFormat.Png);
                    bmp.Dispose();
                    Console.WriteLine("saved " + path);
                }

                // 展开第一个问答，验证展开态排版
                foreach (Control c in flow.Controls)
                {
                    var faq = c as WFaq;
                    if (faq == null || !faq.Visible) continue;
                    typeof(WFaq).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(faq, new object[] { EventArgs.Empty });
                    Application.DoEvents();
                    flow.ScrollControlIntoView(faq);
                    System.Threading.Thread.Sleep(150);
                    Application.DoEvents();

                    var bmp2 = new Bitmap(f.ClientSize.Width, f.ClientSize.Height);
                    f.DrawToBitmap(bmp2, new Rectangle(0, 0, bmp2.Width, bmp2.Height));
                    string p2 = System.IO.Path.Combine(dir, "help-faq-open.png");
                    bmp2.Save(p2, ImageFormat.Png);
                    bmp2.Dispose();
                    Console.WriteLine("saved " + p2);
                    break;
                }
            }
        }
    }
}
