using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Vela
{
    /// <summary>
    /// 贴在 RichTextBox 右侧的极简滚动条：12px 热区、5px 拖条、无箭头。
    /// 轨道用卡片底色，视觉上“没有白框”；滚动仍走 RichEdit 原生消息。
    /// </summary>
    sealed class MiniScroll : Control
    {
        TextBoxBase _box;
        readonly bool _onCard;
        bool _hovering;
        bool _dragging;
        int _dragY;
        int _dragFirst;
        int _total;
        int _first;
        int _visible = 1;
        int _max;

        const int EM_GETLINECOUNT = 0x00BA;
        const int EM_GETFIRSTVISIBLELINE = 0x00CE;
        const int EM_LINESCROLL = 0x00B6;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        public MiniScroll(TextBoxBase box, bool onCard)
        {
            _box = box;
            _onCard = onCard;
            Width = 12;
            BackColor = onCard ? T.Card : T.Card2;
            Cursor = Cursors.Hand;
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            if (_box != null)
            {
                _box.TextChanged += OnBoxChanged;
                var rtb = _box as RichTextBox;
                if (rtb != null) rtb.SelectionChanged += OnBoxChanged;
                _box.Resize += OnBoxChanged;
                _box.VisibleChanged += OnBoxChanged;
                _box.MouseWheel += OnBoxWheel;
                _box.KeyUp += OnBoxKeyUp;
            }
        }

        Color TrackColor
        {
            get { return _onCard ? T.Card : T.Card2; }
        }

        int TrackHeight
        {
            get { return Math.Max(4, Height - 6); }
        }

        int ThumbHeight
        {
            get
            {
                int track = TrackHeight;
                if (_total <= 0) return track;
                int th = (int)Math.Round(track * (double)_visible / Math.Max(1, _total));
                return Math.Max(26, Math.Min(track, th));
            }
        }

        int ThumbTop
        {
            get
            {
                int track = TrackHeight;
                int th = ThumbHeight;
                int range = Math.Max(0, track - th);
                if (_max <= 0 || range <= 0) return 3;
                double ratio = (double)_first / _max;
                if (ratio < 0) ratio = 0;
                if (ratio > 1) ratio = 1;
                return 3 + (int)Math.Round(range * ratio);
            }
        }

        /// <summary>从 RichTextBox 重新计算总行/首行/可见行，并更新显隐与拖条。</summary>
        public void RefreshFromBox()
        {
            if (_box == null || !_box.IsHandleCreated)
            {
                Visible = false;
                return;
            }

            IntPtr h = _box.Handle;
            _total = (int)SendMessage(h, EM_GETLINECOUNT, IntPtr.Zero, IntPtr.Zero);
            _first = (int)SendMessage(h, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);

            int lineH = Math.Max(1, _box.Font.Height);
            _visible = Math.Max(1, _box.ClientSize.Height / lineH);
            if (_box is RichTextBox && _visible > 1) _visible--;
            _max = Math.Max(0, _total - _visible);
            if (_first < 0) _first = 0;
            if (_first > _max) _first = _max;

            Visible = _max > 0;
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RefreshFromBox();
        }

        /// <summary>滚到某首行（会被 clamp 到 [0, max]）。</summary>
        public void ScrollTo(int first)
        {
            if (_box == null || !_box.IsHandleCreated) return;
            RefreshFromBox();
            int target = Math.Max(0, Math.Min(_max, first));
            if (target >= _max && _max > 0)
            {
                // 拖到底时多滚一行，确保最后一行完整露出（RichTextBox 的可见行常有半行误差）
                SendMessage(_box.Handle, EM_LINESCROLL, IntPtr.Zero, (IntPtr)(_total + 1));
                // 再走一次“光标到末尾”，强制 RichTextBox 把最后一行完整滚进可视区
                _box.SelectionStart = _box.TextLength;
                _box.SelectionLength = 0;
                _box.ScrollToCaret();
                _first = (int)SendMessage(_box.Handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);
                if (_first > _max) _first = _max;
            }
            else if (target != _first)
            {
                SendMessage(_box.Handle, EM_LINESCROLL, IntPtr.Zero, (IntPtr)(target - _first));
                _first = target;
            }
            Invalidate();
        }

        public void ScrollToEnd()
        {
            RefreshFromBox();
            ScrollTo(_max);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!Visible) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var trackBrush = new SolidBrush(TrackColor))
                e.Graphics.FillRectangle(trackBrush, ClientRectangle);

            int th = ThumbHeight;
            int ty = ThumbTop;
            int w = (_hovering || _dragging) ? 7 : 5;
            int x = (Width - w) / 2;
            int alpha = _dragging ? 245 : (_hovering ? 220 : 170);

            using (var path = RoundRect(new Rectangle(x, ty, w, th), w / 2))
            using (var brush = new SolidBrush(Color.FromArgb(alpha, T.Dim)))
                e.Graphics.FillPath(brush, path);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovering = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovering = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            RefreshFromBox();
            int th = ThumbHeight;
            int ty = ThumbTop;
            if (e.Y >= ty && e.Y <= ty + th)
            {
                _dragging = true;
                _dragY = e.Y;
                _dragFirst = _first;
                Capture = true;
            }
            else
            {
                ScrollTo(_first + (e.Y < ty ? -_visible : _visible));
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging) return;
            int track = TrackHeight;
            int th = ThumbHeight;
            int range = Math.Max(1, track - th);
            int delta = (int)Math.Round((e.Y - _dragY) * (double)_max / range);
            ScrollTo(_dragFirst + delta);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
            Capture = false;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            HandledMouseEventArgs handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;
            RefreshFromBox();
            ScrollTo(_first - (e.Delta / 120) * 3);
        }

        void OnBoxChanged(object sender, EventArgs e)
        {
            RefreshFromBox();
        }

        void OnBoxKeyUp(object sender, KeyEventArgs e)
        {
            RefreshFromBox();
        }

        void OnBoxWheel(object sender, MouseEventArgs e)
        {
            HandledMouseEventArgs handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;
            RefreshFromBox();
            ScrollTo(_first - (e.Delta / 120) * 3);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _box != null)
            {
                _box.TextChanged -= OnBoxChanged;
                var rtb = _box as RichTextBox;
                if (rtb != null) rtb.SelectionChanged -= OnBoxChanged;
                _box.Resize -= OnBoxChanged;
                _box.VisibleChanged -= OnBoxChanged;
                _box.MouseWheel -= OnBoxWheel;
                _box.KeyUp -= OnBoxKeyUp;
                _box = null;
            }
            base.Dispose(disposing);
        }

        static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = Math.Max(1, radius * 2);
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}

namespace Vela
{
    /// <summary>
    /// 贴在 FlowLayoutPanel / 任意 ScrollableControl 右侧的极简滚动条。
    /// 原生滚动条用 ShowScrollBar 隐藏，滚动仍走控件的 AutoScrollPosition。
    /// </summary>
    sealed class MiniScrollHost : Control
    {
        readonly ScrollableControl _host;
        readonly bool _onCard;
        bool _hovering;
        bool _dragging;
        int _dragY;
        int _dragValue;
        int _total;
        int _value;
        int _visible = 1;
        int _max;

        const int SB_HORZ = 0;
        const int SB_VERT = 1;

        [DllImport("user32.dll")]
        static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

        public MiniScrollHost(ScrollableControl host, bool onCard)
        {
            _host = host;
            _onCard = onCard;
            Width = 12;
            BackColor = onCard ? T.Card : T.Card2;
            Cursor = Cursors.Hand;
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            if (_host != null)
            {
                _host.Scroll += OnHostChanged;
                _host.Resize += OnHostChanged;
                _host.VisibleChanged += OnHostChanged;
                _host.HandleCreated += OnHostChanged;
            }
        }

        /// <summary>隐藏宿主控件的原生横/竖滚动条。</summary>
        public static void HideNativeBars(ScrollableControl host)
        {
            if (host == null || !host.IsHandleCreated) return;
            ShowScrollBar(host.Handle, SB_HORZ, false);
            ShowScrollBar(host.Handle, SB_VERT, false);
        }

        Color TrackColor
        {
            get { return _onCard ? T.Card : T.Card2; }
        }

        int TrackHeight
        {
            get { return Math.Max(4, Height - 6); }
        }

        int ThumbHeight
        {
            get
            {
                int track = TrackHeight;
                if (_total <= 0) return track;
                int th = (int)Math.Round(track * (double)_visible / Math.Max(1, _total));
                return Math.Max(26, Math.Min(track, th));
            }
        }

        int ThumbTop
        {
            get
            {
                int track = TrackHeight;
                int th = ThumbHeight;
                int range = Math.Max(0, track - th);
                if (_max <= 0 || range <= 0) return 3;
                double ratio = (double)_value / _max;
                if (ratio < 0) ratio = 0;
                if (ratio > 1) ratio = 1;
                return 3 + (int)Math.Round(range * ratio);
            }
        }

        public void RefreshFromHost()
        {
            if (_host == null || !_host.IsHandleCreated)
            {
                Visible = false;
                return;
            }

            var vs = _host.VerticalScroll;
            _total = vs.Maximum;
            _visible = Math.Max(1, vs.LargeChange);
            _value = vs.Value;
            _max = Math.Max(0, _total - _visible);
            if (_value < 0) _value = 0;
            if (_value > _max) _value = _max;

            Visible = _max > 0 && _host.Visible;
            Invalidate();
        }

        public void ScrollTo(int value)
        {
            if (_host == null || !_host.IsHandleCreated) return;
            RefreshFromHost();
            int target = Math.Max(0, Math.Min(_max, value));
            if (target != _value)
            {
                _host.AutoScrollPosition = new Point(0, target);
                _value = target;
            }
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RefreshFromHost();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!Visible) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var trackBrush = new SolidBrush(TrackColor))
                e.Graphics.FillRectangle(trackBrush, ClientRectangle);

            int th = ThumbHeight;
            int ty = ThumbTop;
            int w = (_hovering || _dragging) ? 7 : 5;
            int x = (Width - w) / 2;
            int alpha = _dragging ? 245 : (_hovering ? 220 : 170);

            using (var path = RoundRect(new Rectangle(x, ty, w, th), w / 2))
            using (var brush = new SolidBrush(Color.FromArgb(alpha, T.Dim)))
                e.Graphics.FillPath(brush, path);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovering = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovering = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            RefreshFromHost();
            int th = ThumbHeight;
            int ty = ThumbTop;
            if (e.Y >= ty && e.Y <= ty + th)
            {
                _dragging = true;
                _dragY = e.Y;
                _dragValue = _value;
                Capture = true;
            }
            else
            {
                ScrollTo(_value + (e.Y < ty ? -_visible : _visible));
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging) return;
            int track = TrackHeight;
            int th = ThumbHeight;
            int range = Math.Max(1, track - th);
            int delta = (int)Math.Round((e.Y - _dragY) * (double)_max / range);
            ScrollTo(_dragValue + delta);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
            Capture = false;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            var handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;
            RefreshFromHost();
            ScrollTo(_value - (e.Delta / 120) * 3);
        }

        void OnHostChanged(object sender, EventArgs e)
        {
            RefreshFromHost();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _host != null)
            {
                _host.Scroll -= OnHostChanged;
                _host.Resize -= OnHostChanged;
                _host.VisibleChanged -= OnHostChanged;
                _host.HandleCreated -= OnHostChanged;
            }
            base.Dispose(disposing);
        }

        static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = Math.Max(1, radius * 2);
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}

namespace Vela
{
    /// <summary>
    /// 贴在 ListView 右侧的极简滚动条。原生滚动条隐藏，滚动仍走 ListView.TopItem。
    /// </summary>
    sealed class MiniListScroll : Control
    {
        readonly ListView _lv;
        readonly bool _onCard;
        bool _hovering;
        bool _dragging;
        int _dragY;
        int _dragFirst;
        int _total;
        int _first;
        int _visible = 1;
        int _max;
        LvScrollHook _hook;

        const int SB_HORZ = 0;
        const int SB_VERT = 1;

        [DllImport("user32.dll")]
        static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

        public MiniListScroll(ListView lv, bool onCard)
        {
            _lv = lv;
            _onCard = onCard;
            Width = 12;
            BackColor = onCard ? T.Card : T.Card2;
            Cursor = Cursors.Hand;
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            if (_lv != null)
            {
                _lv.HandleCreated += OnListChanged;
                _lv.Resize += OnListChanged;
                _lv.VisibleChanged += OnListChanged;
                _lv.MouseWheel += OnListWheel;
                _lv.KeyUp += OnListKeyUp;
            }
        }

        Color TrackColor
        {
            get { return _onCard ? T.Card : T.Card2; }
        }

        int TrackHeight
        {
            get { return Math.Max(4, Height - 6); }
        }

        int ThumbHeight
        {
            get
            {
                int track = TrackHeight;
                if (_total <= 0) return track;
                int th = (int)Math.Round(track * (double)_visible / Math.Max(1, _total));
                return Math.Max(26, Math.Min(track, th));
            }
        }

        int ThumbTop
        {
            get
            {
                int track = TrackHeight;
                int th = ThumbHeight;
                int range = Math.Max(0, track - th);
                if (_max <= 0 || range <= 0) return 3;
                double ratio = (double)_first / _max;
                if (ratio < 0) ratio = 0;
                if (ratio > 1) ratio = 1;
                return 3 + (int)Math.Round(range * ratio);
            }
        }

        public void RefreshFromList()
        {
            if (_lv == null || !_lv.IsHandleCreated)
            {
                Visible = false;
                return;
            }

            ShowScrollBar(_lv.Handle, SB_HORZ, false);
            ShowScrollBar(_lv.Handle, SB_VERT, false);

            _total = _lv.Items.Count;
            int rowH = Math.Max(18, _lv.Font.Height + 8);
            int header = 0;
            if (_total > 0)
            {
                try
                {
                    var r = _lv.GetItemRect(0);
                    if (r.Height > 0) rowH = r.Height;
                    if (r.Top > 0) header = r.Top;
                }
                catch (Exception) { }
            }

            _visible = Math.Max(1, (_lv.ClientSize.Height - header) / Math.Max(1, rowH));
            _first = 0;
            try
            {
                if (_lv.TopItem != null) _first = _lv.TopItem.Index;
            }
            catch (Exception) { }
            _max = Math.Max(0, _total - _visible);
            if (_first > _max) _first = _max;

            Visible = _max > 0 && _lv.Visible;
            Invalidate();
        }

        public void ScrollTo(int first)
        {
            if (_lv == null || !_lv.IsHandleCreated) return;
            RefreshFromList();
            int target = Math.Max(0, Math.Min(_max, first));
            try
            {
                if (target < _lv.Items.Count) _lv.TopItem = _lv.Items[target];
            }
            catch (Exception) { }
            _first = target;
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            EnsureHook();
            RefreshFromList();
        }

        void EnsureHook()
        {
            if (_hook != null || _lv == null || !_lv.IsHandleCreated || !IsHandleCreated) return;
            _hook = new LvScrollHook { Changed = RefreshFromList };
            _hook.AssignHandle(_lv.Handle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!Visible) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var trackBrush = new SolidBrush(TrackColor))
                e.Graphics.FillRectangle(trackBrush, ClientRectangle);

            int th = ThumbHeight;
            int ty = ThumbTop;
            int w = (_hovering || _dragging) ? 7 : 5;
            int x = (Width - w) / 2;
            int alpha = _dragging ? 245 : (_hovering ? 220 : 170);

            using (var path = RoundRect(new Rectangle(x, ty, w, th), w / 2))
            using (var brush = new SolidBrush(Color.FromArgb(alpha, T.Dim)))
                e.Graphics.FillPath(brush, path);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovering = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovering = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            RefreshFromList();
            int th = ThumbHeight;
            int ty = ThumbTop;
            if (e.Y >= ty && e.Y <= ty + th)
            {
                _dragging = true;
                _dragY = e.Y;
                _dragFirst = _first;
                Capture = true;
            }
            else
            {
                ScrollTo(_first + (e.Y < ty ? -_visible : _visible));
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging) return;
            int track = TrackHeight;
            int th = ThumbHeight;
            int range = Math.Max(1, track - th);
            int delta = (int)Math.Round((e.Y - _dragY) * (double)_max / range);
            ScrollTo(_dragFirst + delta);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
            Capture = false;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            var handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;
            RefreshFromList();
            ScrollTo(_first - (e.Delta / 120) * 3);
        }

        void OnListChanged(object sender, EventArgs e)
        {
            EnsureHook();
            RefreshFromList();
        }

        void OnListKeyUp(object sender, KeyEventArgs e)
        {
            RefreshFromList();
        }

        void OnListWheel(object sender, MouseEventArgs e)
        {
            var handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;
            RefreshFromList();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _lv != null)
            {
                _lv.HandleCreated -= OnListChanged;
                _lv.Resize -= OnListChanged;
                _lv.VisibleChanged -= OnListChanged;
                _lv.MouseWheel -= OnListWheel;
                _lv.KeyUp -= OnListKeyUp;
                if (_hook != null) { _hook.ReleaseHandle(); _hook = null; }
            }
            base.Dispose(disposing);
        }

        static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = Math.Max(1, radius * 2);
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
