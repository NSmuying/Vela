using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace Vela
{
    // 验证窗口四边与四角的吸附判定：HitTestScreen 必须返回正确的 HT 代码
    static class HitTest
    {
        static int _fail;
        static void Check(string name, int got, int want)
        {
            bool ok = got == want;
            if (!ok) _fail++;
            Console.WriteLine("{0} {1}  got={2} want={3}", ok ? "[ OK ]" : "[FAIL]", name, got, want);
        }

        [STAThread]
        static int Main()
        {
            Environment.SetEnvironmentVariable("VELA_NO_TRAY", "1");
            Application.EnableVisualStyles();
            ClientPrefs.Set("theme", "dark");

            using (var f = new MainForm())
            {
                f.StartPosition = FormStartPosition.Manual;
                f.Bounds = new Rectangle(200, 120, 900, 588);
                f.Show();
                Application.DoEvents();

                var mi = typeof(MainForm).GetMethod("HitTestScreen",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (mi == null) { Console.WriteLine("[FAIL] 找不到 HitTestScreen"); return 1; }

                Func<int, int, int> hit = delegate (int x, int y)
                {
                    object r = mi.Invoke(f, new object[] { new Point(x, y) });
                    return r == null ? -1 : (int)r;
                };

                int L = 200, T = 120, R = 200 + f.Width - 1, B = 120 + f.Height - 1;
                int cx = (L + R) / 2, cy = (T + B) / 2;

                Check("中心不吸附", hit(cx, cy), 0);
                Check("左边", hit(L + 2, cy), 10);
                Check("右边", hit(R - 2, cy), 11);
                Check("上边", hit(cx, T + 2), 12);
                Check("下边", hit(cx, B - 2), 15);
                Check("左上角", hit(L + 2, T + 2), 13);
                Check("右上角", hit(R - 2, T + 2), 14);
                Check("左下角", hit(L + 2, B - 2), 16);
                Check("右下角", hit(R - 2, B - 2), 17);
                Check("远离窗口", hit(L - 40, cy), 0);
            }

            Console.WriteLine();
            Console.WriteLine(_fail == 0 ? "RESULT: PASS" : "RESULT: FAIL " + _fail);
            return _fail == 0 ? 0 : 1;
        }
    }
}
