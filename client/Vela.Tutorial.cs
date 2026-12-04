using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Vela
{
    // 内嵌的两份《从零开始》教程：
    //   anime  = 星图动画版，一步步点着做（主推给完全不懂的人）
    //   detail = 详细文字版，遇到问题按目录查
    // 主路径：释放到 %LOCALAPPDATA%\Vela，用系统浏览器打开；兜底：窗口内 WebBrowser。
    internal static class Tutorial
    {
        public const string Anime  = "anime";
        public const string Detail = "detail";
        public const string Movie  = "movie";

        static string ResOf(string which)
        {
            if (which == Anime)  return "Vela.Tutorial.anime.html";
            if (which == Movie)  return "Vela.Movie.html";
            return "Vela.Tutorial.detail.html";
        }
        static string FileOf(string which)
        {
            if (which == Anime)  return "from-zero-anime.html";
            if (which == Movie)  return "vela-movie.html";
            return "from-zero-detail.html";
        }

        public static string Extract(string which = Detail, string dir = null)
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
                    var path = Path.Combine(d, FileOf(which));
                    using (var s = asm.GetManifestResourceStream(ResOf(which)))
                    {
                        if (s == null) continue;
                        using (var f = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
                            s.CopyTo(f);
                    }
                    return path;
                }
                catch { }
            }
            return null;
        }

        public static bool Open(IWin32Window owner, string which = Detail)
        {
            var path = Extract(which);
            if (path == null) return false;
            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                return true;
            }
            catch { }

            try
            {
                var w = new Form
                {
                    Text = which == Anime ? "从零开始 · 动画版" : "从零开始 · 详细教程",
                    StartPosition = FormStartPosition.CenterParent,
                    Size = new Size(1100, 760),
                    MinimumSize = new Size(720, 480),
                    BackColor = Color.FromArgb(12, 16, 24)
                };
                try { w.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
                var wb = new WebBrowser { Dock = DockStyle.Fill, ScriptErrorsSuppressed = true, AllowNavigation = true };
                wb.Navigate(path);
                w.Controls.Add(wb);
                w.Show(owner as Form);
                return true;
            }
            catch { return false; }
        }
    }
}
