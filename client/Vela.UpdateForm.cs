using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Vela
{
    /// <summary>带深色外壳的小窗口基类：无边框、可拖动、右上角关闭。</summary>
    internal class MiniForm : Form
    {
        protected string Head = "";
        protected Color Surface = Color.Empty;
        protected bool Pink;
        protected Panel Body;
        Button _close;

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        protected MiniForm(string title, int w, int h, bool pink = false)
        {
            Head = title;
            Text = title;
            Pink = pink;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = pink ? (T.Light ? Color.FromArgb(250, 233, 240) : Color.FromArgb(38, 31, 37)) : T.Bg;
            // 粉色底：退出/更新这两个「收尾类」弹窗用一种更柔和的浅粉；
            // 其余弹窗仍用普通卡片色。
            Surface = pink ? (T.Light ? Color.FromArgb(252, 237, 243) : Color.FromArgb(42, 34, 41)) : T.Card;
            ClientSize = new Size(w, h);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            DoubleBuffered = true;

            _close = new Button();
            _close.FlatStyle = FlatStyle.Flat;
            _close.FlatAppearance.BorderSize = 0;
            bool pinkLight = pink && T.Light;
            _close.BackColor = pink ? (pinkLight ? Color.FromArgb(243, 208, 222) : Color.FromArgb(38, 44, 58)) : Surface;
            _close.ForeColor = pink ? (pinkLight ? Color.FromArgb(122, 62, 84) : Color.FromArgb(228, 232, 240)) : T.Sub;
            _close.Font = new Font(T.IconFont, 9f);
            _close.Text = "\uE711";
            _close.Bounds = new Rectangle(w - 42, 10, 30, 26);
            _close.Cursor = Cursors.Hand;
            _close.Click += delegate { Close(); };
            Controls.Add(_close);

            Body = new Panel();
            Body.BackColor = Surface;
            Body.Bounds = new Rectangle(0, 44, w, h - 44);
            Controls.Add(Body);

            MouseDown += delegate (object s, MouseEventArgs e) { DragWindow(e); };
            Body.MouseDown += delegate (object s, MouseEventArgs e) { DragWindow(e); };

            try { Icon = Owner != null ? Owner.Icon : T.AppIcon(); } catch (Exception) { }

            int rad = 8;
            var rr = new Rectangle(0, 0, w, h);
            using (var path = new GraphicsPath())
            {
                path.AddArc(rr.X, rr.Y, rad * 2, rad * 2, 180, 90);
                path.AddArc(rr.Right - rad * 2, rr.Y, rad * 2, rad * 2, 270, 90);
                path.AddArc(rr.Right - rad * 2, rr.Bottom - rad * 2, rad * 2, rad * 2, 0, 90);
                path.AddArc(rr.X, rr.Bottom - rad * 2, rad * 2, rad * 2, 90, 90);
                path.CloseFigure();
                Region = new Region(path);
            }
        }

        /// <summary>弹窗正文的星海底：极淡渐变 + 稀疏星点，保持文字可读。</summary>
        void DialogBodyPaint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = Body.ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;
            Color top = Pink ? (T.Light ? Color.FromArgb(252, 246, 250) : Color.FromArgb(40, 34, 45))
                             : (T.Light ? Color.FromArgb(249, 251, 255) : Color.FromArgb(14, 19, 31));
            Color bottom = T.Light ? Color.FromArgb(236, 242, 252) : T.Mix(top, Color.Black, 0.18f);
            using (var lg = new System.Drawing.Drawing2D.LinearGradientBrush(
                new Rectangle(0, 0, Math.Max(1, r.Width), Math.Max(1, r.Height)), top, bottom, 90f))
                g.FillRectangle(lg, r);
            int stars = T.Light ? 16 : 24;
            for (int i = 0; i < stars; i++)
            {
                int x = (i * 137 + 23) % Math.Max(1, r.Width);
                int y = (i * 83 + 17) % Math.Max(1, r.Height);
                int a = T.Light ? 18 : 34;
                using (var b = new SolidBrush(Color.FromArgb(a, T.Light ? T.Accent : Color.White)))
                    g.FillEllipse(b, x, y, i % 5 == 0 ? 2 : 1, i % 5 == 0 ? 2 : 1);
            }
        }

        void DragWindow(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(Surface)) g.FillRectangle(b, ClientRectangle);

            if (Pink)
            {
                // 顶部条：深色「半透明的玻璃感」——不可能真透明到桌面，
                // 所以用暗色渐变 + 顶部高光 + 底缘细线，做出玻璃面板的观感。
                var head = new Rectangle(0, 0, Width, 44);
                if (T.Light)
                {
                    // 浅色：比正文的浅粉再深一档的玫瑰粉，作为「有色头带」而不是深灰条
                    using (var lg = new LinearGradientBrush(head,
                               Color.FromArgb(246, 219, 231), Color.FromArgb(236, 197, 214), 90f))
                        g.FillRectangle(lg, head);
                    using (var hl = new SolidBrush(Color.FromArgb(120, 255, 255, 255)))
                        g.FillRectangle(hl, 0, 0, Width, 1);
                    using (var line = new Pen(Color.FromArgb(150, 214, 168, 189)))
                        g.DrawLine(line, 0, 43, Width, 43);
                    using (var b = new SolidBrush(Color.FromArgb(112, 54, 76)))
                        g.DrawString(Head, T.FB(11f), b, new PointF(18, 13));
                }
                else
                {
                    using (var lg = new LinearGradientBrush(head,
                               Color.FromArgb(30, 35, 47), Color.FromArgb(44, 51, 68), 90f))
                        g.FillRectangle(lg, head);
                    using (var hl = new SolidBrush(Color.FromArgb(46, 255, 255, 255)))
                        g.FillRectangle(hl, 0, 0, Width, 1);
                    using (var line = new Pen(Color.FromArgb(60, 255, 255, 255)))
                        g.DrawLine(line, 0, 43, Width, 43);
                    using (var b = new SolidBrush(Color.FromArgb(240, 244, 250)))
                        g.DrawString(Head, T.FB(11f), b, new PointF(18, 13));
                }
                using (var b = new SolidBrush(T.Accent2)) g.FillRectangle(b, 8, 15, 3, 14);
            }
            else
            {
                using (var pen = new Pen(T.Line)) g.DrawLine(pen, 0, 43, Width, 43);
                using (var b = new SolidBrush(T.Text)) g.DrawString(Head, T.FB(11f), b, new PointF(18, 13));
                using (var b = new SolidBrush(T.Accent2)) g.FillRectangle(b, 8, 15, 3, 14);
            }
        }
    }

    /// <summary>深色自绘勾选框（系统 CheckBox 在深色主题里是白块）。</summary>
    internal class Tick : Control
    {
        bool _on;
        public event EventHandler Changed;

        public Tick()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Font = T.F(8.8f);
            ForeColor = T.Dim;
            Cursor = Cursors.Hand;
            Height = 20;
        }

        public bool Checked
        {
            get { return _on; }
            set { _on = value; Invalidate(); }
        }

        protected override void OnClick(EventArgs e)
        {
            _on = !_on;
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);                       // 先铺底色，避免残影
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new Rectangle(0, 2, 15, 15);
            Color boxFill = _on ? T.Accent : (T.Light ? Color.FromArgb(233, 237, 246) : T.Card2);
            using (var path = T.Round(box, 4))
            {
                using (var b = new SolidBrush(boxFill)) g.FillPath(b, path);
                using (var p = new Pen(_on ? T.Accent : T.Line)) g.DrawPath(p, path);
            }
            if (_on)
            {
                using (var p = new Pen(Color.White, 1.8f))
                {
                    g.DrawLine(p, box.X + 3.5f, box.Y + 8f, box.X + 6.5f, box.Y + 11f);
                    g.DrawLine(p, box.X + 6.5f, box.Y + 11f, box.X + 11.5f, box.Y + 4.5f);
                }
            }
            using (var b = new SolidBrush(ForeColor))
                g.DrawString(Text, Font, b, new PointF(22, 2));
        }
    }

    /// <summary>发现新版本时的弹窗：立即更新 / 稍后提醒 / 暂不更新 + 本版本不再提醒。</summary>
    internal class UpdateForm : MiniForm
    {
        public bool WantsUpdate;
        public bool Suppress;

        Tick _chk;

        public UpdateForm(UpdateInfo info, bool manual)
            : base("发现新版本", 520, 380, true)
        {
            var lbl = new Label();
            lbl.AutoSize = false;
            lbl.Bounds = new Rectangle(20, 8, 480, 52);
            lbl.Font = T.F(9.2f);
            lbl.ForeColor = T.Sub;
            lbl.Text = "当前版本 v" + Brand.Version + "，可更新至 v" + info.Version + "。\r\n" +
                       (manual ? "更新完成后程序会自动重启，配置与版本库都会保留。"
                               : "点「稍后提醒」下次启动会再说一次；勾选下面的选项可跳过这个版本。");
            Body.Controls.Add(lbl);

            var card = new Card();
            card.Bounds = new Rectangle(20, 62, 480, 224);
            card.Title = "更新内容";
            card.Hint = "来自发布说明";
            Body.Controls.Add(card);

            var box = new TextBox();
            box.Multiline = true;
            box.ReadOnly = true;
            box.ScrollBars = ScrollBars.None;
            box.BorderStyle = BorderStyle.None;
            box.BackColor = T.Light ? T.Card2 : T.Card;
            box.ForeColor = T.Text;
            box.Font = new Font(T.MonoFont, 8.8f);
            box.Bounds = new Rectangle(16, 56, 436, 156);
            box.Text = string.IsNullOrEmpty(info.Notes) ? "（该版本没有提供说明）" : info.Notes;
            card.Controls.Add(box);
            var rail = new MiniScroll(box, !T.Light) { Bounds = new Rectangle(452, 58, 12, 152) };
            card.Controls.Add(rail);
            rail.BringToFront();

            _chk = new Tick();
            _chk.Text = "本版本不再提醒";
            _chk.BackColor = Body.BackColor;   // 跟随弹窗底色（粉/梅子），不能再写死卡片色
            _chk.Bounds = new Rectangle(22, 297, 200, 20);
            Body.Controls.Add(_chk);

            var btnNow = new Btn();
            btnNow.Text = "立即更新";
            btnNow.Kind = Btn.Style.Primary;
            btnNow.Bounds = new Rectangle(250, 291, 108, 34);
            btnNow.Click += delegate { WantsUpdate = true; Suppress = _chk.Checked; Finish(); };
            Body.Controls.Add(btnNow);

            var btnLater = new Btn();
            btnLater.Text = "稍后提醒";
            btnLater.Kind = Btn.Style.Soft;
            btnLater.Bounds = new Rectangle(366, 291, 82, 34);
            btnLater.Click += delegate { WantsUpdate = false; Suppress = _chk.Checked; Finish(); };
            Body.Controls.Add(btnLater);

            var btnSkip = new Btn();
            btnSkip.Text = "暂不更新";
            btnSkip.Kind = Btn.Style.Ghost;
            btnSkip.Bounds = new Rectangle(456, 291, 48, 34);
            btnSkip.Click += delegate { WantsUpdate = false; Suppress = _chk.Checked; Finish(); };
            Body.Controls.Add(btnSkip);

            AcceptButton = null;
        }

        void Finish()
        {
            DialogResult = WantsUpdate ? DialogResult.OK : DialogResult.Cancel;
            Close();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // 目标窗口比按钮更宽，最后那个按钮实际放不下，改成三按钮并排紧凑布局
            Relayout();
        }

        void Relayout()
        {
            int w = ClientSize.Width;
            var btns = new List<Control>();
            foreach (Control c in Body.Controls)
                if (c is Btn) btns.Add(c);
            int total = 108 + 8 + 82 + 8 + 74;
            int x = w - 20 - total;
            btns[0].Bounds = new Rectangle(x, 291, 108, 34);
            btns[1].Bounds = new Rectangle(x + 116, 291, 82, 34);
            btns[2].Bounds = new Rectangle(x + 206, 291, 74, 34);
        }
    }

    /// <summary>下载进度窗口（无取消，避免半截文件；超时会自动失败）。</summary>
    internal class DownloadForm : MiniForm
    {
        readonly Label _lbl;
        long _got, _total;

        public DownloadForm(string version)
            : base("正在下载 v" + version, 460, 150, true)
        {
            _lbl = new Label();
            _lbl.AutoSize = false;
            _lbl.Bounds = new Rectangle(20, 26, 420, 22);
            _lbl.Font = T.F(9f);
            _lbl.ForeColor = T.Sub;
            _lbl.Text = "准备中…";
            Body.Controls.Add(_lbl);
        }

        public void SetProgress(long got, long total)
        {
            try
            {
                lock (this)
                {
                    _got = got;
                    _total = total;
                }
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke((MethodInvoker)delegate { Invalidate(); UpdateLabel(); });
            }
            catch (Exception) { }
        }

        void UpdateLabel()
        {
            string t = TransferItem.Fmt(_got);
            string s = _total > 0 ? (t + " / " + TransferItem.Fmt(_total)) : t;
            _lbl.Text = "已下载 " + s;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var track = new Rectangle(20, 60, 420, 8);
            using (var path = T.Round(track, 4)) using (var b = new SolidBrush(T.Light ? Color.FromArgb(244, 214, 226) : Color.FromArgb(58, 48, 56))) g.FillPath(b, path);
            double p = 0;
            lock (this) p = _total > 0 ? Math.Min(1.0, (double)_got / _total) : 0;
            if (p > 0.01)
            {
                var fill = new Rectangle(20, 60, Math.Max(4, (int)(420 * p)), 8);
                using (var path = T.Round(fill, 4)) using (var b = new SolidBrush(T.Accent)) g.FillPath(b, path);
            }
            using (var b = new SolidBrush(T.Light ? T.Sub : Color.FromArgb(198, 186, 196)))
                g.DrawString("下载完成后会自动校验 SHA-256，再替换程序并重启。", T.F(8.2f), b, new PointF(20, 76));
        }
    }

    /// <summary>历史版本（可回退）窗口。</summary>
    internal class VersionsForm : MiniForm
    {
        ListView _lv;
        List<VersionEntry> _items = new List<VersionEntry>();
        Label _hint;
        Label _empty;

        MiniListScroll _lvScroll;

        public VersionsForm()
            : base("历史版本", 640, 420)
        {
            _hint = new Label();
            _hint.AutoSize = false;
            _hint.Bounds = new Rectangle(20, 6, 600, 36);
            _hint.Font = T.F(8.8f);
            _hint.ForeColor = T.Dim;
            _hint.Text = "每次更新前都会自动把旧版本存进版本库（默认保留最近 " + VersionStore.Keep +
                         " 个）。回退会用选中的版本替换当前程序并重启，配置与虚拟网卡设置不受影响。";
            Body.Controls.Add(_hint);

            _lv = new ListView();
            _lv.Bounds = new Rectangle(20, 48, 600, 264);
            _lv.View = View.Details;
            _lv.FullRowSelect = true;
            _lv.MultiSelect = false;
            _lv.HideSelection = false;
            _lv.BorderStyle = BorderStyle.None;
            _lv.BackColor = T.Card;
            _lv.ForeColor = T.Text;
            _lv.Font = T.F(8.8f);
            _lv.OwnerDraw = true;
            _lv.Columns.Add("版本", 150);
            _lv.Columns.Add("保存时间", 150);
            _lv.Columns.Add("来源", 150);
            _lv.Columns.Add("大小", 100);
            _lv.Columns.Add("", 50);
            _lv.DrawColumnHeader += delegate (object s, DrawListViewColumnHeaderEventArgs e)
            {
                using (var b = new SolidBrush(T.Card2)) e.Graphics.FillRectangle(b, e.Bounds);
                using (var b = new SolidBrush(T.Sub)) e.Graphics.DrawString(e.Header.Text, T.F(8.6f), b, e.Bounds.X + 8, e.Bounds.Y + 6);
                using (var p = new Pen(T.Line)) e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            };
            _lv.DrawItem += delegate (object s, DrawListViewItemEventArgs e) { e.DrawDefault = false; };
            _lv.DrawSubItem += delegate (object s, DrawListViewSubItemEventArgs e)
            {
                var e0 = e.Item.Tag as VersionEntry;
                Color bg = e.Item.Selected ? Color.FromArgb(46, 94, 138, 255) : (e.ItemIndex % 2 == 0 ? T.Card : T.Card2);
                using (var b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.Bounds);
                bool cur = e0 != null && e0.Version == Brand.Version;
                Color fg = e.ColumnIndex == 0 ? (cur ? T.Ok : T.Text) : T.Sub;
                using (var b = new SolidBrush(fg)) e.Graphics.DrawString(e.SubItem.Text, T.F(8.8f), b, e.Bounds.X + 8, e.Bounds.Y + 6);
            };
            Body.Controls.Add(_lv);
            _lvScroll = new MiniListScroll(_lv, true) { Bounds = new Rectangle(20 + 600 - 12, 74, 12, 238) };
            Body.Controls.Add(_lvScroll);
            _lvScroll.BringToFront();
            Body.Paint += delegate (object s2, PaintEventArgs e2)
            {
                if (_items != null && _items.Count > 0) return;
                var g = e2.Graphics;
                using (var b1 = new SolidBrush(T.Card))
                    g.FillRectangle(b1, new Rectangle(20, 30, 600, 264));
                using (var b2 = new SolidBrush(T.Dim))
                {
                    g.DrawString("还没有历史版本。", T.F(9.4f), b2, new PointF(36, 106));
                    g.DrawString("升级一次之后，旧版本会自动出现在这里，可随时回退。", T.F(8.8f), b2, new PointF(36, 132));
                }
            };

            _empty = new Label();
            _empty.AutoSize = false;
            _empty.Bounds = new Rectangle(32, 96, 560, 40);
            _empty.Font = T.F(8.8f);
            _empty.ForeColor = T.Dim;
            _empty.BackColor = T.Card;
            _empty.Text = "还没有历史版本。\r\n升级一次之后，旧版本会自动出现在这里，可随时回退。";


            var btnBack = new Btn();
            btnBack.Text = "回退到此版本";
            btnBack.Kind = Btn.Style.Primary;
            btnBack.Bounds = new Rectangle(20, 324, 132, 34);
            btnBack.Click += delegate { Rollback(); };
            Body.Controls.Add(btnBack);

            var btnOpen = new Btn();
            btnOpen.Text = "打开版本目录";
            btnOpen.Kind = Btn.Style.Soft;
            btnOpen.Bounds = new Rectangle(160, 324, 116, 34);
            btnOpen.Click += delegate
            {
                try { Process.Start("explorer.exe", "\"" + Paths.VersionsDir() + "\""); } catch (Exception) { }
            };
            Body.Controls.Add(btnOpen);

            var btnRefresh = new Btn();
            btnRefresh.Text = "刷新";
            btnRefresh.Kind = Btn.Style.Ghost;
            btnRefresh.Bounds = new Rectangle(284, 324, 62, 34);
            btnRefresh.Click += delegate { Reload(); };
            Body.Controls.Add(btnRefresh);

            var btnClose = new Btn();
            btnClose.Text = "关闭";
            btnClose.Kind = Btn.Style.Ghost;
            btnClose.Bounds = new Rectangle(548, 324, 72, 34);
            btnClose.Click += delegate { Close(); };
            Body.Controls.Add(btnClose);

            Reload();
        }

        void Reload()
        {
            _items = VersionStore.List();
            _lv.Items.Clear();
            foreach (var e in _items)
            {
                var it = new ListViewItem(e.Version);
                it.SubItems.Add(e.InstalledAt);
                it.SubItems.Add(e.Source);
                it.SubItems.Add(e.SizeText);
                it.Tag = e;
                _lv.Items.Add(it);
            }
            _lv.Visible = _items.Count > 0;
            if (_lvScroll != null) _lvScroll.RefreshFromList();
            Body.Invalidate();
        }

        void Rollback()
        {
            if (_lv.SelectedItems.Count == 0) return;
            var e = _lv.SelectedItems[0].Tag as VersionEntry;
            if (e == null) return;
            if (e.Version == Brand.Version)
            {
                MessageBox.Show(this, "这就是当前正在运行的版本。", "历史版本");
                return;
            }
            if (MessageBox.Show(this, "确定回退到 v" + e.Version + " 吗？\r\n程序会关闭并用该版本重新启动。",
                    "回退版本", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            string err;
            if (!VersionStore.Activate(e.Version, out err))
                MessageBox.Show(this, "回退失败：" + err, "历史版本");
        }
    }
}
