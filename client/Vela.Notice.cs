using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Vela
{
    // 托盘提示：自绘通知窗，避免 Windows Toast 使用旧的 AUMID 图标。
    sealed class NoticeForm : Form
    {
        readonly Action _restore;
        readonly Timer _life;
        readonly Timer _fade;
        readonly Rectangle _close;
        bool _hotClose;

        public NoticeForm(Action restore)
        {
            _restore = restore;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Width = 372;
            Height = 122;
            BackColor = T.Card;
            DoubleBuffered = true;
            Opacity = 0;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);

            _close = new Rectangle(Width - 34, 10, 24, 24);
            using (var p = T.Round(new Rectangle(0, 0, Width, Height), 12))
                Region = new Region(p);

            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(wa.Right - Width - 14, wa.Bottom - Height - 14);

            _life = new Timer { Interval = 4500 };
            _life.Tick += delegate { Close(); };
            _fade = new Timer { Interval = 15 };
            _fade.Tick += delegate
            {
                Opacity = Math.Min(1, Opacity + 0.14);
                if (Opacity >= 1) { _fade.Stop(); _life.Start(); }
            };
            Shown += delegate { _fade.Start(); };
            MouseEnter += delegate { _life.Stop(); };
            MouseLeave += delegate { _life.Start(); };
            Click += delegate { RestoreNow(); };
            MouseMove += NoticeForm_MouseMove;
        }

        void NoticeForm_MouseMove(object sender, MouseEventArgs e)
        {
            bool hot = _close.Contains(e.Location);
            if (hot != _hotClose) { _hotClose = hot; Cursor = hot ? Cursors.Hand : Cursors.Default; Invalidate(_close); }
        }

        void RestoreNow()
        {
            Close();
            if (_restore != null) _restore();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000; return cp; }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (_close.Contains(e.Location)) { Close(); return; }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(T.Card)) g.FillRectangle(b, ClientRectangle);
            using (var p = T.Round(new Rectangle(0, 0, Width - 1, Height - 1), 12))
            using (var pen = new Pen(T.Line))
                g.DrawPath(pen, p);

            using (var icon = T.AppLogo(48))
                g.DrawImage(icon, new Rectangle(16, 34, 48, 48));

            using (var f = T.FB(10.2f))
            using (var b = new SolidBrush(T.Text))
                g.DrawString("Vela 维拉", f, b, 74, 18);
            using (var f = T.F(9.2f))
            using (var b = new SolidBrush(T.Text))
                g.DrawString("Vela 仍在后台运行", f, b, 74, 45);
            using (var f = T.F(8.2f))
            using (var b = new SolidBrush(T.Dim))
                g.DrawString("双击托盘图标可恢复窗口，右键可选择退出。", f, b, 74, 70);

            if (_hotClose)
                using (var b = new SolidBrush(T.Hover))
                    using (var p = T.Round(_close, 7)) g.FillPath(b, p);
            using (var pen = new Pen(T.Dim, 1.4f))
            {
                g.DrawLine(pen, _close.Left + 8, _close.Top + 8, _close.Right - 8, _close.Bottom - 8);
                g.DrawLine(pen, _close.Right - 8, _close.Top + 8, _close.Left + 8, _close.Bottom - 8);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _life.Dispose();
            _fade.Dispose();
            base.OnFormClosed(e);
        }
    }
}
