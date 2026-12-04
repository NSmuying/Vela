using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Vela
{
    /// <summary>
    /// 常驻团子的顶层分层窗：per-pixel alpha，拖到任何卡片上都不会带方块。
    /// </summary>
    sealed class BlobOverlay : Form
    {
        const int WS_EX_LAYERED = 0x00080000;
        const int WS_EX_TOOLWINDOW = 0x00000080;
        const int WS_EX_NOACTIVATE = 0x08000000;
        const int ULW_ALPHA = 2;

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

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst,
            ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc,
            int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("user32.dll")] static extern bool EnableWindow(IntPtr hWnd, bool bEnable);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

        readonly MainForm _owner;
        readonly PinkBlob _blob;
        readonly Timer _timer = new Timer { Interval = 16 };
        readonly Bitmap _frame = new Bitmap(68, 68, PixelFormat.Format32bppPArgb);
        Rectangle _area;
        Point _offset;
        bool _pressed, _dragging, _throwing, _snapping;
        internal bool Suppressed;      // 用户点了「藏起来」：timer/Activated 不要再把它弹回来
        Point _downScreen, _startLoc, _lastScreen;
        int _lastTick;
        double _vx, _vy;
        Point _snapStart, _snapTarget;
        int _snapTick;
        bool _lastUpdateOk;
        int _lastError;

        public bool LastUpdateOk { get { return _lastUpdateOk; } }
        internal Bitmap Frame { get { return _frame; } }

        public BlobOverlay(MainForm owner, PinkBlob blob)
        {
            _owner = owner;
            _blob = blob;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Owner = owner;
            Size = new Size(68, 68);
            BackColor = Color.Magenta;
            DoubleBuffered = true;
            SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
            ContextMenuStrip = _blob.ContextMenuStrip;
            Cursor = Cursors.Hand;

            _blob.Size = new Size(68, 68);
            owner.Move += delegate { SyncToOwner(); };
            owner.Resize += delegate { SyncToOwner(); };
            owner.VisibleChanged += delegate { SyncToOwner(); if (owner.Visible) Reactivate(); };
            // 只在主窗真正关闭（FormClosed）时销毁；FormClosing 会被“取消关闭/最小化到托盘”取消，
            // 之前在这里直接 Close 导致点取消后团子消失。
            owner.FormClosed += delegate { Close(); };
            owner.Activated += delegate
            {
                // 关窗弹窗是模态的，会把主窗和 owned 窗一起禁用；取消后要显式恢复鼠标。
                if (!Suppressed && (!Visible || !Enabled)) Reactivate();
            };
            _timer.Tick += delegate { SyncToOwner(); if (!Visible) return; Render(); UpdateMotion(); };
            _timer.Start();
            LoadOffset();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int disabled = 1; // DWMNCRP_DISABLED：去掉分层窗的非客户区边框/阴影
                DwmSetWindowAttribute(Handle, 2, ref disabled, 4);
            }
            catch (Exception) { }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            SyncToOwner();
            _lastTick = Environment.TickCount;
            Render();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _timer.Stop();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
                _frame.Dispose();
            }
            base.Dispose(disposing);
        }

        Rectangle ContentArea
        {
            get
            {
                Rectangle r = _owner.BlobArea;
                if (r.Width <= 0 || r.Height <= 0) return Rectangle.Empty;
                return _owner.RectangleToScreen(r);
            }
        }

        void LoadOffset()
        {
            int x = 604, y = 24;
            int.TryParse(ClientPrefs.Get("blobX", "604"), out x);
            int.TryParse(ClientPrefs.Get("blobY", "24"), out y);
            _offset = new Point(x, y);
            SyncToOwner();
        }

        void SaveOffset()
        {
            _offset = new Point(Left - _area.Left, Top - _area.Top);
            ClientPrefs.Set("blobX", _offset.X.ToString());
            ClientPrefs.Set("blobY", _offset.Y.ToString());
        }

        void SyncToOwner()
        {
            if (IsDisposed || _owner == null || _owner.IsDisposed) return;
            if (!_owner.Visible || _owner.WindowState == FormWindowState.Minimized)
            {
                if (Visible) Hide();
                return;
            }
            _area = ContentArea;
            if (_area.Width <= 0 || _area.Height <= 0)
            {
                if (Visible) Hide();
                return;
            }
            int maxX = Math.Max(0, _area.Width - Width);
            int maxY = Math.Max(0, _area.Height - Height);
            _offset = new Point(Math.Max(0, Math.Min(maxX, _offset.X)), Math.Max(0, Math.Min(maxY, _offset.Y)));
            Location = new Point(_area.Left + _offset.X, _area.Top + _offset.Y);
            if (!Suppressed && !Visible) Show();
        }

        internal void SyncNow()
        {
            SyncToOwner();
        }

        /// <summary>模态弹窗取消后恢复：重新启用窗口、重绑菜单、清掉可能卡住的按下状态。</summary>
        internal void Reactivate()
        {
            if (IsDisposed) return;
            Enabled = true;
            if (IsHandleCreated) EnableWindow(Handle, true);
            ContextMenuStrip = _blob.ContextMenuStrip;
            if (!Suppressed && !Visible) Show();
            SyncToOwner();
            if (_pressed || _dragging || _throwing || _snapping)
            {
                _pressed = false;
                _dragging = false;
                _throwing = false;
                _snapping = false;
                _vx = _vy = 0;
                Capture = false;
                _blob.TapUp();
            }
            _lastTick = Environment.TickCount;
            if (!_timer.Enabled) _timer.Start();
            _blob.Wake();
            Render();
            BringToFront();
            Cursor = Cursors.Hand;
        }

        internal void RefreshNow()
        {
            if (!IsDisposed && IsHandleCreated) Render();
        }

        void Render()
        {
            if (!IsHandleCreated || _frame == null) return;
            using (Graphics g = Graphics.FromImage(_frame))
            {
                g.Clear(Color.Transparent);
                _blob.RenderOnly(g);
            }
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBmp = _frame.GetHbitmap(Color.FromArgb(0));
            IntPtr old = SelectObject(memDc, hBmp);
            try
            {
                POINT dst = new POINT { X = Left, Y = Top };
                SIZE size = new SIZE { CX = Width, CY = Height };
                POINT src = new POINT { X = 0, Y = 0 };
                BLENDFUNCTION blend = new BLENDFUNCTION
                {
                    BlendOp = 0,
                    BlendFlags = 0,
                    SourceConstantAlpha = 255,
                    AlphaFormat = 1
                };
                _lastUpdateOk = UpdateLayeredWindow(Handle, screenDc, ref dst, ref size,
                    memDc, ref src, 0, ref blend, ULW_ALPHA);
                _lastError = _lastUpdateOk ? 0 : Marshal.GetLastWin32Error();
            }
            finally
            {
                SelectObject(memDc, old);
                DeleteObject(hBmp);
                DeleteDC(memDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        void UpdateMotion()
        {
            int now = Environment.TickCount;
            int dt = now - _lastTick;
            if (dt < 0) dt = 0;
            if (dt > 60) dt = 60;
            _lastTick = now;

            if (_throwing)
            {
                double x = Left + _vx * dt;
                double y = Top + _vy * dt;
                int minX = _area.Left, maxX = _area.Right - Width;
                int minY = _area.Top, maxY = _area.Bottom - Height;
                if (x < minX) { x = minX; _vx = Math.Abs(_vx) * 0.45; }
                if (x > maxX) { x = maxX; _vx = -Math.Abs(_vx) * 0.45; }
                if (y < minY) { y = minY; _vy = Math.Abs(_vy) * 0.45; }
                if (y > maxY) { y = maxY; _vy = -Math.Abs(_vy) * 0.45; }
                Location = new Point((int)Math.Round(x), (int)Math.Round(y));
                _offset = new Point(Left - _area.Left, Top - _area.Top);
                _vx *= 0.90;
                _vy *= 0.90;
                if (Math.Abs(_vx) < 0.015 && Math.Abs(_vy) < 0.015)
                {
                    _throwing = false;
                    FinishMove();
                }
            }
            else if (_snapping)
            {
                int elapsed = now - _snapTick;
                double t = Math.Min(1.0, elapsed / 300.0);
                double e = 1.0 - Math.Pow(1.0 - t, 3.0);
                int x = (int)Math.Round(_snapStart.X + (_snapTarget.X - _snapStart.X) * e);
                int y = (int)Math.Round(_snapStart.Y + (_snapTarget.Y - _snapStart.Y) * e);
                Location = new Point(x, y);
                if (t >= 1.0)
                {
                    _snapping = false;
                    SaveOffset();
                }
            }
        }

        void FinishMove()
        {
            if (_area.Width <= 0 || _area.Height <= 0) return;
            int x = Left, y = Top;
            int minX = _area.Left, maxX = _area.Right - Width;
            int minY = _area.Top, maxY = _area.Bottom - Height;
            int snap = 78;
            int tx = x, ty = y;
            if (Math.Abs(x - minX) < snap) tx = minX;
            else if (Math.Abs(maxX - x) < snap) tx = maxX;
            if (Math.Abs(y - minY) < snap) ty = minY;
            else if (Math.Abs(maxY - y) < snap) ty = maxY;

            if (tx != x || ty != y)
            {
                _snapping = true;
                _snapStart = new Point(x, y);
                _snapTarget = new Point(tx, ty);
                _snapTick = Environment.TickCount;
                _blob.PopIt();
            }
            else
            {
                SaveOffset();
            }
        }

        void StartThrow()
        {
            int now = Environment.TickCount;
            int dt = Math.Max(1, now - _lastTick);
            if (Math.Abs(_vx) < 0.02 && Math.Abs(_vy) < 0.02)
            {
                FinishMove();
                return;
            }
            _throwing = true;
            _lastTick = now;
            SaveOffset();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            _pressed = true;
            _dragging = false;
            _throwing = false;
            _snapping = false;
            _downScreen = PointToScreen(e.Location);
            _startLoc = Location;
            _lastScreen = _downScreen;
            _vx = _vy = 0;
            _blob.TapDown();
            Capture = true;
            Cursor = Cursors.SizeAll;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_pressed) return;
            Point p = PointToScreen(e.Location);
            if (!_dragging && Math.Abs(p.X - _downScreen.X) + Math.Abs(p.Y - _downScreen.Y) > 3)
                _dragging = true;
            if (!_dragging) return;
            int nx = _startLoc.X + p.X - _downScreen.X;
            int ny = _startLoc.Y + p.Y - _downScreen.Y;
            int minX = _area.Left, maxX = _area.Right - Width;
            int minY = _area.Top, maxY = _area.Bottom - Height;
            nx = Math.Max(minX, Math.Min(maxX, nx));
            ny = Math.Max(minY, Math.Min(maxY, ny));
            int now = Environment.TickCount;
            int dt = Math.Max(1, now - _lastTick);
            if (dt <= 40)
            {
                _vx = (p.X - _lastScreen.X) / (double)dt * 0.5;   // 甩出去的手感：速度减半
                _vy = (p.Y - _lastScreen.Y) / (double)dt * 0.5;
            }
            _lastScreen = p;
            _lastTick = now;
            Location = new Point(nx, ny);
            _offset = new Point(Left - _area.Left, Top - _area.Top);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !_pressed) return;
            _pressed = false;
            Capture = false;
            Cursor = Cursors.Hand;
            _blob.TapUp();
            if (_offset.Y > _area.Height - Height - 2)
            {
                _vx *= 0.3;
                _vy *= 0.3;
            }
            StartThrow();
        }
    }
}
