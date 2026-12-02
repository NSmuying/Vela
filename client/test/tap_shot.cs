using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Vela
{
    // 仅用于截图核对「选择虚拟网卡」弹窗
    internal static class TapShot
    {
        [STAThread]
        static void Main(string[] args)
        {
            Environment.SetEnvironmentVariable("VELA_NO_TRAY", "1");
            bool light = args.Length > 1 && args[1] == "light";
            if (light) T.Apply(true);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string dir = args.Length > 0 ? args[0] : ".";
            var dlg = new TapPickerDialog("");
            dlg.StartPosition = FormStartPosition.Manual;
            dlg.Location = new Point(-2400, 60);
            dlg.Show();
            Application.DoEvents();
            System.Threading.Thread.Sleep(200);
            Application.DoEvents();

            var bmp = new Bitmap(dlg.ClientSize.Width, dlg.ClientSize.Height);
            dlg.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
            string p = System.IO.Path.Combine(dir, "dialog-tap.png");
            bmp.Save(p, ImageFormat.Png);
            bmp.Dispose();
            Console.WriteLine("saved " + p);
        }
    }
}
