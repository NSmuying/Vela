using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Vela
{
    // ---------------------------------------------------------------- 银河背景
    static class GalaxyArt
    {
        static readonly Dictionary<string, Bitmap> Cache = new Dictionary<string, Bitmap>();
        static readonly Color[] Nebula =
        {
            Color.FromArgb(143,184,255), Color.FromArgb(127,224,240), Color.FromArgb(224,143,174),
            Color.FromArgb(143,184,255), Color.FromArgb(127,224,240), Color.FromArgb(169,156,255),
            Color.FromArgb(224,143,174)
        };
        static readonly Color[] NebulaLight =
        {
            Color.FromArgb(79,127,224), Color.FromArgb(41,153,180), Color.FromArgb(215,124,156),
            Color.FromArgb(79,127,224), Color.FromArgb(41,153,180), Color.FromArgb(124,107,214),
            Color.FromArgb(215,124,156)
        };
        // 每页的星座水印：不是导航动画，只是背景里的淡星图，七个页面各不相同
        static readonly int[][] Marks =
        {
            new[]{ 12,18, 26,12, 38,20, 52,10, 60,24, 48,30, 36,26, 24,32 },
            new[]{ 10,26, 20,16, 30,22, 42,12, 50,20, 44,32, 30,34, 18,30 },
            new[]{ 14,30, 22,18, 34,24, 46,14, 58,18, 50,30, 34,36 },
            new[]{ 12,12, 28,22, 44,12, 58,26, 44,34, 28,30, 20,38 },
            new[]{ 8,22, 20,10, 32,18, 44,8, 58,16, 50,28, 34,32, 20,34 },
            new[]{ 14,10, 28,22, 44,10, 30,28, 26,38, 42,32, 56,22 },
            new[]{ 10,28, 22,16, 34,24, 46,12, 58,22, 46,34, 32,30, 18,36 }
        };

        public static Color PageColor(int page)
        {
            switch (page)
            {
                case 1: return T.Cyan;
                case 2: return T.Pink;
                case 3: return T.Accent;
                case 4: return T.Cyan;
                case 5: return T.Violet;
                case 6: return T.Pink;
                default: return T.Accent;
            }
        }

        public static Bitmap Page(int w, int h, int page, bool light)
        {
            if (w < 4 || h < 4) w = Math.Max(4, w);
            string key = page + ":" + w + "x" + h + ":" + (light ? "L" : "D");
            Bitmap bmp;
            if (Cache.TryGetValue(key, out bmp)) return bmp;
            bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                PaintPage(g, w, h, page, light);
            }
            Cache[key] = bmp;
            return bmp;
        }

        public static void ClearCache()
        {
            foreach (var b in Cache.Values) { try { b.Dispose(); } catch (Exception) { } }
            Cache.Clear();
        }

        static Color Mix(Color a, Color b, float t) { return T.Mix(a, b, t); }

        static void PaintPage(Graphics g, int w, int h, int page, bool light)
        {
            Color accent = light ? NebulaLight[page] : Nebula[page];
            Color second = light ? NebulaLight[(page + 2) % 7] : Nebula[(page + 2) % 7];
            Color top = light ? Color.FromArgb(238, 242, 250) : Color.FromArgb(5, 8, 17);
            Color bottom = light ? Color.FromArgb(226, 233, 246) : Color.FromArgb(2, 4, 10);
            using (var lg = new LinearGradientBrush(new Rectangle(0, 0, w, h), top, bottom, 90f))
                g.FillRectangle(lg, 0, 0, w, h);

            // 两个大星云，位置按页变化
            float cx1 = w * (0.18f + 0.04f * (page % 3));
            float cy1 = h * (0.20f + 0.03f * (page % 2));
            NebulaGlow(g, cx1, cy1, w * 0.46f, h * 0.44f, accent, light ? 34 : 42);
            NebulaGlow(g, w * 0.84f, h * 0.74f, w * 0.38f, h * 0.34f, second, light ? 22 : 26);
            // 银河带：一条很淡的斜线光带
            using (var p = new Pen(Color.FromArgb(light ? 20 : 26, accent), Math.Max(10f, h * 0.08f)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, w * 0.08f, h * 1.04f, w * 0.92f, h * 0.18f);
            }

            // 星点：固定 seed，保证每帧不闪；深色更亮，浅色更深
            var rnd = new Random(2311 + page * 97);
            int count = Math.Max(70, Math.Min(170, w * h / 5200));
            for (int i = 0; i < count; i++)
            {
                int x = rnd.Next(0, w);
                int y = rnd.Next(0, h);
                float a = (float)(0.12 + rnd.NextDouble() * (light ? 0.22 : 0.55));
                float rr = (float)(rnd.NextDouble() < 0.085 ? 1.4 + rnd.NextDouble() * 0.8 : 0.55 + rnd.NextDouble() * 0.55);
                Color sc = light ? Color.FromArgb((int)(a * 255), 52, 70, 116) : Color.FromArgb((int)(a * 255), 196, 218, 255);
                using (var b = new SolidBrush(sc)) g.FillEllipse(b, x, y, rr, rr);
                if (rr > 1.3f)
                {
                    using (var b = new SolidBrush(Color.FromArgb((int)(a * (light ? 20 : 42)), accent)))
                        g.FillEllipse(b, x - rr * 3, y - rr * 3, rr * 7, rr * 7);
                }
            }

            // 页面专属星座水印：淡线 + 小星，不与内容抢
            int[] m = Marks[page];
            using (var p = new Pen(Color.FromArgb(light ? 30 : 36, accent), 0.8f))
            {
                for (int i = 0; i + 3 < m.Length; i += 2)
                    g.DrawLine(p, w * 0.63f + m[i] * 1.25f, h * 0.10f + m[i + 1] * 1.15f,
                        w * 0.63f + m[i + 2] * 1.25f, h * 0.10f + m[i + 3] * 1.15f);
            }
            for (int i = 0; i + 1 < m.Length; i += 2)
            {
                float x = w * 0.63f + m[i] * 1.25f;
                float y = h * 0.10f + m[i + 1] * 1.15f;
                using (var b = new SolidBrush(Color.FromArgb(light ? 70 : 90, accent)))
                    g.FillEllipse(b, x - 1, y - 1, 2.2f, 2.2f);
            }
        }

        static void NebulaGlow(Graphics g, float cx, float cy, float rx, float ry, Color color, int alpha)
        {
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(cx - rx / 2, cy - ry / 2, rx, ry);
                using (var pg = new PathGradientBrush(path))
                {
                    pg.CenterColor = Color.FromArgb(alpha, color);
                    pg.SurroundColors = new[] { Color.FromArgb(0, color) };
                    pg.FocusScales = new PointF(0.10f, 0.10f);
                    g.FillPath(pg, path);
                }
            }
        }

        public static void PaintChrome(Graphics g, Rectangle r, int seed)
        {
            var rnd = new Random(seed);
            int count = Math.Max(12, (r.Width > 0 && r.Height > 0) ? 26 : 0);
            if (r.Width <= 0 || r.Height <= 0) return;
            for (int i = 0; i < count; i++)
            {
                int x = rnd.Next(r.Left, r.Right);
                int y = rnd.Next(r.Top, r.Bottom);
                float a = (float)(T.Light ? 0.10 + rnd.NextDouble() * 0.16 : 0.12 + rnd.NextDouble() * 0.32);
                Color c = T.Light ? Color.FromArgb((int)(a * 255), 50, 70, 120) : Color.FromArgb((int)(a * 255), 180, 210, 255);
                using (var b = new SolidBrush(c)) g.FillEllipse(b, x, y, 1.1f, 1.1f);
            }
        }
    }

    // ---------------------------------------------------------------- 太阳/月亮按钮
    class ThemeToggle : Control
    {
        bool _hot;
        bool _running;
        float _angle;
        int _start;
        Action _callback;
        readonly Timer _timer;

        public Action OnToggle
        {
            set { _callback = value; }
        }

        public ThemeToggle()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Size = new Size(32, 28);
            _timer = new Timer { Interval = 16 };
            _timer.Tick += delegate
            {
                float t = Math.Min(1f, (Environment.TickCount - _start) / 300f);
                _angle = t * 180f;
                Invalidate();
                if (t >= 1f)
                {
                    _timer.Stop();
                    _running = false;
                    if (_callback != null) _callback();
                }
            };
        }

        protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hot = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (_running) return;
            _running = true;
            _start = Environment.TickCount;
            _angle = 0f;
            _timer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new Rectangle(0, 0, Width - 1, Height - 1);
            if (_hot)
            {
                using (var p = T.Round(box, 8))
                using (var b = new SolidBrush(T.Hover)) g.FillPath(b, p);
            }
            float cx = Width / 2f, cy = Height / 2f;
            g.TranslateTransform(cx, cy);
            g.RotateTransform(_angle);
            if (T.Light)
            {
                using (var p = new Pen(T.Gold, 1.5f))
                {
                    g.DrawEllipse(p, -4.5f, -4.5f, 9, 9);
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4;
                        g.DrawLine(p, (float)(Math.Cos(a) * 7f), (float)(Math.Sin(a) * 7f),
                            (float)(Math.Cos(a) * 10f), (float)(Math.Sin(a) * 10f));
                    }
                }
            }
            else
            {
                using (var b = new SolidBrush(T.Accent))
                {
                    g.FillEllipse(b, -6f, -6f, 12, 12);
                    g.FillEllipse(new SolidBrush(T.Nav), 1.5f, -7f, 11, 11);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }

    // ---------------------------------------------------------------- 转场层
    sealed class GalaxyOverlay : Form
    {
        const int WS_EX_LAYERED = 0x00080000;
        const int WS_EX_TRANSPARENT = 0x00000020;
        const int WS_EX_NOACTIVATE = 0x08000000;
        const int WS_EX_TOOLWINDOW = 0x00000080;
        const int ULW_ALPHA = 2;

        Form _owner;
        Timer _timer;
        Bitmap _bmp;
        bool _closing;
        int _mode; // 0 none, 1 warp, 2 wipe
        int _start;
        Point _from, _to;
        Color _color;
        Bitmap _snapOld;
        Action _cover;
        bool _coverDone;
        int _fadeStart;

        public static GalaxyOverlay Attach(Form owner)
        {
            try
            {
                var o = new GalaxyOverlay(owner);
                o.Owner = owner;
                o.TopMost = true;
                o.Show();
                o.SyncBounds();
                return o;
            }
            catch (Exception) { return null; }
        }

        GalaxyOverlay(Form owner)
        {
            _owner = owner;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.Black;
            _timer = new Timer { Interval = 15 };
            _timer.Tick += delegate { Render(); };
            owner.LocationChanged += OwnerSync;
            owner.SizeChanged += OwnerSync;
            owner.VisibleChanged += OwnerSync;
            owner.FormClosed += delegate { Close(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        public void Warp(Point from, Point to, Color color)
        {
            if (_closing || _mode == 2) return;
            _mode = 1;
            _from = from;
            _to = to;
            _color = color;
            _start = Environment.TickCount;
            Start();
        }

        public void Wipe(Action cover)
        {
            if (_closing) return;
            _mode = 2;
            CaptureOld();
            _cover = cover;
            _coverDone = false;
            _fadeStart = 0;
            _start = Environment.TickCount;
            Start();
        }

        void Start()
        {
            SyncBounds();
            if (!Visible) Show();
            _timer.Start();
            Render();
        }

        void OwnerSync(object sender, EventArgs e) { SyncBounds(); }

        void SyncBounds()
        {
            if (_owner == null || _owner.IsDisposed) return;
            var pt = _owner.PointToScreen(Point.Empty);
            var sz = _owner.ClientSize;
            if (sz.Width < 4 || sz.Height < 4) return;
            Bounds = new Rectangle(pt, sz);
        }

        void Render()
        {
            if (_closing || !IsHandleCreated || _owner == null || _owner.IsDisposed) return;
            if (_owner.WindowState == FormWindowState.Minimized || !_owner.Visible) { Hide(); _timer.Stop(); return; }
            SyncBounds();
            var sz = _owner.ClientSize;
            if (sz.Width < 4 || sz.Height < 4) return;
            if (_bmp == null || _bmp.Width != sz.Width || _bmp.Height != sz.Height)
            {
                if (_bmp != null) _bmp.Dispose();
                _bmp = new Bitmap(sz.Width, sz.Height, PixelFormat.Format32bppPArgb);
            }
            int elapsed = Environment.TickCount - _start;
            using (var g = Graphics.FromImage(_bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (_mode == 1) DrawWarp(g, sz, elapsed);
                else if (_mode == 2) DrawWipe(g, sz, elapsed);
            }
            SetBits();
        }

        void DrawWarp(Graphics g, Size sz, int elapsed)
        {
            float t = Math.Min(1f, elapsed / 680f);
            float alpha = elapsed < 900 ? 1f : Math.Max(0f, 1f - (elapsed - 900) / 260f);
            if (alpha <= 0f) { HideOverlay(); return; }
            PointF a = _from;
            PointF b = _to;
            PointF c = new PointF((a.X + b.X) / 2f, Math.Min(a.Y, b.Y) - 86f);
            using (var path = new GraphicsPath())
            {
                int n = Math.Max(2, (int)(t * 52));
                for (int i = 0; i <= n; i++)
                {
                    float u = (float)i / n;
                    float x = (1 - u) * (1 - u) * a.X + 2 * (1 - u) * u * c.X + u * u * b.X;
                    float y = (1 - u) * (1 - u) * a.Y + 2 * (1 - u) * u * c.Y + u * u * b.Y;
                    if (i == 0) path.AddLine(x, y, x, y);
                    else path.AddLine(path.GetLastPoint(), new PointF(x, y));
                }
                using (var p = new Pen(Color.FromArgb((int)(40 * alpha), _color), 6f)) g.DrawPath(p, path);
                using (var p = new Pen(Color.FromArgb((int)(230 * alpha), _color), 1.4f)) g.DrawPath(p, path);
            }
            PointF head = new PointF(t * t * b.X + 2 * (1 - t) * t * c.X + (1 - t) * (1 - t) * a.X,
                t * t * b.Y + 2 * (1 - t) * t * c.Y + (1 - t) * (1 - t) * a.Y);
            using (var br = new SolidBrush(Color.FromArgb((int)(210 * alpha), _color)))
                g.FillEllipse(br, head.X - 2.4f, head.Y - 2.4f, 4.8f, 4.8f);
            using (var br = new SolidBrush(Color.FromArgb((int)(34 * alpha), _color)))
                g.FillEllipse(br, head.X - 13, head.Y - 13, 26, 26);
        }

        void CaptureOld()
        {
            try
            {
                if (_snapOld != null) { _snapOld.Dispose(); _snapOld = null; }
                Size sz = _owner.ClientSize;
                if (sz.Width < 4 || sz.Height < 4) return;
                _snapOld = new Bitmap(sz.Width, sz.Height, PixelFormat.Format32bppPArgb);
                _owner.DrawToBitmap(_snapOld, new Rectangle(0, 0, sz.Width, sz.Height));
            }
            catch (Exception) { _snapOld = null; }
        }

        void DrawWipe(Graphics g, Size sz, int elapsed)
        {
            if (elapsed < 60)
            {
                DrawSnapshot(g, sz, 1f);
                return;
            }
            if (!_coverDone)
            {
                _coverDone = true;
                if (_cover != null) _cover();
                _fadeStart = Environment.TickCount;
                DrawSnapshot(g, sz, 1f);
                return;
            }
            float t = (Environment.TickCount - _fadeStart) / 300f;
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            float alpha = 1f - (1f - (float)Math.Pow(1f - t, 3f));
            if (t >= 1f) { HideOverlay(); return; }
            DrawSnapshot(g, sz, 1f - alpha);
        }

        void DrawSnapshot(Graphics g, Size sz, float alpha)
        {
            if (_snapOld == null || alpha <= 0f) return;
            var cm = new ColorMatrix();
            cm.Matrix33 = Math.Max(0f, Math.Min(1f, alpha));
            using (var ia = new ImageAttributes())
            {
                ia.SetColorMatrix(cm);
                g.DrawImage(_snapOld, new Rectangle(0, 0, sz.Width, sz.Height),
                    0, 0, _snapOld.Width, _snapOld.Height, GraphicsUnit.Pixel, ia);
            }
        }

        void HideOverlay()
        {
            _mode = 0;
            _timer.Stop();
            Hide();
            _cover = null;
        }

        void SetBits()
        {
            if (_bmp == null || !IsHandleCreated) return;
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero;
            IntPtr old = IntPtr.Zero;
            try
            {
                hBmp = _bmp.GetHbitmap(Color.FromArgb(0));
                old = SelectObject(memDc, hBmp);
                var dst = new POINT { X = Bounds.X, Y = Bounds.Y };
                var size = new SIZE { CX = _bmp.Width, CY = _bmp.Height };
                var src = new POINT { X = 0, Y = 0 };
                var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, ULW_ALPHA);
            }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(memDc, old);
                if (hBmp != IntPtr.Zero) DeleteObject(hBmp);
                if (memDc != IntPtr.Zero) DeleteDC(memDc);
                if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _closing = true;
            _timer.Stop();
            _timer.Dispose();
            if (_bmp != null) { _bmp.Dispose(); _bmp = null; }
            if (_snapOld != null) { _snapOld.Dispose(); _snapOld = null; }
            base.OnFormClosed(e);
        }

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X; public int Y; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int CX; public int CY; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct BLENDFUNCTION { public byte BlendOp; public byte BlendFlags; public byte SourceConstantAlpha; public byte AlphaFormat; }

        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObj);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
    }
}
