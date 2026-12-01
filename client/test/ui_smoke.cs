// ui_smoke.cs —— 构造主窗口，验证布局代码不会在运行时抛异常
// 编译：csc /nologo /target:exe /codepage:65001 /main:Vela.UiSmoke /out:ui_smoke.exe /reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll Vela.Brand.cs Vela.Core.cs Vela.Update.cs Vela.UI.cs test\ui_smoke.cs
using System;
using System.Windows.Forms;

namespace Vela
{
    public static class UiSmoke
    {
        [STAThread]
        public static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            try
            {
                Environment.SetEnvironmentVariable("VELA_NO_TRAY", "1");
            Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var f = new MainForm();
                f.CreateControl();
                Console.WriteLine("MainForm OK " + f.Width + "x" + f.Height + "  controls=" + f.Controls.Count);
                f.Dispose();
                Console.WriteLine("PASS");
                return 0;
            }
            catch (Exception e)
            {
                Console.WriteLine("FAIL: " + e);
                return 1;
            }
        }
    }
}
