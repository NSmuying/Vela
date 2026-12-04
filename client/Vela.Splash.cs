using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Vela
{
    /// <summary>
    /// 开屏窗：无边框、固定 900×588，整幅由 GDI+ 自绘。
    /// 由 Program.Main 在主窗构造完成之后调用，播完即关，再显示主窗。
    /// </summary>
    sealed class SplashForm : Form
    {
        readonly SplashScene _scene;
        readonly Font _word, _tag, _meta;
        readonly Timer _timer;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        readonly Stopwatch _fade = new Stopwatch();
        readonly int _totalMs;
        readonly int _holdMs;
        bool _leaving;
        int _fadeMs = 170;
        Bitmap _frame;
        double _alpha = 1.0;

        const int WS_EX_LAYERED = 0x00080000;
        const int WS_EX_TOOLWINDOW = 0x00000080;
        const int ULW_ALPHA = 2;
        const byte AC_SRC_OVER = 0;
        const byte AC_SRC_ALPHA = 1;

        public static bool LastUpdateOk = true;
        public static int LastUpdateError;

        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        struct SIZE { public int CX, CY; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst,
            ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc,
            int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);

        public SplashForm(bool full)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(900, 588);
            BackColor = Color.Black;
            KeyPreview = true;
            Text = "Vela";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint, true);

            _totalMs = full ? 2200 : 1200;
            _holdMs = full ? 2000 : 1200;
            _word = T.HupoFont(88f);
            _tag = new Font("Microsoft YaHei UI", 12f);
            _meta = new Font("Microsoft YaHei UI", 9f);
            _scene = new SplashScene(FxPalette.Create(T.Light), _word, _tag, _meta);

            _timer = new Timer { Interval = 15 };
            _timer.Tick += Timer_Tick;
            KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Skip();
            };
            MouseClick += delegate { Skip(); };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // 分层窗由 Render() 用 UpdateLayeredWindow 直接贴位图，不参与普通 WM_PAINT。
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            // 同上；普通绘制留空，避免先闪一层底色。
        }

        void Render()
        {
            if (!IsHandleCreated || IsDisposed) return;
            int w = ClientSize.Width, h = ClientSize.Height;
            if (w <= 2 || h <= 2) return;

            try
            {
                if (_frame == null || _frame.Width != w || _frame.Height != h)
                {
                    if (_frame != null) _frame.Dispose();
                    _frame = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                }
                using (var g = Graphics.FromImage(_frame))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    _scene.Draw(g, new Rectangle(0, 0, w, h), DisplayMs(), _totalMs, true);
                }

                IntPtr screenDc = GetDC(IntPtr.Zero);
                IntPtr memDc = CreateCompatibleDC(screenDc);
                IntPtr hBitmap = IntPtr.Zero;
                IntPtr old = IntPtr.Zero;
                try
                {
                    hBitmap = _frame.GetHbitmap(Color.FromArgb(0));
                    old = SelectObject(memDc, hBitmap);
                    POINT dst = new POINT();
                    Point screen = PointToScreen(Point.Empty);
                    dst.X = screen.X; dst.Y = screen.Y;
                    SIZE size = new SIZE { CX = w, CY = h };
                    POINT src = new POINT { X = 0, Y = 0 };
                    BLENDFUNCTION blend = new BLENDFUNCTION
                    {
                        BlendOp = AC_SRC_OVER,
                        BlendFlags = 0,
                        SourceConstantAlpha = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(255 * _alpha))),
                        AlphaFormat = AC_SRC_ALPHA
                    };
                    LastUpdateOk = UpdateLayeredWindow(Handle, screenDc, ref dst, ref size,
                        memDc, ref src, 0, ref blend, ULW_ALPHA);
                    LastUpdateError = LastUpdateOk ? 0 : Marshal.GetLastWin32Error();
                }
                finally
                {
                    if (old != IntPtr.Zero) SelectObject(memDc, old);
                    if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
                    if (memDc != IntPtr.Zero) DeleteDC(memDc);
                    if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
                }
            }
            catch (Exception)
            {
                LastUpdateOk = false;
                LastUpdateError = -1;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _clock.Restart();
            Render();
            _timer.Start();
        }

        double DisplayMs()
        {
            // 动画结束在 80% 处；冻结在完成帧 2 秒，再播放最后 20% 的淡出。
            double holdAt = _totalMs * 0.80;
            double ms = _clock.Elapsed.TotalMilliseconds;
            if (ms < holdAt) return ms;
            if (ms < holdAt + _holdMs) return holdAt;
            return Math.Min(_totalMs, holdAt + (ms - holdAt - _holdMs));
        }

        void Timer_Tick(object sender, EventArgs e)
        {
            if (_leaving)
            {
                double t = _fadeMs <= 0 ? 1.0 : Math.Min(1.0, _fade.Elapsed.TotalMilliseconds / _fadeMs);
                _alpha = 1.0 - t;
                Render();
                if (t >= 1.0)
                {
                    _timer.Stop();
                    Close();
                }
                return;
            }

            Render();
            if (_clock.Elapsed.TotalMilliseconds >= _totalMs + _holdMs) Skip();
        }

        public void Skip()
        {
            if (_leaving) return;
            _leaving = true;
            _fadeMs = 120;
            _fade.Restart();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _timer.Stop();
            _timer.Dispose();
            _scene.Dispose();
            _word.Dispose();
            _tag.Dispose();
            _meta.Dispose();
            if (_frame != null) { _frame.Dispose(); _frame = null; }
            base.OnFormClosed(e);
        }
    }

    static class SplashFlow
    {
        public static bool HasFlag(string[] args, string flag)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>
        /// 冷启动播开屏：新版本第一次给完整版，之后给 1.2s 短版；--no-splash 可跳过。
        /// 主窗先构造（隐藏），开屏播完再显示，避免先闪主界面。
        /// </summary>
        public static void Run(MainForm main, bool noSplash)
        {
            bool full = ClientPrefs.Get("splashVersion", "") != Brand.Version;
            if (!noSplash)
            {
                try
                {
                    using (var splash = new SplashForm(full))
                    {
                        // 用模态循环播开屏；播完再进主消息循环，避免连续两次 Application.Run。
                        splash.ShowDialog();
                    }
                }
                catch (Exception)
                {
                    // 开屏只是锦上添花，任何异常都不能拦住主程序
                }
            }
            try { ClientPrefs.Set("splashVersion", Brand.Version); }
            catch (Exception) { }

            main.Show();
            Application.Run(main);
        }
    }
}
