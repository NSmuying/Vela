using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Vela
{
    static class DropTest
    {
        static int _fail;
        static void Check(string name, bool ok, string detail = "")
        {
            Console.WriteLine((ok ? "  [OK]   " : "  [FAIL] ") + name + (detail == "" ? "" : "  —— " + detail));
            if (!ok) _fail++;
        }

        [STAThread]
        static int Main()
        {
            Application.EnableVisualStyles();
            Console.WriteLine("== 拖放接收链路 ==");

            Form f = null;
            try
            {
                f = new MainForm();
                f.Show();
                Application.DoEvents();
            }
            catch (Exception e) { Console.WriteLine("  窗体构造失败: " + e.Message); return 1; }

            var t = f.GetType();
            var zone = (Control)t.GetField("_dropZone", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(f);
            Check("拖放区存在", zone != null);
            Check("拖放区允许拖放", zone != null && zone.AllowDrop);

            var hook = t.GetField("_dropHook", BindingFlags.NonPublic | BindingFlags.Instance);
            object hv = hook == null ? null : hook.GetValue(f);
            Check("拖放区已挂 WM_DROPFILES 钩子（提权时用这条路）", hv != null);

            Console.WriteLine(_fail == 0 ? "RESULT: PASS" : "RESULT: FAIL (" + _fail + ")");
            return _fail == 0 ? 0 : 1;
        }
    }
}
