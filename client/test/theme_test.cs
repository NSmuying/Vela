using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Vela;

namespace Vela
{
    static class ThemeTest
    {
        static int _fail;

        static void Check(string name, bool ok, string detail)
        {
            Console.WriteLine((ok ? "[ OK ] " : "[FAIL] ") + name + (detail != null ? "  " + detail : ""));
            if (!ok) _fail++;
        }

        [STAThread]
        static int Main(string[] args)
        {
            Environment.SetEnvironmentVariable("VELA_NO_TRAY", "1");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var m = typeof(MainForm);
            var mi = m.GetMethod("ApplyTheme", BindingFlags.NonPublic | BindingFlags.Instance);
            Check("找到 ApplyTheme", mi != null, null);

            ClientPrefs.Set("theme", "dark");
            var f = new MainForm();
            f.CreateControl();
            f.Show();
            Application.DoEvents();

            Check("默认深色", !T.Light, "Bg=" + T.Bg.R + "," + T.Bg.G + "," + T.Bg.B);

            bool okLight = true;
            try { mi.Invoke(f, new object[] { true }); }
            catch (Exception ex) { okLight = false; Console.WriteLine("   " + ex.InnerException); }
            Application.DoEvents();
            Check("切到浅色不抛异常", okLight, null);
            Check("浅色生效", T.Light, "Bg=" + T.Bg.R + "," + T.Bg.G + "," + T.Bg.B);
            Check("窗体背景同步", f.BackColor == T.Bg, null);

            var tb = (TextBox)f.GetType().GetField("_tbServer", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(f);
            Check("控件已重建", tb != null, null);

            bool okDark = true;
            try { mi.Invoke(f, new object[] { false }); }
            catch (Exception ex) { okDark = false; Console.WriteLine("   " + ex.InnerException); }
            Application.DoEvents();
            Check("切回深色不抛异常", okDark, null);
            Check("深色生效", !T.Light, "Bg=" + T.Bg.R + "," + T.Bg.G + "," + T.Bg.B);

            try { f.Close(); } catch (Exception) { }
            Console.WriteLine(_fail == 0 ? "RESULT: PASS" : "RESULT: FAIL " + _fail);
            return _fail;
        }
    }
}
