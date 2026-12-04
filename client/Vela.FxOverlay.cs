using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Vela
{
    /// <summary>
    /// 覆盖在主窗之上的透明动效层：分层窗 + 每帧 UpdateLayeredWindow。
    /// 只负责画，业务时机由 MainForm 触发；鼠标事件全部穿透。
    /// </summary>
    sealed class FxOverlay : Form
    {
        const int WS_EX_LAYERED = 0x00080000;
        const int WS_EX_TRANSPARENT = 0x00000020;
        const int WS_EX_NOACTIVATE = 0x08000000;
        const int WS_EX_TOOLWINDOW = 0x00000080;
        const int ULW_ALPHA = 2;

        Form _owner;
        ButtonFx _fx;
        Font _toastFont;
        Timer _timer;
        Bitmap _bmp;
        bool _closing;

        public static bool LastUpdateOk = true;
        public static int LastUpdateError;

        internal Bitmap Frame { get { return _bmp; } }

        FxOverlay(Form owner)
        {
            _owner = owner;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = false;
            AutoScaleMode = AutoScaleMode.None;
            Size = owner.ClientSize;
            Location = owner.PointToScreen(Point.Empty);
            BackColor = Color.Black;

            _toastFont = T.FB(9.5f);
            _fx = new ButtonFx(FxPalette.Create(T.Light), _toastFont);
            _timer = new Timer { Interval = 15 };
            _timer.Tick += Timer_Tick;

            owner.LocationChanged += Owner_Moved;
            owner.SizeChanged += Owner_Moved;
            owner.VisibleChanged += Owner_Visible;
            owner.FormClosed += Owner_Closed;
        }

        public static FxOverlay Attach(Form owner)
        {
            try
            {
                var o = new FxOverlay(owner);
                o.Owner = owner;
                o.Show();
                o.SyncBounds();
                o.Render();
                return o;
            }
            catch (Exception)
            {
                return null;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        public void Ripple(Rectangle btn, Point p)
        {
            _fx.Ripple(btn, p);
            Start();
        }

        public void Peek(Rectangle btn)
        {
            _fx.Peek(btn);
            Start();
        }

        public void Burst(Rectangle btn)
        {
            _fx.Burst(btn);
            Start();
        }

        public void Flash(Rectangle rect, bool ok)
        {
            _fx.Flash(rect, ok);
            Start();
        }

        public void Glow(Rectangle rect, bool ok)
        {
            _fx.Glow(rect, ok);
            Start();
        }

        public void Toast(string text, int kind)
        {
            _fx.Toast(text, kind);
            Start();
        }

        void Start()
        {
            if (_closing || IsDisposed) return;
            SyncBounds();
            if (!Visible) Show();
            _timer.Start();
            Render();
        }

        void Timer_Tick(object sender, EventArgs e)
        {
            if (_closing) return;
            if (_owner == null || _owner.IsDisposed)
            {
                Close();
                return;
            }
            if (_owner.WindowState == FormWindowState.Minimized || !_owner.Visible)
            {
                _timer.Stop();
                Hide();
                return;
            }
            Render();
            if (!_fx.Active) _timer.Stop();
        }

        void Owner_Moved(object sender, EventArgs e)
        {
            SyncBounds();
            if (Visible && _fx.Active) Render();
        }

        void Owner_Visible(object sender, EventArgs e)
        {
            if (_owner.Visible) SyncBounds();
            else Hide();
        }

        void Owner_Closed(object sender, FormClosedEventArgs e)
        {
            Close();
        }

        void SyncBounds()
        {
            if (_owner == null || _owner.IsDisposed) return;
            if (_owner.WindowState == FormWindowState.Minimized || !_owner.Visible)
            {
                if (Visible) Hide();
                return;
            }

            var pt = _owner.PointToScreen(Point.Empty);
            var sz = _owner.ClientSize;
            if (sz.Width < 4 || sz.Height < 4) return;
            if (Bounds.X != pt.X || Bounds.Y != pt.Y || Width != sz.Width || Height != sz.Height)
                Bounds = new Rectangle(pt, sz);
        }

        void Render()
        {
            if (_closing || !IsHandleCreated || _owner == null || _owner.IsDisposed) return;
            var sz = _owner.ClientSize;
            if (sz.Width < 4 || sz.Height < 4) return;

            if (_bmp == null || _bmp.Width != sz.Width || _bmp.Height != sz.Height)
            {
                if (_bmp != null) _bmp.Dispose();
                _bmp = new Bitmap(sz.Width, sz.Height, PixelFormat.Format32bppPArgb);
            }

            using (var g = Graphics.FromImage(_bmp))
            {
                g.Clear(Color.Transparent);
                _fx.Draw(g, _fx.Now);
            }
            SetBits();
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
                var blend = new BLENDFUNCTION
                {
                    BlendOp = 0,
                    BlendFlags = 0,
                    SourceConstantAlpha = 255,
                    AlphaFormat = 1
                };
                bool ok = UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src,
                    0, ref blend, ULW_ALPHA);
                LastUpdateOk = ok;
                if (!ok) LastUpdateError = Marshal.GetLastWin32Error();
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
            if (_owner != null)
            {
                _owner.LocationChanged -= Owner_Moved;
                _owner.SizeChanged -= Owner_Moved;
                _owner.VisibleChanged -= Owner_Visible;
                _owner.FormClosed -= Owner_Closed;
            }
            if (_bmp != null) { _bmp.Dispose(); _bmp = null; }
            if (_toastFont != null) { _toastFont.Dispose(); _toastFont = null; }
            base.OnFormClosed(e);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        struct SIZE { public int CX; public int CY; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst,
            ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
    }
}
