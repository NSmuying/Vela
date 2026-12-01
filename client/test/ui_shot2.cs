using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using Vela;

namespace Vela
{
    static class UiShot2
    {
        static void Shoot(Form f, string path)
        {
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-2400, 60);
            f.Show();
            Application.DoEvents();
            System.Threading.Thread.Sleep(320);
            Application.DoEvents();
            using (var bmp = new Bitmap(f.Width, f.Height))
            {
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(path, ImageFormat.Png);
            }
            Console.WriteLine("saved " + path);
            f.Close();
        }

        static int Main(string[] args)
        {
            string dir = args.Length > 0 ? args[0] : ".";
            for (int k = 1; k < args.Length; k++)
                if (args[k] == "light") { ClientPrefs.Set("theme", "light"); T.Apply(true); }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var info = new UpdateInfo();
            info.Version = "1.0.1";
            info.Notes = "新增：\r\n" +
                         "· 更新提示弹窗，可选择“立即更新 / 稍后提醒 / 暂不更新”\r\n" +
                         "· 勾选“本版本不再提醒”后，该版本不再弹窗\r\n" +
                         "· 历史版本自动留存，可一键回退\r\n" +
                         "修复：\r\n" +
                         "· 长时间运行后序号回绕可能导致链路中断\r\n" +
                         "· 下载更新时可能长时间无响应";
            Shoot(new UpdateForm(info, false), Path.Combine(dir, "dialog-update.png"));
            Shoot(new VersionsForm(), Path.Combine(dir, "dialog-versions.png"));
            Shoot(new CloseDialog(), Path.Combine(dir, "dialog-close.png"));
            Shoot(new ServersDialog("47.108.224.61:9528", "Rolinn"), Path.Combine(dir, "dialog-servers.png"));
            return 0;
        }
    }
}
