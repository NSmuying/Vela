using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Vela
{
    // 内嵌的《从零开始：搭好 Vela》教程。
    // 主路径：释放到 %LOCALAPPDATA%\Vela\from-zero.html，用系统默认浏览器打开；
    // 兜底：浏览器起不来时用 WebBrowser 在窗口内打开（IE 内核，样式会退化但不影响阅读）。
    internal static class Tutorial
    {
        const string Res = "Vela.Tutorial.html";

        // dir 为 null 时依次尝试：%LOCALAPPDATA%\Vela → %TEMP%\Vela（后者用于配置目录不可写的环境）
        public static string Extract(string dir = null)
        {
            var asm = Assembly.GetExecutingAssembly();
            var candidates = dir != null
                ? new[] { dir }
                : new[]
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vela"),
                    Path.Combine(Path.GetTempPath(), "Vela")
                };

            foreach (var d in candidates)
            {
                try
                {
                    Directory.CreateDirectory(d);
                    var path = Path.Combine(d, "from-zero.html");
                    using (var s = asm.GetManifestResourceStream(Res))
                    {
                        if (s == null) return null;
                        using (var f = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
                            s.CopyTo(f);
                    }
                    return path;
                }
                catch { }
            }
            return null;
        }

        public static bool Open(IWin32Window owner)
        {
            var path = Extract();
            if (path == null) return false;

            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                return true;
            }
            catch { }

            try
            {
                var f = new Form
                {
                    Text = "从零开始 · Vela",
                    Width = 1120,
                    Height = 820,
                    StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen,
                    BackColor = T.Bg,
                    Icon = T.AppIcon()
                };
                var wb = new WebBrowser { Dock = DockStyle.Fill, ScriptErrorsSuppressed = true };
                try { wb.Url = new Uri(path); } catch { }
                f.Controls.Add(wb);
                if (owner != null) f.ShowDialog(owner); else f.ShowDialog();
                return true;
            }
            catch { return false; }
        }
    }
}
