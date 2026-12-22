using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Vela
{
    // ======================================================================== 主题
    static class T
    {
        public static bool Light;
        public static Color Bg, Nav, Card, Card2, Line, Text, Sub, Dim;
        public static Color Accent, Accent2, Ok, Warn, Bad, Soft, Hover, Input, CapHover, CapClose, SelBg, SelFg, SelLine, Bar, Cyan, Violet, Pink, Gold;

        static T() { Apply(false); }

        public static void Apply(bool light)
        {
            Light = light;
            if (light)
            {
                Bg = Color.FromArgb(238, 242, 250);
                Nav = Color.FromArgb(255, 255, 255);
                Card = Color.FromArgb(255, 255, 255);
                Card2 = Color.FromArgb(242, 245, 252);
                Line = Color.FromArgb(219, 226, 240);
                Text = Color.FromArgb(24, 31, 48);
                Sub = Color.FromArgb(84, 96, 120);
                Dim = Color.FromArgb(136, 147, 170);
                Accent = Color.FromArgb(215, 124, 156);
                Accent2 = Color.FromArgb(93, 138, 194);
                Ok = Color.FromArgb(30, 150, 108);
                Warn = Color.FromArgb(184, 126, 24);
                Bad = Color.FromArgb(206, 72, 88);
                Soft = Color.FromArgb(235, 240, 249);
                Hover = Color.FromArgb(226, 233, 245);
                Input = Color.FromArgb(247, 250, 255);
                Bar = Color.FromArgb(232, 237, 247);
                Cyan = Color.FromArgb(41, 153, 180);
                Violet = Color.FromArgb(124, 107, 214);
                Pink = Color.FromArgb(215, 124, 156);
                Gold = Color.FromArgb(185, 137, 53);
                SelBg = Color.FromArgb(223, 233, 255);
                SelFg = Color.FromArgb(40, 78, 190);
                SelLine = Color.FromArgb(140, 170, 240);
                CapHover = Color.FromArgb(228, 232, 242);
                CapClose = Color.FromArgb(196, 43, 28);
            }
            else
            {
                Bg = Color.FromArgb(5, 7, 15);
                Nav = Color.FromArgb(8, 11, 20);
                Card = Color.FromArgb(18, 23, 36);
                Card2 = Color.FromArgb(12, 17, 28);
                Line = Color.FromArgb(34, 43, 64);
                Text = Color.FromArgb(233, 237, 247);
                Sub = Color.FromArgb(154, 166, 192);
                Dim = Color.FromArgb(107, 119, 148);
                Accent = Color.FromArgb(224, 143, 174);
                Accent2 = Color.FromArgb(127, 166, 217);
                Ok = Color.FromArgb(91, 214, 166);
                Warn = Color.FromArgb(240, 201, 135);
                Bad = Color.FromArgb(242, 122, 138);
                Soft = Color.FromArgb(28, 36, 56);
                Hover = Color.FromArgb(32, 42, 64);
                Input = Color.FromArgb(15, 20, 33);
                Bar = Color.FromArgb(8, 12, 22);
                Cyan = Color.FromArgb(127, 224, 240);
                Violet = Color.FromArgb(169, 156, 255);
                Pink = Color.FromArgb(224, 143, 174);
                Gold = Color.FromArgb(240, 201, 135);
                SelBg = Color.FromArgb(48, 70, 122);
                SelFg = Color.FromArgb(230, 238, 255);
                SelLine = Color.FromArgb(96, 132, 214);
                CapHover = Color.FromArgb(40, 45, 58);
                CapClose = Color.FromArgb(196, 43, 28);
            }
        }

        public const string UiFont = "Microsoft YaHei UI";
        public const string IconFont = "Segoe MDL2 Assets";
        public const string MonoFont = "Consolas";

        public static Font F(float size) { return new Font(UiFont, size); }
        public static Font FB(float size) { return new Font(UiFont, size, FontStyle.Bold); }
        public static Font Ico(float size) { return new Font(IconFont, size); }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool DestroyIcon(IntPtr hIcon);

        // 优先使用 exe 内嵌图标（与资源管理器显示一致），失败再回退到自绘
        public static Icon AppIcon()
        {
            try
            {
                var ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ic != null) return ic;
            }
            catch { }
            return MakeAppIcon();
        }

        public static Icon MakeAppIcon()
        {
            using (var bmp = new Bitmap(64, 64))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    var lg = AppLogoFit(64);
                    if (lg != null) g.DrawImageUnscaled(lg, 0, 0);
                    else
                    {
                        using (var br = new LinearGradientBrush(new Rectangle(0, 0, 64, 64), Accent, Accent2, 45f))
                            g.FillEllipse(br, 1, 1, 62, 62);
                    }
                }
                IntPtr h = bmp.GetHicon();
                try { return (Icon)Icon.FromHandle(h).Clone(); }
                finally { DestroyIcon(h); }
            }
        }

        static Icon _appIco;

        // 应用图标：从 exe 内嵌资源里按目标尺寸取，避免小图放大糊掉
        // 按内容裁掉透明留白再铺满目标尺寸（关于页那种大图标用）
        public static Bitmap AppLogoFit(int size)
        {
            try
            {
                using (var big = AppLogo(128))
                {
                    int x0 = 128, y0 = 128, x1 = -1, y1 = -1;
                    for (int y = 0; y < 128; y++)
                        for (int x = 0; x < 128; x++)
                            if (big.GetPixel(x, y).A > 8)
                            {
                                if (x < x0) x0 = x; if (y < y0) y0 = y;
                                if (x > x1) x1 = x; if (y > y1) y1 = y;
                            }
                    if (x1 < 0) return AppLogo(size);
                    var src = new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
                    float k = (float)size / Math.Max(1, src.Height);   // 宽图优先铺满高度，两侧裁切，视觉最满   // 放大 45%，让团子更贴近方框
                    int w = (int)(src.Width * k), h = (int)(src.Height * k);
                    var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.Clear(Color.Transparent);
                        g.DrawImage(big, new Rectangle((size - w) / 2, (size - h) / 2, w, h), src, GraphicsUnit.Pixel);
                    }
                    return bmp;
                }
            }
            catch (Exception) { return AppLogo(size); }
        }

        // 标题栏用的字体：幼圆优先，缺失则微软雅黑（都拿不到再退回默认）
        // ------------------------------------------------------------ 双色标题
        public class BrandTitle : Control
        {
            public Font TitleF;
            public Color C1 = Color.FromArgb(0xE0, 0x8F, 0xAE), C2 = Color.FromArgb(0x7F, 0xA6, 0xD9);
            public string T1 = "Ve", T2 = "la";
            public Action<MouseEventArgs> OnDrag;
            public Action OnDbl;

            public BrandTitle()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
                Cursor = Cursors.Default;
            }

            SizeF Measure(Graphics g, string t)
            {
                var fmt = StringFormat.GenericTypographic;
                fmt.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
                return g.MeasureString(t, TitleF, new PointF(0, 0), fmt);
            }

            public void AutoFit()
            {
                using (var g = CreateGraphics())
                {
                    var a = Measure(g, T1); var b = Measure(g, T2);
                    Width = (int)Math.Ceiling(a.Width + b.Width) + 1;
                    Height = (int)Math.Ceiling(Math.Max(a.Height, b.Height));
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {

                var g = e.Graphics;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                var fmt = StringFormat.GenericTypographic;
                fmt.FormatFlags |= StringFormatFlags.NoWrap;
                var a = Measure(g, T1);
                using (var b1 = new SolidBrush(C1)) g.DrawString(T1, TitleF, b1, 0, 0, fmt);
                using (var b2 = new SolidBrush(C2)) g.DrawString(T2, TitleF, b2, a.Width - 2f, 0, fmt);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (OnDrag != null) OnDrag(e);
                base.OnMouseDown(e);
            }

            protected override void OnMouseDoubleClick(MouseEventArgs e)
            {
                if (OnDbl != null) OnDbl();
                base.OnMouseDoubleClick(e);
            }
        }

        static System.Drawing.Text.PrivateFontCollection _pfc;

        static System.Drawing.Text.PrivateFontCollection _pfcHupo;

        // 华文琥珀：同样走字体文件，避免 GDI 粗体回退
        public static Font HupoFont(float size)
        {
            try
            {
                if (_pfcHupo == null)
                {
                    var dir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
                    foreach (var n in new[] { "STHUPO.TTF", "sthupo.ttf", "STHUPO.TTC" })
                    {
                        var p = System.IO.Path.Combine(dir, n);
                        if (!System.IO.File.Exists(p)) continue;
                        _pfcHupo = new System.Drawing.Text.PrivateFontCollection();
                        _pfcHupo.AddFontFile(p);
                        if (_pfcHupo.Families.Length == 0) { _pfcHupo.Dispose(); _pfcHupo = null; }
                        break;
                    }
                }
                if (_pfcHupo != null && _pfcHupo.Families.Length > 0)
                    return new Font(_pfcHupo.Families[0], size, FontStyle.Regular);
            }
            catch (Exception) { }
            return TitleFont(size);
        }

        public static Font TitleFont(float size)
        {
            // 直接加载 simyou.ttf，避免 GDI 把 "YouYuan" 悄悄回退成宋体
            try
            {
                if (_pfc == null)
                {
                    var dir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
                    foreach (var n in new[] { "simyou.ttf", "SIMYOU.TTF" })
                    {
                        var p = System.IO.Path.Combine(dir, n);
                        if (!System.IO.File.Exists(p)) continue;
                        _pfc = new System.Drawing.Text.PrivateFontCollection();
                        _pfc.AddFontFile(p);
                        if (_pfc.Families.Length == 0) { _pfc.Dispose(); _pfc = null; }
                        break;
                    }
                }
                if (_pfc != null && _pfc.Families.Length > 0)
                    return new Font(_pfc.Families[0], size, FontStyle.Bold);
            }
            catch (Exception) { }
            try { return new Font("微软雅黑", size, FontStyle.Bold); } catch (Exception) { }
            return FB(size);
        }

        public static Bitmap AppLogo(int size)
        {
            try
            {
                if (_appIco == null)
                    _appIco = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                using (var scaled = new Icon(_appIco, size, size))
                    return scaled.ToBitmap();
            }
            catch (Exception) { return null; }
        }

        public static GraphicsPath Round(Rectangle r, int rad)
        {
            var p = new GraphicsPath();
            if (rad <= 0) { p.AddRectangle(r); return p; }
            int d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, Rectangle r, int rad, Color c)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Round(r, rad))
            using (var b = new SolidBrush(c)) g.FillPath(b, path);
        }

        public static void FillGrad(Graphics g, Rectangle r, int rad, Color c1, Color c2)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Round(r, rad))
            using (var b = new LinearGradientBrush(r, c1, c2, LinearGradientMode.Horizontal)) g.FillPath(b, path);
        }

        public static void Stroke(Graphics g, Rectangle r, int rad, Color c)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Round(r, rad))
            using (var p = new Pen(c, 1f)) g.DrawPath(p, path);
        }

        /// <summary>向上找到第一个不透明的背景色，避免透明父级把圆角外画成黑色。</summary>
        public static Color SolidBack(Control c)
        {
            while (c != null)
            {
                var card = c as Card;
                if (card != null) return card.FillColor.HasValue ? card.FillColor.Value : T.Card;
                Color bc = c.BackColor;
                if (bc.A == 255) return bc;
                c = c.Parent;
            }
            return T.Bg;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }
    }

    // ======================================================================== 卡片
    class Card : Panel
    {
        public int Radius = 14;
        public string Title = "";
        public string Hint = "";
        public Color? FillColor { get; set; }
        public Color? BorderColor;
        public Color Back = Color.Empty;   // 圆角外的底色；留空则自动取父容器背景
        public bool Lift;                  // 允许「悬停浮起」的立体反馈
        public bool ClampBottom;           // 画之前把自己压回父容器的可见范围，避免底部压到外框
        public Color LiftTint = Color.Empty;
        public Color RailColor = Color.Empty;   // 左侧 2px 状态条；空 = 不画
        public bool RestShadow = true;          // 静止时的微投影；logo 等不需要
        public bool NoHighlight;                // 不画顶部 1px 内高光（logo 卡等）
        public int IconKind;                    // 0 = 无，1 = 时钟，2 = 帮助

        float _z;                          // 0 = 平放，1 = 浮起
        int _target;
        System.Windows.Forms.Timer _zt;

        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            if (!Lift || e.Control == null) return;
            e.Control.MouseEnter += delegate { RunAnim(1); };
            e.Control.MouseLeave += delegate { RunAnim(0); };
            e.Control.Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { RunAnim(1); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { RunAnim(0); base.OnMouseLeave(e); }

        void RunAnim(int target)
        {
            if (!Lift) return;
            _target = target;
            if (_zt == null)
            {
                _zt = new System.Windows.Forms.Timer { Interval = 16 };
                _zt.Tick += delegate
                {
                    float d = _target - _z;
                    if (Math.Abs(d) < 0.02f) { _z = _target; _zt.Stop(); }
                    else _z += d * 0.30f;
                    Invalidate(true);
                    if (Parent != null)
                        Parent.Invalidate(new Rectangle(Left - 4, Math.Max(0, Top + Height - 2), Width + 8, 18));
                };
            }
            if (!_zt.Enabled) _zt.Start();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if (Back.IsEmpty) base.OnPaintBackground(e);
            else g.Clear(Back);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color face = FillColor.HasValue ? FillColor.Value : T.Card;
            Color line = BorderColor.HasValue ? BorderColor.Value : T.Line;

            if (_z > 0.01f)
            {
                // 投影交给父容器画（自己画会被控件边界裁成一条灰带）
                face = T.Mix(face, Color.White, (T.Light ? 0.04f : 0.09f) * _z);
                line = T.Mix(line, LiftTint.IsEmpty ? T.Accent : LiftTint, (T.Light ? 0.62f : 0.40f) * _z);
            }

            // 极淡的竖向渐变：顶部干净、底部略沉，卡面不再是一块纯色
            using (var path = T.Round(r, Radius))
            {
                if (FillColor.HasValue)
                {
                    using (var b = new SolidBrush(face)) g.FillPath(b, path);
                }
                else
                {
                    Color bottom = T.Light ? T.Mix(face, T.Bg, 0.16f) : T.Mix(face, Color.Black, 0.14f);
                    int alpha = 255;
                    Color topC = Color.FromArgb(alpha, face);
                    Color botC = Color.FromArgb(Math.Max(180, alpha - 10), bottom);
                    using (var lg = new System.Drawing.Drawing2D.LinearGradientBrush(
                        new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)), topC, botC, 90f))
                        g.FillPath(lg, path);
                }
            }

            // 顶部 1px 内高光 + 底部 1px 内阴影，厚度感来自这两条线，不改色阶
            if (!NoHighlight)
            using (var p = new Pen(Color.FromArgb(T.Light ? 105 : 38, 255, 255, 255), 1f))
                g.DrawLine(p, r.X + Radius, r.Y + 1, r.Right - Radius, r.Y + 1);
            using (var p = new Pen(Color.FromArgb(T.Light ? 11 : 34, 20, 30, 50), 1f))
                g.DrawLine(p, r.X + 14, r.Bottom - 1, r.Right - 14, r.Bottom - 1);

            T.Stroke(g, r, Radius, line);

            // 左侧状态条（2px，短于卡高，不贯穿到圆角）
            if (!RailColor.IsEmpty && Height > 44)
            {
                var rail = new Rectangle(1, 18, 2, Math.Max(8, Height - 36));
                using (var rp = T.Round(rail, 1))
                using (var b = new SolidBrush(Color.FromArgb(225, RailColor)))
                    g.FillPath(b, rp);
            }
        }

        /// <summary>0 = 平放，1 = 完全浮起。</summary>
        public float LiftAmount { get { return _z; } }

        /// <summary>由父容器调用，把投影画在卡片外面（父级坐标系）。</summary>
        public void PaintShadow(Graphics g)
        {
            Color ink = T.Light ? Color.FromArgb(60, 72, 96) : Color.Black;
            if (_z < 0.01f)
            {
                if (!RestShadow) return;
                // 静止微投影：只负责让卡从背景里“浮”出来一点，不抢内容
                var rr = new Rectangle(Left, Top + 2, Width, Height);
                T.Fill(g, rr, Radius + 1, Color.FromArgb(T.Light ? 9 : 20, ink));
                return;
            }

            float a = _z;
            int dy = (int)(1 + 5 * a);
            int baseAlpha = T.Light ? 28 : 92;
            for (int k = 1; k >= 0; k--)
            {
                int alpha = (int)((baseAlpha - k * 26) * a);
                if (alpha <= 0) continue;
                var rr = new Rectangle(Left - (k + 1) * 2, Top + dy + k, Width + (k + 1) * 4, Height + k * 2);
                T.Fill(g, rr, Radius + k * 2, Color.FromArgb(alpha, ink));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            // 兜底：不管布局何时跑，只要底部超出父容器，先把自己压回去再画
            if (ClampBottom && Parent != null)
            {
                int max = Parent.ClientSize.Height - Top - 10;
                if (max > 60 && Height > max)
                {
                    Height = max;       // 只收高度；是否显示由布局判断，避免这里藏了就再也不出现
                    Invalidate();
                }
            }
            base.OnPaint(e);
            if (Title.Length == 0) return;
            int tx = IconKind > 0 ? 54 : 18;
            if (IconKind > 0) DrawIconChip(e.Graphics);
            using (var f = T.FB(10.5f))
            using (var b = new SolidBrush(T.Text))
                e.Graphics.DrawString(Title, f, b, tx, 14);
            if (Hint.Length > 0)
                using (var f = T.F(8.5f))
                using (var b = new SolidBrush(T.Dim))
                    e.Graphics.DrawString(Hint, f, b, tx, 36);
        }

        void DrawIconChip(Graphics g)
        {
            var chip = new Rectangle(18, 14, 26, 26);
            using (var p = T.Round(chip, 9))
            using (var b = new SolidBrush(T.Mix(T.Card, T.Accent, T.Light ? 0.08f : 0.12f)))
                g.FillPath(b, p);
            using (var p = T.Round(chip, 9))
            using (var pen = new Pen(T.Mix(T.Card, T.Accent, T.Light ? 0.24f : 0.30f), 1f))
                g.DrawPath(pen, p);

            if (IconKind == 1)
            {
                using (var pen = new Pen(T.Accent, 1.5f))
                {
                    g.DrawEllipse(pen, 25, 21, 12, 12);
                    g.DrawLine(pen, 31, 24, 31, 27);
                    g.DrawLine(pen, 31, 27, 34, 29);
                }
            }
            else
            {
                using (var f = T.FB(10f))
                using (var b = new SolidBrush(T.Accent))
                {
                    var sz = g.MeasureString("?", f);
                    g.DrawString("?", f, b, 31 - sz.Width / 2f, 26 - sz.Height / 2f);
                }
            }
        }
    }

    /// <summary>步骤圆标：18px 小圆里放序号，不抢标题。</summary>
    class StepBadge : Control
    {
        public int Number;
        public StepBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(18, 18);
            Cursor = Cursors.Default;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(T.Mix(T.Card, T.Accent, T.Light ? 0.12f : 0.16f)))
                g.FillEllipse(b, 0, 0, 17, 17);
            using (var f = T.FB(7.8f))
            using (var b = new SolidBrush(T.Accent))
            {
                var s = Number.ToString();
                var sz = g.MeasureString(s, f);
                g.DrawString(s, f, b, (18 - sz.Width) / 2f, (18 - sz.Height) / 2f - 0.5f);
            }
        }
    }

    /// <summary>页面容器：负责给「浮起」的卡片画投影（卡片自己画会被边界裁掉）。</summary>
    /// <summary>把系统原生的 ListView / 表头 / 滚动条切成深色，别在暗色界面里冒白块。</summary>
    static class Dark
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hWnd, string subApp, string subId);

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        const int LVM_GETHEADER = 0x101F;

        public static void Apply(ListView lv)
        {
            if (lv == null || !lv.IsHandleCreated) return;
            try
            {
                int one = 1;
                // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE（Win10 2004+），19 是老版本
                if (DwmSetWindowAttribute(lv.Handle, 20, ref one, 4) != 0)
                    DwmSetWindowAttribute(lv.Handle, 19, ref one, 4);
            }
            catch (Exception) { }
            try
            {
                SetWindowTheme(lv.Handle, T.Light ? "Explorer" : "DarkMode_Explorer", null);
                IntPtr hdr = SendMessage(lv.Handle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
                if (hdr != IntPtr.Zero && T.Light) SetWindowTheme(hdr, "ItemsView", null);   // 深色表头由自绘控件负责
            }
            catch (Exception) { }
        }
    }

    // 首页标题：恢复 Hupo 字体 + 粉蓝渐变的「特效」，仍画在纯背景上
    sealed class HomeTitle : Control
    {
        public HomeTitle()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var f = T.HupoFont(24f))
            {
                var sz = g.MeasureString(Text, f, PointF.Empty, StringFormat.GenericTypographic);
                var r = new RectangleF(0, 2, Math.Max(1f, Math.Min(Width, sz.Width)), Math.Max(1f, Height - 2));
                using (var lg = new LinearGradientBrush(r, T.Pink, T.Accent2, LinearGradientMode.Horizontal))
                    g.DrawString(Text, f, lg, 0, 2, StringFormat.GenericTypographic);
            }
        }
    }

    class PagePanel : Panel
    {
        public int PageIndex;
        public PagePanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = T.Bg;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            // 先画投影，子控件随后覆盖在上层；放在 OnPaint 里，DrawToBitmap/WM_PRINT 也能取到
            foreach (Control c in Controls)
            {
                var card = c as Card;
                if (card == null || !card.Visible) continue;
                card.PaintShadow(e.Graphics);
            }
            base.OnPaint(e);
        }
    }

    /// <summary>
    /// 成员表的表头：ListView 隐藏原生列头（HeaderStyle.None），表头自己画。
    /// 这样就没有可拖动的列边界 —— 列宽完全由布局计算，不存在被拖塌的可能。
    /// </summary>
    class PeersHead : Control
    {
        public Func<ListView> Source;

        int _dragCol = -1, _drag0X, _drag0W;

        [StructLayout(LayoutKind.Sequential)]
        struct SCROLLINFO
        {
            public uint cbSize, fMask;
            public int nMin, nMax, nPage, nPos, nTrackPos;
        }

        [DllImport("user32.dll")]
        static extern bool GetScrollInfo(IntPtr hWnd, int nBar, ref SCROLLINFO si);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hWnd, string subApp, string subIdList);

        /// 让系统表头跟随深浅色（Win10 1809+ 认 DarkMode_ItemsView）
        public static void ThemeHeader(ListView lv)
        {
            if (lv == null || !lv.IsHandleCreated) return;
            IntPtr hdr = SendMessage(lv.Handle, 0x101F /*LVM_GETHEADER*/, IntPtr.Zero, IntPtr.Zero);
            if (hdr == IntPtr.Zero) return;
            SetWindowTheme(hdr, T.Light ? "Explorer" : "DarkMode_ItemsView", null);
        }

        // 列表横向滚到哪了（表头要跟着一起动，否则拖滚动条时看起来"没反应"）
        public static int HOffset(ListView lv)
        {
            if (lv == null || !lv.IsHandleCreated) return 0;
            var si = new SCROLLINFO();
            si.cbSize = (uint)Marshal.SizeOf(typeof(SCROLLINFO));
            si.fMask = 0x17;
            return GetScrollInfo(lv.Handle, 0, ref si) ? si.nPos : 0;
        }

        public PeersHead()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = T.Card;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var lv = Source == null ? null : Source();
            using (var b = new SolidBrush(T.Card2)) g.FillRectangle(b, ClientRectangle);
            int bottom = Height - 1;
            int off = HOffset(lv);
            using (var p = new Pen(T.Line))
            {
                g.DrawLine(p, 0, bottom, Width, bottom);
                if (lv == null) return;
                int x = -off;
                for (int i = 0; i < lv.Columns.Count; i++)
                {
                    var col = lv.Columns[i];
                    if (x >= Width) break;
                    if (x + col.Width <= 0) { x += col.Width; continue; }
                    int left = Math.Max(0, x);
                    int cw = Math.Min(col.Width - (left - x), Width - left);
                    using (var f = T.FB(8.4f))
                        TextRenderer.DrawText(g, col.Text, f, new Rectangle(left + 4, 0, Math.Max(0, cw - 6), bottom),
                            T.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                    x += col.Width;
                    if (i < lv.Columns.Count - 1 && x - 1 > 0 && x - 1 < Width)
                        g.DrawLine(p, x - 1, 6, x - 1, bottom - 5);
                }
            }
        }

        /// 命中的列边界（没有就返回 -1），容差 4px
        int BoundaryAt(int x)
        {
            var lv = Source == null ? null : Source();
            if (lv == null) return -1;
            int acc = 0;
            for (int i = 0; i < lv.Columns.Count - 1; i++)
            {
                acc += lv.Columns[i].Width;
                if (Math.Abs(x - acc) <= 4) return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var lv = Source == null ? null : Source();
            if (lv == null) return;

            if (_dragCol < 0)
            {
                Cursor = BoundaryAt(e.X) >= 0 ? Cursors.VSplit : Cursors.Default;
                return;
            }

            int want = Math.Max(44, _drag0W + (e.X - _drag0X));
            if (want != lv.Columns[_dragCol].Width)
            {
                lv.Columns[_dragCol].Width = want;
                Invalidate();
                lv.Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            var lv = Source == null ? null : Source();
            if (lv == null) return;
            int c = BoundaryAt(e.X);
            if (c < 0) return;
            _dragCol = c;
            _drag0X = e.X;
            _drag0W = lv.Columns[c].Width;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragCol = -1;
            Cursor = Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_dragCol < 0) Cursor = Cursors.Default;
        }
    }

    // 列表自己滚动时（拖动横向滚动条 / 滚轮 / 键盘）通知一下，让自绘表头重画
    /// <summary>把拖放区收到的 WM_DROPFILES 转给主窗体处理（提权运行时 OLE 拖放会被 UIPI 挡掉）。</summary>
    class DropHook : NativeWindow
    {
        public Func<IntPtr, bool> Handler;
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0233)
            {
                bool ok = false;
                try { ok = Handler != null && Handler(m.WParam); } catch (Exception) { }
                if (ok) { m.Result = IntPtr.Zero; return; }
            }
            base.WndProc(ref m);
        }
    }

    class LvScrollHook : NativeWindow
    {
        public Action Changed;

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (Changed == null) return;
            if (m.Msg == 0x0114 || m.Msg == 0x0115 || m.Msg == 0x020A)   // WM_HSCROLL / WM_VSCROLL / WM_MOUSEWHEEL
                Changed();
        }
    }

    // ======================================================================== 按钮
    class Btn : Control
    {
        public enum Style { Primary, Ghost, Soft, Danger, Caption }

        public Style Kind = Style.Primary;
        public int Radius = 10;
        public Color Back = Color.Empty;   // 圆角外的底色；留空则自动取父容器背景
        public bool Toggled;            // 分段按钮里的“当前选中”
        public bool Busy;               // 忙碌态：显示转圈
        public string BusyText = "";
        public bool Success;            // 成功态：绿色 + 勾，连接成功后保持

        bool _hot, _down;
        float _press;                   // 0..1 按下深度（弹性用）

        System.Windows.Forms.Timer _anim;

        public Btn()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint, true);
            Cursor = Cursors.Hand;
            Font = T.FB(9.5f);
            Height = 34;
        }

        protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hot = false; _down = false; Anim(0f); Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            _down = true; Anim(1f); Invalidate(); base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _down = false; Anim(0f); Invalidate(); base.OnMouseUp(e);
        }

        void Anim(float target)
        {
            if (target > _press) { _press = target; return; }
            if (_anim != null) return;
            _anim = new System.Windows.Forms.Timer { Interval = 16 };
            _anim.Tick += delegate
            {
                _press -= 0.22f;
                if (_press <= 0f) { _press = 0f; _anim.Stop(); _anim.Dispose(); _anim = null; }
                Invalidate();
            };
            _anim.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color back = Back.IsEmpty ? T.SolidBack(Parent) : Back;
            g.Clear(back);

            int inset = (int)Math.Round(_press * 1.2);
            var r = new Rectangle(inset, inset, Width - 1 - inset * 2, Height - 1 - inset * 2);
            if (r.Width < 2 || r.Height < 2) return;

            if (Kind == Style.Caption)
            {
                PaintCaption(g, r);
                return;
            }

            bool on = Enabled;
            Color text = Color.White;

            switch (Kind)
            {
                case Style.Primary:
                {
                    if (Success)
                    {
                        Color s1 = T.Ok;
                        Color s2 = T.Mix(T.Ok, Color.Black, 0.16f);
                        if (!_down && _hot) { s1 = T.Mix(s1, Color.White, 0.12f); s2 = T.Mix(s2, Color.White, 0.12f); }
                        T.FillGrad(g, r, Radius, s1, s2);
                        text = Color.White;
                        break;
                    }
                    Color c1 = on ? T.Accent : T.Soft;
                    Color c2 = on ? T.Accent2 : T.Soft;
                    if (!_down && _hot && on) { c1 = T.Mix(c1, Color.White, 0.16f); c2 = T.Mix(c2, Color.White, 0.16f); }
                    if (_down && on) { c1 = T.Mix(c1, Color.Black, 0.18f); c2 = T.Mix(c2, Color.Black, 0.18f); }
                    T.FillGrad(g, r, Radius, c1, c2);
                    text = on ? Color.White : T.Dim;
                    break;
                }
                case Style.Danger:
                    T.Fill(g, r, Radius, _down ? T.Mix(T.Bad, Color.Black, 0.3f) : (_hot ? T.Bad : T.Soft));
                    text = _hot || _down ? Color.White : T.Mix(T.Bad, T.Text, 0.3f);
                    break;
                case Style.Ghost:
                    T.Fill(g, r, Radius, Toggled ? T.SelBg : (_down ? T.Hover : (_hot ? T.Hover : Color.Transparent)));
                    T.Stroke(g, r, Radius, Toggled ? T.SelLine : T.Line);
                    text = Toggled ? T.SelFg : (on ? T.Text : T.Dim);
                    break;
                default: // Soft
                    T.Fill(g, r, Radius, Toggled ? T.SelBg : (_down ? T.Mix(T.Soft, Color.Black, 0.18f) : (_hot ? T.Hover : T.Soft)));
                    if (Toggled) T.Stroke(g, r, Radius, T.SelLine);
                    text = Toggled ? T.SelFg : (on ? T.Text : T.Dim);
                    break;
            }

            int textLeft = r.X;
            if (Busy)
            {
                PaintSpinner(g, new Rectangle(r.X + 8, r.Y + r.Height / 2 - 6, 12, 12), T.Light ? T.Accent : Color.White);
                textLeft += 22;
            }

            string label = Busy && BusyText.Length > 0 ? BusyText : Text;
            if (Success && !Busy) label = "✓  " + label;
            var tr = new Rectangle(textLeft, r.Y, Math.Max(2, r.Right - textLeft), r.Height);
            TextRenderer.DrawText(g, label, Font, tr, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        void PaintCaption(Graphics g, Rectangle r)
        {
            bool close = Text == "\uE8BB";
            Color bg = close ? (_hot ? T.CapClose : Color.Transparent)
                             : (_down ? T.Mix(T.CapHover, Color.Black, 0.06f) : (_hot ? T.CapHover : Color.Transparent));
            if (bg.A != 0)
            using (var path = T.Round(r, Radius))
            using (var b = new SolidBrush(bg)) g.FillPath(b, path);

            Color fg = close && _hot ? Color.White : T.Text;
            using (var f = T.Ico(close ? 10.5f : 11.5f))
            using (var b = new SolidBrush(fg))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawString(Text, f, b, new RectangleF(r.X, r.Y + 1, r.Width, r.Height), sf);
            }
        }

        void PaintSpinner(Graphics g, Rectangle b, Color c)
        {
            using (var p = new Pen(Color.FromArgb(70, c), 2f))
                g.DrawEllipse(p, b);
            float a = (Environment.TickCount % 900) / 900f * 360f;
            using (var p = new Pen(c, 2f))
                g.DrawArc(p, b, a, 100f);
        }
    }

    // ======================================================================== 左侧导航
    class Nav : Control
    {
        public string Glyph = "";
        public bool Selected;
        bool _hot;
        int _constPage = -1;
        int _constStart;
        System.Windows.Forms.Timer _constTimer;
        static readonly float[][] ConstShapes =
        {
            new[]{ .50f,.15f, .70f,.30f, .50f,.50f, .28f,.34f, .42f,.68f, .62f,.72f },
            new[]{ .20f,.28f, .38f,.16f, .50f,.34f, .66f,.18f, .80f,.32f, .68f,.60f, .46f,.55f, .30f,.62f },
            new[]{ .28f,.18f, .50f,.30f, .72f,.16f, .64f,.46f, .42f,.58f, .24f,.44f, .36f,.70f, .58f,.72f },
            new[]{ .50f,.10f, .72f,.32f, .50f,.50f, .28f,.34f, .44f,.64f, .58f,.76f },
            new[]{ .16f,.30f, .34f,.16f, .50f,.28f, .66f,.12f, .82f,.30f, .68f,.56f, .48f,.64f, .28f,.60f },
            new[]{ .22f,.20f, .40f,.34f, .28f,.52f, .50f,.28f, .68f,.16f, .78f,.42f, .60f,.60f, .40f,.70f },
            new[]{ .50f,.14f, .70f,.40f, .58f,.62f, .34f,.56f, .24f,.32f, .40f,.20f, .52f,.38f }
        };

        public Nav()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hot = false; Invalidate(); base.OnMouseLeave(e); }

        public void PlayConstellation(int page)
        {
            _constPage = page;
            _constStart = Environment.TickCount;
            if (_constTimer == null)
            {
                _constTimer = new System.Windows.Forms.Timer { Interval = 16 };
                _constTimer.Tick += delegate
                {
                    if (_constPage < 0 || Environment.TickCount - _constStart > 1500)
                    {
                        _constPage = -1;
                        _constTimer.Stop();
                    }
                    Invalidate();
                };
            }
            _constTimer.Start();
            Invalidate();
        }

        void PaintConstellation(Graphics g)
        {
            if (_constPage < 0) return;
            float age = (Environment.TickCount - _constStart) / 1000f;
            if (age > 1.5f) { _constPage = -1; return; }
            float fade = age < .9f ? 1f : Math.Max(0f, 1f - (age - .9f) / .6f);
            float[] pts = ConstShapes[_constPage % ConstShapes.Length];
            Color c = GalaxyArt.PageColor(_constPage);
            float ox = 7f, oy = 5f, sx = Width - 14f, sy = 26f;
            using (var p = new Pen(Color.FromArgb((int)(120 * fade), c), 1f))
            {
                for (int i = 0; i + 3 < pts.Length; i += 2)
                {
                    float seg = (age - .10f - i * .025f) / .18f;
                    if (seg <= 0f) continue;
                    if (seg > 1f) seg = 1f;
                    float x1 = ox + pts[i] * sx, y1 = oy + pts[i + 1] * sy;
                    float x2 = ox + pts[i + 2] * sx, y2 = oy + pts[i + 3] * sy;
                    g.DrawLine(p, x1, y1, x1 + (x2 - x1) * seg, y1 + (y2 - y1) * seg);
                }
            }
            for (int i = 0; i + 1 < pts.Length; i += 2)
            {
                float lit = (age - .08f - i * .03f) / .12f;
                if (lit <= 0f) continue;
                if (lit > 1f) lit = 1f;
                float x = ox + pts[i] * sx, y = oy + pts[i + 1] * sy;
                int a = (int)(235 * lit * fade);
                using (var b = new SolidBrush(Color.FromArgb(a, c)))
                    g.FillEllipse(b, x - 1.2f, y - 1.2f, 2.4f, 2.4f);
                using (var p = new Pen(Color.FromArgb((int)(70 * lit * fade), c), .8f))
                    g.DrawLine(p, x - 3.2f, y, x + 3.2f, y);
                using (var b = new SolidBrush(Color.FromArgb((int)(22 * lit * fade), c)))
                    g.FillEllipse(b, x - 6, y - 6, 12, 12);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Selected || _hot)
            {
                var bar = new Rectangle(0, 0, Width - 1, Height - 1);
                T.Fill(g, bar, 12, Selected ? (T.Light ? T.Soft : Color.FromArgb(40, 46, 62)) : (T.Light ? T.Hover : Color.FromArgb(31, 35, 46)));
                if (Selected)
                {
                    T.Fill(g, new Rectangle(-6, Height / 2 - 12, 6, 24), 3, T.Accent);
                }
            }
            PaintConstellation(g);
            var c = Selected ? T.Text : (_hot ? T.Sub : T.Dim);
            using (var fi = T.Ico(15f))
            using (var b = new SolidBrush(c))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(Glyph, fi, b, new RectangleF(0, 8, Width, 26), sf);
            }
            using (var f = T.F(8.5f))
            using (var b = new SolidBrush(Selected ? T.Text : T.Sub))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center };
                g.DrawString(Text, f, b, new RectangleF(0, 36, Width, 17), sf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _constTimer != null) { _constTimer.Stop(); _constTimer.Dispose(); }
            base.Dispose(disposing);
        }
    }


    // ======================================================================== 渐变大标题
    class Head : Control
    {
        bool _hot;
        float _phase;
        System.Windows.Forms.Timer _anim;

        public Head()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = T.FB(19.5f);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hot = true;
            if (_anim == null)
            {
                _anim = new System.Windows.Forms.Timer { Interval = 50 };
                _anim.Tick += delegate { _phase += 0.06f; if (_phase > 1f) _phase -= 1f; Invalidate(); };
            }
            _anim.Start();
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hot = false;
            if (_anim != null) _anim.Stop();
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            var r = new Rectangle(0, 0, Math.Max(1, Width), Height);
            using (var br = new LinearGradientBrush(r, T.Text, _hot ? T.Accent2 : Color.FromArgb(150, 158, 108, 255), 0f))
            using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.DrawString(Text, Font, br, r, sf);
            }

            if (!_hot) return;

            int tw = TextRenderer.MeasureText(Text, Font).Width;
            int x0 = 2, x1 = Math.Min(Width - 2, x0 + tw);
            int y = Height - 3;
            for (int i = 0; i < 5; i++)
            {
                float t = _phase + i * 0.18f;
                t = t - (float)Math.Floor(t);
                int x = x0 + (int)((x1 - x0) * t);
                int a = (int)(140 * Math.Sin(Math.PI * t));
                using (var b = new SolidBrush(Color.FromArgb(Math.Max(0, a), T.Accent)))
                    g.FillEllipse(b, x - 2, y - 2, 4, 4);
            }
        }
    }

    class TxList : Panel
    {
        static Font _fName = T.FB(9f);
        static Font _fSub = T.F(8.2f);
        static Font _fPct = T.F(7.8f);

        public TransferHub Hub;
        int _scroll;
        readonly System.Collections.Generic.List<int> _tops = new System.Collections.Generic.List<int>();
        public event Action<TransferItem> OpenAsked;

        public TxList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = T.Bg;
        }

        void ScrollBy(int delta)
        {
            int total = Hub == null ? 0 : Hub.Items.Count * 64;
            int max = Math.Max(0, total - Height + 8);
            int v = Math.Max(0, Math.Min(max, _scroll + delta));
            if (v != _scroll) { _scroll = v; Invalidate(); }
        }

        protected override void OnMouseWheel(MouseEventArgs e) { ScrollBy(-e.Delta / 2); base.OnMouseWheel(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (Hub == null) return;
            int idx = (e.Y + _scroll - 4) / 64;
            System.Collections.Generic.List<TransferItem> list = Hub.Items;
            if (idx < 0 || idx >= list.Count) return;
            var row = list[idx];
            bool running = row.State == "排队中" || row.State == "连接中" || row.State == "传输中" || row.State == "校验中";
            if (running)
            {
                var cms = new ContextMenuStrip();
                cms.Items.Add("取消传输", null, delegate { Hub.Cancel(row.Id); Invalidate(); });
                cms.Show(this, e.Location);
                return;
            }
            if (row.State == "完成")
            {
                var h = OpenAsked;
                if (h != null) h(list[idx]);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(T.SolidBack(Parent))) g.FillRectangle(b, ClientRectangle);

            System.Collections.Generic.List<TransferItem> items =
                Hub == null ? new System.Collections.Generic.List<TransferItem>() : Hub.Items;

            if (items.Count == 0)
            {
                TextRenderer.DrawText(g, "暂无传输记录\r\n请将文件拖入左侧区域，或等待对方发送", _fSub,
                    new Rectangle(6, Height / 2 - 32, Width - 12, 64), T.Dim,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
                return;
            }

            int y = 4 - _scroll;
            foreach (var it in items)
            {
                var r = new Rectangle(2, y, Width - 8, 60);
                if (r.Bottom > 0 && r.Top < Height) PaintRow(g, it, r);
                y += 64;
            }
        }

        void PaintRow(Graphics g, TransferItem it, Rectangle r)
        {
            bool running = it.State == "排队中" || it.State == "连接中" || it.State == "传输中" || it.State == "校验中";
            T.Fill(g, r, 10, T.Card2);   // 先铺底，再画按钮，否则按钮会被底色盖掉

            Color accent = it.State == "完成" ? T.Ok : (it.State == "失败" ? T.Bad : T.Accent);
            T.Fill(g, new Rectangle(r.X, r.Y + 10, 3, r.Height - 20), 2, accent);

            int rightReserve = running ? 108 : 74;      // 运行中要留出「取消」按钮的位置
            string dir = it.Incoming ? "← " : "→ ";
            string title = dir + it.Name;
            TextRenderer.DrawText(g, title, _fName, new Rectangle(r.X + 12, r.Y + 8, Math.Max(40, r.Width - 12 - rightReserve), 18), T.Text,
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            // 右上角只放短标签（百分比 / 失败 / 已取消），失败原因放到底行，避免长句被 62px 截断
            string pct = it.State == "失败" ? "失败" : (it.State == "已取消" ? "已取消" : it.ProgressText);
            TextRenderer.DrawText(g, pct, _fPct, new Rectangle(r.X + r.Width - rightReserve, r.Y + 9, 62, 16),
                (it.State == "失败" ? T.Bad : T.Sub), TextFormatFlags.Right);
            if (running)
            {
                var cr = new Rectangle(r.Right - 54, r.Top + 8, 44, 20);
                T.Fill(g, cr, 6, T.Soft);
                TextRenderer.DrawText(g, "取消", T.F(7.6f), cr, T.Sub,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            var track = new Rectangle(r.X + 12, r.Y + 30, r.Width - 24, 6);
            T.Fill(g, track, 3, Color.FromArgb(46, 52, 68));
            int pw = (int)Math.Round(it.Percent);
            if (pw > 0)
            {
                int w = Math.Max(4, track.Width * pw / 100);
                T.Fill(g, new Rectangle(track.X, track.Y, w, track.Height), 3, accent);
            }

            string sub = it.Incoming ? "来自 " + it.Peer : "发给 " + it.Peer;
            TextRenderer.DrawText(g, sub, _fSub, new Rectangle(r.X + 12, r.Y + 40, 120, 16), T.Dim,
                TextFormatFlags.EndEllipsis);
            string right = (it.State == "失败" && !string.IsNullOrEmpty(it.Error)) ? it.Error : it.SpeedText;
            TextRenderer.DrawText(g, right, _fSub, new Rectangle(r.X + 130, r.Y + 40, r.Width - 142, 16),
                (it.State == "失败" ? T.Bad : T.Sub), TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
        }
    }

    static class TExt
    {
        public static Color _hotShade(bool hot) { return hot ? T.Sub : T.Dim; }
    }

    // ======================================================================== 主窗体

    /// <summary>NAT 类型检测结果视图：卡片内自绘，避免子控件在自绘 Card 上不显示。</summary>
    class NatView : Control
    {
        public NatResult Res;

        public NatView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        Color Tone(int lv) { return lv >= 2 ? T.Ok : lv == 1 ? T.Warn : T.Bad; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            int pad = 18, y = 12;

            TextRenderer.DrawText(g, "网络类型", T.FB(12.5f), new Point(pad, y), T.Text);
            y += 30;

            if (Res != null)
            {
                Color tone = Tone(Res.PunchLevel);
                var bf = T.FB(10.2f);
                Size bs = TextRenderer.MeasureText(g, Res.Kind, bf);
                int bw = bs.Width + 26, bh = 28;
                int bx = Math.Max(pad, Width - pad - bw);
                using (var br = new SolidBrush(Color.FromArgb(46, tone)))
                using (var path = Rounded(new Rectangle(bx, y - 4, bw, bh), 14))
                    g.FillPath(br, path);
                TextRenderer.DrawText(g, Res.Kind, bf, new Rectangle(bx, y - 4, bw, bh), tone,
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                y += 34;
            }

            TextRenderer.DrawText(g, "基于本机与服务器的 UDP 映射行为判断", T.F(8.6f), new Point(pad, y), T.Sub);
            y += 26;

            if (Res != null)
            {
                var ff = T.F(9.2f);
                foreach (var line in Res.Detail.Split('\n'))
                {
                    if (string.IsNullOrEmpty(line)) continue;
                    using (var br = new SolidBrush(T.Dim))
                        g.FillEllipse(br, pad + 2, y + 7, 5, 5);
                    TextRenderer.DrawText(g, line, ff, new Point(pad + 16, y), T.Text,
                                          TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                    y += 26;
                }
                y += 6;

                // 结论条
                var cf = T.F(9.2f);
                var rect = new Rectangle(pad, y, Width - pad * 2, 44);
                using (var path = Rounded(rect, 10))
                using (var br = new SolidBrush(T.Card2))
                    g.FillPath(br, path);
                using (var pen = new Pen(Tone(Res.PunchLevel), 2f))
                {
                    var bar = new Rectangle(rect.X + 1, rect.Y + 10, 3, rect.Height - 20);
                    g.FillRectangle(new SolidBrush(Tone(Res.PunchLevel)), bar);
                }
                string conclusion = "打洞成功率 " + Res.PunchText + "　·　" + Res.Advice;
                TextRenderer.DrawText(g, conclusion, cf,
                                      new Rectangle(rect.X + 14, rect.Y, rect.Width - 24, rect.Height),
                                      T.Text, TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter);
                y += 56;
            }

            string foot = Res != null
                ? "检测耗时 " + (int)Res.ElapsedMs + " ms　·　结果仅在「上传日志」时随日志一起提供"
                : "点上方「NAT 类型」开始检测";
            TextRenderer.DrawText(g, foot, T.F(8.4f), new Point(pad, Height - 26), T.Dim);
        }

        static GraphicsPath Rounded(Rectangle r, int rad)
        {
            var p = new GraphicsPath();
            int d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    public class MainForm : Form
    {
        const int W = 900, H = 588;
        const int NavW = 88, BarH = 46, StatusH = 34, EdgeMargin = 6;

        Link _link = new Link();
        Cfg _cfg = new Cfg();
        string _cfgPath;

        readonly ConcurrentQueue<string[]> _logQ = new ConcurrentQueue<string[]>();
        System.Windows.Forms.Timer _ui, _logTimer;
        int _drvTick;

        // 标题栏
        Btn _btnMin, _btnMax, _btnClose;
        Label _lblNewVer;
        Panel _bar, _navStrip, _status;
        Label _foot;
        bool _maxed;
        Rectangle _restoreBounds;
        FlowLayoutPanel _winGroup, _logTools;
        NotifyIcon _tray;
        bool _reallyExit;
        bool _edgeFilterAdded;
        bool _colFixing;
        PeersHead _peersHead;

        // 窗口变宽变窄时只让「成员」列吸收差额：变宽就拉长、变窄就缩回，其它列保持用户拖好的宽度
        const int PeerColMin = 90;
        DateTime _fitAt;
        void FitLastColumn()
        {
            // 列宽改由用户拖动决定（见 PeersHead 的拖动处理），这里只负责让表头跟列表对齐重绘。
            // 不再按可视宽度压缩列宽 —— 窗口变窄时宁可出现横向滚动条，也不要挤成"丢…"。
            if (_peersHead != null) _peersHead.Invalidate();
        }

        // 页面主卡片（用于自适应重排）
        Card _cNic, _cAdmin, _cDrv, _cGuide, _cFaq;
        Control _tutPanel;
        Card _cConnLeft, _cConnSteps, _cConnMembers;
        LvScrollHook _lvHook;
        Card _cXferLeft, _cXferRight;
        Card _cDiag, _cLog, _cAboutTop, _cAboutBottom;
        RichTextBox _aboutNotes;
        MiniScroll _aboutNotesScroll;
        Btn _btnNat;
        Btn _btnFw;
        bool _fwBusy;
        NatView _natView;
        NatResult _natLast;
        bool _natBusy;
        bool _wantConnected;      // 用户期望处于连接状态（区分“主动断开”和“被断开”）
        int _reTries;             // 自动重连次数
        System.Windows.Forms.Timer _reTimer;

        // 导航
        Nav[] _navs;
        Panel[] _pages;
        HelpView _help;
        int _page;
        Panel _topBar, _statusBar, _navBar;

        // 状态栏
        Label _lblState, _lblRight;
        Label _dot;

        // 动效层：波纹 / 探头 / 粒子 / 卡片闪光 / 状态栏光带 / toast
        FxOverlay _fx;
        GalaxyOverlay _galaxyFx;

        // 首页
        Label _lblNicState, _lblNicDetail, _lblAdminState, _lblAdminDetail, _lblDrvState, _lblDrvDetail;
        Btn _btnReAdmin, _btnTapHelp, _btnRescan;
        PinkBlob _homeBlob;
        Label _homeBlobHint;
        NoticeForm _notice;
        BlobOverlay _blobOverlay;
        bool _blobWanted;            // 团子是否被“唤醒”：默认 false，只有菜单/关于页图标能打开
        Label _lblUpdateBanner;

        // 连接页
        TextBox _tbServer, _tbGroup, _tbPass, _tbVip, _tbPort;
        CheckBox _cbRelay, _cbSavePass, _cbAllowTx;
        bool _dropHot;
        Btn _btnConn, _btnDisc, _btnSelfCheck;
        Panel _stepHost;
        readonly List<Label[]> _stepRows = new List<Label[]>();
        readonly Dictionary<string, Label[]> _stepMap = new Dictionary<string, Label[]>();
        ListView _lvPeers;
        string _peerRowSig = "";
        MiniListScroll _lvPeersScroll;
        Label _lblConnHint, _lblMyAddr;
        Btn _btnAboutUpd;

        // 传输页
        TransferHub _hub;
        TxList _txList;
        Panel _peerBar;
        Btn _btnTo;
        readonly Dictionary<string, Btn> _peerChips = new Dictionary<string, Btn>();
        string _selPeer = "";
        string _peerSig = "\u0001";
        Card _dropZone;
        Card _noteCard;
        Btn _btnPick, _btnPickDir, _btnOpenDir, _btnTxClear;
        Btn _btnChangeDir;
        DropHook _dropHook;
        Label _lblSaveDir;
        readonly ToolTip _tip = new ToolTip { AutoPopDelay = 8000, InitialDelay = 400, ReshowDelay = 200 };
        Btn[] _limBtns = new Btn[4];
        Label _lblTxSelf;

        // 诊断页
        RichTextBox _tbDiag;
        MiniScroll _diagScroll;
        Btn _btnDiag, _btnDiagSave, _btnDiagCopy;
        Label _lblDiagHint;

        // 日志页
        RichTextBox _tbLog;
        MiniScroll _logScroll;
        int _logLevel = 0;
        const string FindPlaceholder = "输入关键字过滤…";
        Label _lblLogEmpty;
        Label _lblDiagEmpty;
        Font _logBold, _logNorm;
        Btn[] _segBtns = new Btn[4];
        ThemeToggle _btnTheme;
        System.Windows.Forms.Timer _spin, _upd;
        TextBox _tbFind;
        Btn _btnSrvPick;
        Btn _btnLogSave, _btnLogClear, _btnLogReport;
        readonly List<string> _logAll = new List<string>();
        bool _autoScroll = true;

        // 关于页
        Label _lblAboutVer;

        string _newVersion = "";

        public MainForm()
        {
            T.Apply(ClientPrefs.Get("theme", "light") == "light");
            Text = Brand.Name;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(W, H);
            MinimumSize = new Size(900, 588);
            AutoScaleMode = AutoScaleMode.None;
            BackColor = T.Bg;
            DoubleBuffered = true;
            Paint += delegate (object s0, PaintEventArgs e0)
            {
                using (var p = new Pen(T.Line))
                    e0.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            };
            Font = T.F(9f);
            KeyPreview = true;
            try { Icon = T.AppIcon(); } catch (Exception) { }

            _hub = new TransferHub();
            _hub.Changed += delegate { Safe(delegate { if (_txList != null) _txList.Invalidate(); }); };
            _hub.LogLine += delegate (string lv, string msg) { AppendLog(lv, msg); };

            BuildTitleBar();
            BuildNav();
            BuildPages();
            AttachDropDeep();
            BuildStatusBar();

            _cfgPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "vela.cfg");
            LoadCfg();

            _logTimer = new System.Windows.Forms.Timer();
            _logTimer.Interval = 220;
            _logTimer.Tick += delegate { FlushLog(); };
            _logTimer.Start();

            _spin = new System.Windows.Forms.Timer();
            _spin.Interval = 90;
            _spin.Tick += delegate
            {
                
                if (_btnRescan != null && _btnRescan.Busy) _btnRescan.Invalidate();
                if (_btnDiag != null && _btnDiag.Busy) _btnDiag.Invalidate();
                if (_btnAboutUpd != null && _btnAboutUpd.Busy) _btnAboutUpd.Invalidate();
            };
            _spin.Start();

            // 每 6 小时复查一次更新：长时间挂着也能等到新版本
            _upd = new System.Windows.Forms.Timer();
            _upd.Interval = 6 * 60 * 60 * 1000;
            _upd.Tick += delegate { StartSilentUpdateCheck(); };
            _upd.Start();

            _ui = new System.Windows.Forms.Timer();
            _ui.Interval = 1000;
            _layTimer.Tick += LayTimer_Tick;
            _ui.Tick += delegate
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    RefreshPeers();
                    RefreshStatus();
                    // 网卡状态会在「连接」时变成 Up，卡片要跟着变，不能只在 Rescan 里算一次
                    if ((++_drvTick % 2) == 0) RefreshDrvCard();
                }
                catch (Exception ex) { AppendLog("ERROR", "界面刷新异常：" + ex.Message); }
                sw.Stop();
                if (sw.ElapsedMilliseconds > 1500)
                    AppendLog("WARN", "界面线程单次刷新耗时 " + sw.ElapsedMilliseconds + " ms（可能有阻塞）");
            };
            _ui.Start();

            _link.OnLog += delegate (string lv, string msg) { AppendLog(lv, msg); };
            _link.OnState += delegate (string st)
            {
                Safe(delegate
                {
                    SetState(st);
                    if (st == "异常断开") StartReconnect();
                });
            };
            _link.OnPeers += delegate { };
            _link.OnStep += delegate (string name, bool ok, string detail) { Safe(delegate { StepRow(name, ok, detail); }); };

            BuildTray();
            Navigate(0);
            Shown += delegate
            {
                Activate();
                FitToScreen();
            };
            FormClosing += OnFormClosing;
        }

        // ------------------------------------------------------------ 主题切换
        void ApplyTheme(bool light)
        {
            if (T.Light == light) return;
            T.Apply(light);
            GalaxyArt.ClearCache();
            ClientPrefs.Set("theme", light ? "light" : "dark");
            if (_fx != null) { _fx.Close(); _fx = null; }
            if (_blobOverlay != null) { _blobOverlay.Dispose(); _blobOverlay = null; }
            if (_homeBlob != null) { _homeBlob.Dispose(); _homeBlob = null; }
            RebuildUi();
        }

        void SwitchTheme()
        {
            // 直接重建一次；旧版的快照覆盖/淡出会和 ApplyTheme 的重绘叠成两次明暗跳变。
            ApplyTheme(!T.Light);
        }

        GalaxyOverlay EnsureGalaxy()
        {
            if (_galaxyFx == null || _galaxyFx.IsDisposed) _galaxyFx = GalaxyOverlay.Attach(this);
            return _galaxyFx;
        }

        void SetRedraw(bool on)
        {
            if (!IsHandleCreated) return;
            SendMessage(Handle, 0x000B, on ? 1 : 0, 0);
            if (on) { Invalidate(true); Update(); }
        }

        // 把拖放挂到每个子控件上：OLE 的落点是“鼠标下那个控件”，
        // 只有最外层 AllowDrop 时，落在卡片/标签/虚线框里的任何一块都会显示禁止光标。
        void AttachDropDeep()
        {
            AttachDropDeep(this);
            if (_pages != null) foreach (var p in _pages) AttachDropDeep(p);
            AttachDropDeep(_topBar);
            AttachDropDeep(_navBar);
            AttachDropDeep(_statusBar);
        }

        void AttachDropDeep(Control c)
        {
            if (c == null) return;
            try
            {
                if (!c.AllowDrop && c != this)
                {
                    c.AllowDrop = true;
                    c.DragEnter += delegate (object s2, DragEventArgs e2)
                    { e2.Effect = e2.Data != null && e2.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; };
                    c.DragOver += delegate (object s2, DragEventArgs e2)
                    {
                        e2.Effect = e2.Data != null && e2.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                        _dropHot = true; if (_dropZone != null) _dropZone.Invalidate();
                    };
                    c.DragLeave += delegate { _dropHot = false; if (_dropZone != null) _dropZone.Invalidate(); };
                    c.DragDrop += delegate (object s2, DragEventArgs e2)
                    {
                        _dropHot = false; if (_dropZone != null) _dropZone.Invalidate();
                        HandleDroppedFiles(e2.Data.GetData(DataFormats.FileDrop) as string[]);
                    };
                }
                foreach (Control ch in c.Controls) AttachDropDeep(ch);
            }
            catch (Exception) { }
        }

        void RebuildUi()
        {
            SetRedraw(false);
            // 主题切换会重建全部控件：先把窗口几何与连接态记下来，重建后原样恢复
            bool wasMax = (WindowState == FormWindowState.Maximized);
            Size oldSize = Size;
            Point oldLoc = Location;
            string oldState = _link != null ? _link.State : "未连接";
            bool oldSavePass = _cbSavePass != null && _cbSavePass.Checked;
            string vServer = _tbServer != null ? _tbServer.Text : "";
            string vGroup = _tbGroup != null ? _tbGroup.Text : "";
            string vPass = _tbPass != null ? _tbPass.Text : "";
            string vVip = _tbVip != null ? _tbVip.Text : "";
            string vPort = _tbPort != null ? _tbPort.Text : "";

            SuspendLayout();
            var old = new Control[Controls.Count];
            Controls.CopyTo(old, 0);
            Controls.Clear();
            for (int i = 0; i < old.Length; i++)
            {
                try { old[i].Dispose(); } catch (Exception) { }
            }

            _winGroup = null; _btnTheme = null; _pages = null; _navs = null;
            BackColor = T.Bg;

            BuildTitleBar();
            BuildNav();
            BuildStatusBar();
            BuildPages();
            AttachDropDeep();

            if (_tbServer != null) _tbServer.Text = vServer;
            if (_tbGroup != null) _tbGroup.Text = vGroup;
            if (_tbPass != null) _tbPass.Text = vPass;
            if (_tbVip != null) _tbVip.Text = vVip;
            if (_tbPort != null) _tbPort.Text = vPort;

            LayoutAll();
            Navigate(_page);
            EnsureBlobOverlay();
            ResumeLayout(true);
            Invalidate(true);
            RefreshPeers();
            Rescan();
            // 恢复窗口尺寸/位置：控件清空重排时 ClientSize 会被系统重算，不还原就会“窗口自己变小”
            if (wasMax) { Size = oldSize; WindowState = FormWindowState.Maximized; }
            else { Size = oldSize; Location = oldLoc; }
            // 兜底：重建期间若被系统缩到任务栏，直接拉回来
            if (WindowState == FormWindowState.Minimized) { WindowState = FormWindowState.Normal; Activate(); }
            // 恢复连接态显示：重建后控件是新的，不重新播一次就会显示成“未连接”
            // 恢复「保存密码」勾选：重建后新控件默认未勾，会让下一次连接把密码当成空
            if (_cbSavePass != null && oldSavePass)
            {
                _cbSavePass.Checked = true;
                ClientPrefs.Set("savepass", "1");
            }
            try { SetState(oldState, true); } catch (Exception) { }   // silent：重建后只还原外观，不再弹“已连接”
            LayoutAll();
            SetRedraw(true);
        }

        // ------------------------------------------------------------ 自适应布局
        // 拖边缘时 Windows 会连发 WM_SIZE；这里把布局合并成每 25ms 一次，
        // 既跟手又不会把主线程塞满。这就是系统窗口的常规做法：消息照收，重活合并做。
        readonly System.Windows.Forms.Timer _layTimer = new System.Windows.Forms.Timer { Interval = 25 };

        // 拖动窗口边缘时先把界面拍成一张图，拖动期间只拉伸这张图（系统窗口的“快照拖动”思路），
        // 松手后再恢复真实控件并整体排一次 —— 拖拽过程零布局、零重绘，所以不会卡。
        Bitmap _snap;
        bool _freezing;

        void BeginFreeze()
        {
            if (_freezing) return;
            try
            {
                DoubleBuffered = true;   // 拉伸快照时双缓冲，减少闪烁
                _snap = new Bitmap(Math.Max(1, Width), Math.Max(1, Height));
                DrawToBitmap(_snap, new Rectangle(0, 0, Width, Height));
                _freezing = true;
                foreach (var p in _pages) if (p != null) p.Visible = false;
                if (_topBar != null) _topBar.Visible = false;
                if (_statusBar != null) _statusBar.Visible = false;
                if (_navBar != null) _navBar.Visible = false;
                Invalidate();
            }
            catch (Exception) { _snap = null; _freezing = false; }
        }

        void EndFreeze()
        {
            if (!_freezing) return;
            _freezing = false;
            if (_snap != null) { _snap.Dispose(); _snap = null; }
            if (_pages != null)
                for (int k = 0; k < _pages.Length; k++) if (_pages[k] != null) _pages[k].Visible = (k == _page);
            if (_topBar != null) _topBar.Visible = true;
            if (_statusBar != null) _statusBar.Visible = true;
            if (_navBar != null) _navBar.Visible = true;
            ApplyWindowRegion();
            LayoutAll();
            Invalidate(true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (_freezing && _snap != null)
            {
                e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Low;
                e.Graphics.DrawImage(_snap, ClientRectangle);
                return;
            }
            base.OnPaintBackground(e);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_freezing)
            {
                ApplyWindowRegion();   // 圆角 Region 要跟着新尺寸走，否则新露出的部分是透明的
                Invalidate();
                return;                // 快照期间不布局
            }
            _layTimer.Stop();
            _layTimer.Start();
        }

        void LayTimer_Tick(object sender, EventArgs e)
        {
            _layTimer.Stop();
            LayoutAll();
        }

        void HandleDroppedFiles(string[] files)
        {
            if (files == null || files.Length == 0) return;
            if (_dropZone != null) { _dropZone.BorderColor = T.Line; _dropZone.Invalidate(); }
            string peer = PickedPeer();
            if (peer == null)
            {
                MessageBox.Show(this, "先在「收件人」里选一个成员（要大家都连上才会出现）。", "Vela",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            foreach (var f in files) SendOne(f, peer);
        }

        bool OnDropFilesMessage(IntPtr hDrop)
        {
            var list = new List<string>();
            try
            {
                uint n = DragQueryFile(hDrop, 0xFFFFFFFFu, null, 0);
                for (uint i = 0; i < n; i++)
                {
                    var sb = new StringBuilder(1024);
                    if (DragQueryFile(hDrop, i, sb, (uint)sb.Capacity) > 0) list.Add(sb.ToString());
                }
                POINT pt;
                DragQueryPoint(hDrop, out pt);
                DragFinish(hDrop);
                if (_dropZone != null)
                {
                    var screen = _dropZone.RectangleToScreen(_dropZone.ClientRectangle);
                    if (!screen.Contains(new Point(pt.X, pt.Y))) return false;
                }
            }
            catch (Exception) { }
            HandleDroppedFiles(list.ToArray());
            return true;
        }

        void ApplyWindowRegion()
        {
            int r = (WindowState == FormWindowState.Maximized) ? 0 : 10;
            if (r <= 0) { Region = null; return; }
            using (var p = new GraphicsPath())
            {
                int d = r * 2;
                var b = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
                p.AddArc(b.X, b.Y, d, d, 180, 90);
                p.AddArc(b.Right - d, b.Y, d, d, 270, 90);
                p.AddArc(b.Right - d, b.Bottom - d, d, d, 0, 90);
                p.AddArc(b.X, b.Bottom - d, d, d, 90, 90);
                p.CloseFigure();
                Region = new Region(p);
            }
        }

        void LayoutAll()
        {
            if (_pages == null || _pages.Length < 6) return;
            int w = ClientSize.Width, h = ClientSize.Height;

            // 四周留出 M 像素的空白带：子控件铺满窗口时 Windows 只会把
            // WM_NCHITTEST 发给子控件，窗体收不到，四边与四角就拖不动。
            int M = EdgeMargin;
            int bw = w - M * 2, bh = h - M * 2;
            int contentW = Math.Max(320, w - M * 2 - NavW - 16);
            int contentH = Math.Max(280, h - M * 2 - BarH - StatusH - 12);

            if (_bar != null) _bar.Bounds = new Rectangle(M, M, bw, BarH);
            if (_navStrip != null) _navStrip.Bounds = new Rectangle(M, M + BarH, NavW, bh - BarH - StatusH);
            if (_foot != null && _navStrip != null) _foot.Top = _navStrip.Height - 26;
            if (_status != null) _status.Bounds = new Rectangle(M, h - M - StatusH, bw, StatusH);
            LayTitleBar(_bar != null ? _bar.Width : bw);

            for (int i = 0; i < _pages.Length; i++)
                _pages[i].Bounds = new Rectangle(M + NavW + 8, M + BarH + 6, contentW, contentH);

            ApplyWindowRegion();
            LayHome(contentW, contentH);
            LayConnect(contentW, contentH);
            LayTransfer(contentW, contentH);
            Fill(_cDiag, contentW, contentH);
            Fill(_cLog, contentW, contentH);
            // 关于页上半部分固定高度，别铺满整页 —— 否则会把下面的「更新记录」整块盖住
            if (_cAboutTop != null)
                _cAboutTop.Bounds = new Rectangle(10, 6, Math.Max(240, contentW - 20), 276);
            if (_cAboutBottom != null)
            {
                _cAboutBottom.Bounds = new Rectangle(10, 290, Math.Max(240, contentW - 20), Math.Max(90, contentH - 296));
                // 关于页下半卡在 BuildAbout 时的高度不一定是最终高度；内容框必须跟着重排，
                // 否则富文本会伸出卡片底边，滚到底时最后一行被裁。
                int nh = Math.Max(56, _cAboutBottom.Height - 100);
                if (_aboutNotes != null)
                    _aboutNotes.Bounds = new Rectangle(18, 56, Math.Max(200, _cAboutBottom.Width - 48), nh);
                if (_aboutNotesScroll != null)
                {
                    _aboutNotesScroll.Bounds = new Rectangle(_cAboutBottom.Width - 30, 58, 12, Math.Max(20, nh - 4));
                    _aboutNotesScroll.RefreshFromBox();
                }
            }
            if (_help != null) _help.Layout(contentW, contentH);

            if (_cLog != null && _lblLogEmpty != null)
                _lblLogEmpty.Bounds = new Rectangle(18, 96, Math.Max(160, _cLog.Width - 36), Math.Max(80, _cLog.Height - 118));

            if (_cDiag != null && _tbDiag != null)
            {
                int iw = Math.Max(200, _cDiag.Width - 36);
                int ih = Math.Max(120, _cDiag.Height - 122);
                int diagBoxW = Math.Max(120, iw - 12);
                _tbDiag.Bounds = new Rectangle(18, 104, diagBoxW, ih);
                if (_diagScroll != null)
                {
                    _diagScroll.Bounds = new Rectangle(18 + diagBoxW, 106, 12, Math.Max(20, ih - 4));
                    _diagScroll.RefreshFromBox();
                }
                if (_lblDiagEmpty != null) _lblDiagEmpty.Bounds = new Rectangle(18, 104, iw, ih);
                if (_natView != null) _natView.Bounds = new Rectangle(18, 104, iw, ih);
            }
        }

        /// <summary>按发送卡片的当前尺寸摆放内部控件。布局与「父卡片尺寸变化」都调用它，
        /// 避免窗口在布局之后又被改尺寸（例如 FitToScreen 或恢复上次窗口大小）时，
        /// 说明卡片还停在旧宽度上、压到外框。</summary>
        void SyncXferChildren()
        {
            if (_cXferLeft != null && _cbAllowTx != null)
            {
                int lw = Math.Max(240, _cXferLeft.ClientSize.Width);
                _cbAllowTx.Bounds = new Rectangle(lw - 146, 22, 132, 20);
            }
            if (_cXferLeft == null) return;
            int w = Math.Max(200, _cXferLeft.ClientSize.Width);
            int h = Math.Max(260, _cXferLeft.ClientSize.Height);
            int inner = Math.Max(160, w - 36);

            if (_peerBar != null)
            {
                _peerBar.Bounds = new Rectangle(18, 80, inner, 32);
                if (_btnTo != null) _btnTo.Bounds = new Rectangle(0, 0, inner, 30);
            }
            if (_dropZone != null) _dropZone.Bounds = new Rectangle(18, 118, inner, 118);
            if (_btnPick != null) _btnPick.Bounds = new Rectangle(18, 244, 112, 32);
            if (_btnPickDir != null) _btnPickDir.Bounds = new Rectangle(136, 244, 104, 32);
            if (_btnOpenDir != null) _btnOpenDir.Bounds = new Rectangle(246, 244, 108, 32);
            if (_lblSaveDir != null) _lblSaveDir.Bounds = new Rectangle(18, 330, Math.Max(120, inner - 60), 16);
            if (_btnChangeDir != null) _btnChangeDir.Bounds = new Rectangle(Math.Max(160, inner - 58), 328, 46, 18);
            if (_noteCard != null)
            {
                const int noteTop = 350;
                const int noteH = 130;
                int nh = Math.Min(noteH, h - noteTop - 6);
                _noteCard.Visible = nh >= 112;
                if (_noteCard.Visible) _noteCard.Bounds = new Rectangle(18, noteTop, inner, nh);
            }
        }

        void LayTitleBar(int w)
        {
            if (_winGroup != null)
            {
                _winGroup.Left = w - _winGroup.Width - 4;
                _winGroup.Top = 8;
            }
            if (_btnTheme != null)
                _btnTheme.Left = (_winGroup != null ? _winGroup.Left : w - 8) - _btnTheme.Width - 10;
        }

        void Fill(Card c, int w, int h)
        {
            if (c == _cDiag || c == _cLog)
            {
                if (c != null) c.Bounds = new Rectangle(10, 6, Math.Max(240, w - 20), Math.Max(200, h - 12));
            }
            else if (c != null) c.Bounds = new Rectangle(10, 6, Math.Max(240, w - 20), Math.Max(200, h - 12));
            if (c == _cLog && _tbLog != null && c != null)
            {
                int logW = Math.Max(160, c.Width - 36);
                int logH = Math.Max(80, c.Height - 118);
                int logBoxW = Math.Max(120, logW - 12);
                _tbLog.Bounds = new Rectangle(18, 96, logBoxW, logH);
                if (_logScroll != null)
                {
                    _logScroll.Bounds = new Rectangle(18 + logBoxW, 98, 12, Math.Max(20, logH - 4));
                    _logScroll.RefreshFromBox();
                }
            }
        }

        void LayHome(int w, int h)
        {
            if (_cNic == null) return;
            int gap = 12;
            int cw = Math.Max(190, (w - 20 - 2 * gap) / 3);
            _cNic.Bounds = new Rectangle(10, 88, cw, 112);
            _cAdmin.Bounds = new Rectangle(10 + cw + gap, 88, cw, 112);
            _cDrv.Bounds = new Rectangle(10 + 2 * (cw + gap), 88, cw, 112);
            if (_cGuide != null) _cGuide.Bounds = new Rectangle(10, 208, Math.Max(240, w - 340), 140);
            // 切主题会重建整页：旧的 TutPanel 已随旧页销毁，必须丢弃引用后重新创建
            if (_tutPanel != null && (_cGuide == null || _tutPanel.Parent != _cGuide.Parent)) _tutPanel = null;
            // 首屏右侧「两种说明」入口：延迟到布局时再创建，保证它在 z 序最上层，不被卡片盖住
            if (_tutPanel == null && _cGuide != null && _cGuide.Parent != null)
            {
                try { _tutPanel = new TutPanel(); _cGuide.Parent.Controls.Add(_tutPanel); }
                catch { _tutPanel = null; }
            }
            if (_tutPanel != null) _tutPanel.Bounds = new Rectangle(Math.Max(10, w - 320), 208, 310, 140);
            if (_cFaq != null) _cFaq.Bounds = new Rectangle(10, 356, Math.Max(240, w - 20), Math.Max(90, h - 364));
            if (_btnRescan != null) _btnRescan.Bounds = new Rectangle(Math.Max(20, w - 112), 4, 100, 36);
        }

        void LayConnect(int w, int h)
        {
            if (_cConnLeft == null) return;
            _cConnLeft.Bounds = new Rectangle(8, 6, 360, Math.Max(380, h - 12));
            int rx = 380;
            int rw = Math.Max(300, w - rx - 8);
            if (_cConnSteps != null)
                _cConnSteps.Bounds = new Rectangle(rx, 6, rw, 250);
            if (_cConnMembers != null)
                _cConnMembers.Bounds = new Rectangle(rx, 266, rw, Math.Max(140, h - 274));
            if (_lvPeers != null)
            {
                int cw = Math.Max(120, _cConnMembers.Width - 28);
                if (_peersHead != null) _peersHead.Bounds = new Rectangle(14, 44, cw, 26);
                int lh = Math.Max(40, _cConnMembers.Height - 100);
                _lvPeers.Bounds = new Rectangle(14, 72, cw, lh);
                FitLastColumn();
            }
            if (_lblMyAddr != null)
                _lblMyAddr.Bounds = new Rectangle(16, _cConnMembers.Height - 26, Math.Max(80, _cConnMembers.Width - 32), 18);
        }

        void LayTransfer(int w, int h)
        {
            if (_cXferLeft == null) return;
            int lw = Math.Min(430, Math.Max(400, w / 2));
            if (w - lw - 20 < 250) lw = Math.Max(330, w - 270);
            int lcH = Math.Max(360, h - 12);
            _cXferLeft.Bounds = new Rectangle(10, 6, lw, lcH);
            SyncXferChildren();
            int rx = _cXferLeft.Right + 10;
            int rw = Math.Max(250, w - rx - 10);
            int rh = Math.Max(220, h - 12);
            if (_cXferRight != null) _cXferRight.Bounds = new Rectangle(rx, 6, rw, rh);
            if (_txList != null) _txList.Bounds = new Rectangle(14, 56, Math.Max(120, rw - 28), Math.Max(160, rh - 110));
            if (_btnTxClear != null) _btnTxClear.Bounds = new Rectangle(14, rh - 52, 88, 30);
            if (_lblTxSelf != null) _lblTxSelf.Bounds = new Rectangle(112, rh - 36, Math.Max(80, rw - 160), 18);
        }

        // 桌面过小时自动收缩到可用区域
        void FitToScreen()
        {
            try
            {
                var wa = Screen.FromControl(this).WorkingArea;
                if (wa.Width < Width || wa.Height < Height)
                {
                    MinimumSize = new Size(760, 480);
                    int w = Math.Min(Width, Math.Max(760, wa.Width - 20));
                    int h = Math.Min(Height, Math.Max(480, wa.Height - 40));
                    ClientSize = new Size(w, h);
                    Location = new Point(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2);
                    LayoutAll();
                }
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------ 托盘与关闭
        void BuildTray()
        {
            try
            {
                Icon trayIcon = null;
                try { trayIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
                catch (Exception) { }
                if (trayIcon == null)
                {
                    using (var bmp = T.AppLogo(32))
                    {
                        IntPtr hIcon = bmp.GetHicon();
                        try
                        {
                            using (var tmp = Icon.FromHandle(hIcon))
                                trayIcon = (Icon)tmp.Clone();
                        }
                        finally { DestroyIcon(hIcon); }
                    }
                }

                var menu = new ContextMenuStrip();
                var miShow = new ToolStripMenuItem("显示主界面");
                miShow.Click += delegate { RestoreFromTray(); };
                var miExit = new ToolStripMenuItem("退出 " + Brand.Name);
                miExit.Click += delegate { ExitApp(); };
                menu.Items.Add(miShow);
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(miExit);

                _tray = new NotifyIcon();
                _tray.Icon = trayIcon;
                // 窗口图标用 16×16 版本：音量合成器读取的是窗口小图标，
                // 过大/未拆分的小图标会被它忽略并回落成系统默认图标。
                try { Icon = new Icon(trayIcon, 16, 16); }
                catch (Exception) { Icon = trayIcon; }
                _tray.Text = Brand.Name + " " + Brand.Version;
                _tray.ContextMenuStrip = menu;
                _tray.DoubleClick += delegate { RestoreFromTray(); };
            }
            catch (Exception) { }
        }

        void HideToTray()
        {
            if (_tray == null) { WindowState = FormWindowState.Minimized; return; }
            Hide();
            ShowInTaskbar = false;
            _tray.Visible = true;
            try
            {
                if (_notice != null) _notice.Close();
                _notice = new NoticeForm(delegate { RestoreFromTray(); });
                _notice.Show();
            }
            catch (Exception) { }
        }

        void RestoreFromTray()
        {
            if (_notice != null) { _notice.Close(); _notice = null; }
            ShowInTaskbar = true;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            if (_blobOverlay != null) _blobOverlay.Reactivate();
            if (_tray != null) _tray.Visible = false;
        }

        void ExitApp()
        {
            if (_notice != null) { _notice.Close(); _notice = null; }
            _reallyExit = true;
            if (_tray != null) { _tray.Visible = false; _tray.Dispose(); _tray = null; }
            Close();
        }

        void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            SaveCfgFromUi();

            bool automated = Environment.GetEnvironmentVariable("VELA_NO_TRAY") == "1";
            if (_reallyExit || automated || e.CloseReason != CloseReason.UserClosing)
            {
                try { _link.StopForExit(); } catch (Exception) { }
                if (_tray != null) { _tray.Visible = false; _tray.Dispose(); _tray = null; }
                return;
            }

            e.Cancel = true;

            using (var dlg = new CloseDialog())
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    if (_blobOverlay != null) _blobOverlay.Reactivate();
                    return;
                }
                if (dlg.Result == 1) HideToTray(); else ExitApp();
            }
        }

        // 选择使用哪张 TAP 虚拟网卡，写进 vela.cfg 的 tap= 键，下次连接生效
        void PickNic()
        {
            using (var dlg = new TapPickerDialog(_cfg.TapConn))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                _cfg.TapConn = dlg.Chosen ?? "";
                SaveCfg();
                AppendLog("INFO", "已指定虚拟网卡：" + (_cfg.TapConn.Length == 0 ? "自动" : _cfg.TapConn));
                Rescan();
                MessageBox.Show(this, "已切换为「" + _cfg.TapConn + "」。\r\n请断开后重新连接，新的虚拟网卡才会生效。",
                    "虚拟网卡");
            }
        }

        void PickServer()
        {
            using (var dlg = new ServersDialog(_tbServer != null ? _tbServer.Text.Trim() : "",
                                               _tbGroup != null ? _tbGroup.Text.Trim() : ""))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (_tbServer != null && dlg.Chosen.Length > 0) _tbServer.Text = dlg.Chosen;
            }
        }

        // ------------------------------------------------------------ 最大化
        void ToggleMax()
        {
            if (!_maxed)
            {
                _restoreBounds = Bounds;
                var wa = Screen.FromControl(this).WorkingArea;
                WindowState = FormWindowState.Normal;
                Bounds = new Rectangle(wa.X, wa.Y, wa.Width, wa.Height);
                _maxed = true;
            }
            else
            {
                _maxed = false;
                Bounds = _restoreBounds;
            }
            if (_btnMax != null) _btnMax.Text = _maxed ? "\uE923" : "\uE922";
            LayoutAll();
        }

        // ------------------------------------------------------------ 边缘拖拽缩放
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (m.Msg == 0x0233)
            {
                if (OnDropFilesMessage(m.WParam)) { m.Result = IntPtr.Zero; return; }
            }

            if (m.Msg == 0x0231) BeginFreeze();      // WM_ENTERSIZEMOVE
            else if (m.Msg == 0x0232) EndFreeze();   // WM_EXITSIZEMOVE

            if (m.Msg != 0x0084) return;
            int hit = HitTestScreen(ScreenPoint(m.LParam));
            if (hit != 0) m.Result = (IntPtr)hit;
        }

        internal static Point ScreenPoint(IntPtr lParam)
        {
            int lp = lParam.ToInt32();
            return new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
        }

        // 0 = 不在边缘；其余返回 WM_NCHITTEST 的 HT 代码
        internal int HitTestScreen(Point screen)
        {
            if (_maxed || WindowState == FormWindowState.Maximized) return 0;
            if (!IsHandleCreated || IsDisposed) return 0;

            var p = PointToClient(screen);
            int cw = ClientSize.Width, ch = ClientSize.Height;
            const int G = 6;

            bool left = p.X >= 0 && p.X <= G;
            bool right = p.X >= cw - G - 1 && p.X < cw;
            bool top = p.Y >= 0 && p.Y <= G;
            bool bottom = p.Y >= ch - G - 1 && p.Y < ch;

            if (!(left || right || top || bottom)) return 0;

            if (top && left) return 13;
            if (top && right) return 14;
            if (bottom && left) return 16;
            if (bottom && right) return 17;
            if (left) return 10;
            if (right) return 11;
            if (top) return 12;
            return 15;
        }

        // 子控件铺满窗口时，鼠标落在子控件上就收不到窗体的 WM_NCHITTEST，
        // 于是左右上下与四角都拉不动。这里用消息过滤器在控件层补上边缘判定。
        sealed class EdgeFilter : IMessageFilter
        {
            readonly MainForm _f;
            public EdgeFilter(MainForm f) { _f = f; }

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != 0x0084) return false;
                if (_f == null || _f.IsDisposed || !_f.IsHandleCreated) return false;

                Control c = Control.FromHandle(m.HWnd);
                if (c == null || c.TopLevelControl != _f) return false;

                int hit = _f.HitTestScreen(MainForm.ScreenPoint(m.LParam));
                if (hit == 0) return false;

                m.Result = (IntPtr)hit;
                return true;
            }
        }

        // ------------------------------------------------------------ 窗口拖动
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll", SetLastError = true)] static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool ChangeWindowMessageFilterEx(IntPtr hWnd, uint msg, uint action, IntPtr p);

        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X; public int Y; }

        [DllImport("shell32.dll")] static extern void DragAcceptFiles(IntPtr hWnd, bool fAccept);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint DragQueryFile(IntPtr hDrop, uint iFile, StringBuilder lpsz, uint cch);
        [DllImport("shell32.dll")] static extern bool DragQueryPoint(IntPtr hDrop, out POINT pt);
        [DllImport("shell32.dll")] static extern void DragFinish(IntPtr hDrop);

        const uint MSGFLT_ALLOW = 1;

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LayoutAll();      // 窗口真正显示后再排一次，防止“布局早于最终窗口尺寸”
            EnsureFx();
            EnsureGalaxy();
            EnsureBlobOverlay();
            // 开屏期间不跑网卡检测/更新检查；首帧画完再补，避免主界面刚出来就卡一下
            BeginInvoke((Action)delegate
            {
                Rescan();
                StartSilentUpdateCheck();
            });
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                ChangeWindowMessageFilterEx(Handle, 0x0233u, MSGFLT_ALLOW, IntPtr.Zero);
                ChangeWindowMessageFilterEx(Handle, 0x004Au, MSGFLT_ALLOW, IntPtr.Zero);
                ChangeWindowMessageFilterEx(Handle, 0x0049u, MSGFLT_ALLOW, IntPtr.Zero);
                DragAcceptFiles(Handle, true);
            }
            catch (Exception) { }

            if (!_edgeFilterAdded)
            {
                _edgeFilterAdded = true;
                Application.AddMessageFilter(new EdgeFilter(this));
            }
        }
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        void Drag(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0);
        }

        // ------------------------------------------------------------ 标题栏
        void BuildTitleBar()
        {
            var bar = new Panel { Bounds = new Rectangle(0, 0, W, BarH), BackColor = T.Bg };
            _topBar = bar;
            // 和系统窗口一致：双击标题栏在「最大化 / 还原」之间切换
            bar.MouseDoubleClick += delegate { ToggleMax(); };
            _bar = bar;
            bar.Paint += delegate (object s0, PaintEventArgs e0)
            {
                var g = e0.Graphics;
                var r = new Rectangle(0, BarH - 1, bar.Width, 1);
                using (var b = new LinearGradientBrush(r,
                    Color.FromArgb(T.Light ? 120 : 150, T.Accent),
                    Color.FromArgb(0, T.Accent), LinearGradientMode.Horizontal))
                    g.FillRectangle(b, r);
            };
            bar.MouseDown += delegate (object s, MouseEventArgs e) { Drag(e); };
            Controls.Add(bar);

            // 「Vela」双色：Ve 粉、la 淡蓝，对应图标里两只团子的配色
            var title = new T.BrandTitle { TitleF = T.HupoFont(25f), Location = new Point(28, 6) };
            title.OnDrag = delegate (MouseEventArgs e) { Drag(e); };
            title.OnDbl = delegate { ToggleMax(); };
            bar.Controls.Add(title);
            title.AutoFit();


            _lblNewVer = new Label
            {
                Text = "",
                Font = T.FB(8.5f),
                ForeColor = T.Warn,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(title.Right + 150, 20),
                Cursor = Cursors.Hand
            };
            _lblNewVer.Click += delegate { Navigate(5); };
            bar.Controls.Add(_lblNewVer);

            // 最小化 / 最大化 / 关闭 —— 作为一个小组，内部等距排列
            _winGroup = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = T.Bg,
                Location = new Point(W - 166, 10),
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            bar.Controls.Add(_winGroup);

            _btnMin = new Btn { Text = "\uE921", Kind = Btn.Style.Caption, Size = new Size(46, 32), Margin = new Padding(0), Radius = 14, Back = T.Bg };
            _btnMin.Click += delegate { WindowState = FormWindowState.Minimized; };
            _winGroup.Controls.Add(_btnMin);

            _btnMax = new Btn { Text = "\uE922", Kind = Btn.Style.Caption, Size = new Size(46, 32), Margin = new Padding(0), Radius = 14, Back = T.Bg };
            _btnMax.Click += delegate { ToggleMax(); };
            _winGroup.Controls.Add(_btnMax);

            _btnClose = new Btn { Text = "\uE8BB", Kind = Btn.Style.Caption, Size = new Size(46, 32), Margin = new Padding(0), Radius = 14, Back = T.Bg };
            _btnClose.Click += delegate { Close(); };
            _winGroup.Controls.Add(_btnClose);

            _btnTheme = new ThemeToggle
            {
                Size = new Size(32, 28),
                Location = new Point(W - 306, 12)
            };
            _btnTheme.OnToggle = delegate { SwitchTheme(); };
            bar.Controls.Add(_btnTheme);
        }

        // ------------------------------------------------------------ 导航
        void BuildNav()
        {
            var strip = new Panel { Bounds = new Rectangle(0, BarH, NavW, H - BarH - StatusH), BackColor = T.Nav };
            _navBar = strip;
            _navStrip = strip;
            Controls.Add(strip);

            string[] glyphs = { "\uE80F", "\uE71B", "\uE898", "\uE9D9", "\uE7C3", "\uE897", "\uE946" };
            string[] names = { "首页", "连接", "传输", "诊断", "日志", "帮助", "关于" };
            _navs = new Nav[glyphs.Length];
            for (int i = 0; i < glyphs.Length; i++)
            {
                var n = new Nav
                {
                    Glyph = glyphs[i],
                    Text = names[i],
                    Bounds = new Rectangle(6, 10 + i * 56, NavW - 12, 54)
                };
                int idx = i;
                n.Click += delegate { n.PlayConstellation(idx); Navigate(idx); };
                strip.Controls.Add(n);
                _navs[i] = n;
            }


            var foot = new Label
            {
                Text = "MIT · 开源自建",
                Font = T.F(7.5f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(0, strip.Height - 26, NavW, 20)
            };
            strip.Controls.Add(foot);
            _foot = foot;
        }

        // 丢包显示口径：没有样本、或本来就不丢，一律显示 0%；永远不出现负数或 —
        static string LossText(double l)
        {
            if (double.IsNaN(l) || l <= 0) return "0%";
            int v = (int)Math.Round(l * 100);
            if (v < 0) v = 0;
            if (v > 100) v = 100;
            return v + "%";
        }

        void Navigate(int i)
        {
            if (_galaxyFx != null && !_galaxyFx.IsDisposed && _navs != null && _pages != null &&
                i >= 0 && i < _navs.Length && i < _pages.Length)
            {
                var nr = ClientRect(_navs[i]);
                var pr = ClientRect(_pages[i]);
                _galaxyFx.Warp(new Point(nr.Left + nr.Width / 2, nr.Top + nr.Height / 2),
                    new Point(pr.Left + pr.Width / 2, pr.Top + 40), GalaxyArt.PageColor(i));
            }
            _page = i;
            for (int k = 0; k < _navs.Length; k++) { _navs[k].Selected = (k == i); _navs[k].Invalidate(); }
            for (int k = 0; k < _pages.Length; k++) _pages[k].Visible = (k == i);
            // 关键：页面刚由隐藏变可见时，子控件不会自动重画（启动阶段被 SetRedraw(false) 压过的那批尤其如此），
            // 这里强制整页重绘一次，否则会出现“进页面是空白、点一下才出字”的现象。
            if (_pages[i] != null)
            {
                _pages[i].Invalidate(true);
                _pages[i].Update();
            }
            if (i == 2) SyncXferChildren();   // 进入传输页时按当前尺寸重排一次，避免沿用旧状态
            // 团子开着就跟着当前页走（它的可拖范围是页面区域）
            if (_blobWanted)
            {
                AttachBlobToPage(i);
                if (_blobOverlay != null && !_blobOverlay.IsDisposed) _blobOverlay.SyncNow();
            }
        }

        // ------------------------------------------------------------ 常驻团子
        void AttachBlobToPage(int pageIndex)
        {
            if (_homeBlob == null || _pages == null || pageIndex < 0 || pageIndex >= _pages.Length) return;
            var p = _pages[pageIndex];
            // 团子由顶层 BlobOverlay 绘制/交互；这里不再把透明子控件加到页面，
            // 否则会和 overlay 叠成两个团子，点击/右键也容易落到被盖住的那个上。
            if (_homeBlob.Parent != null) _homeBlob.Parent.Controls.Remove(_homeBlob);
            if (_homeBlobHint != null && _homeBlobHint.Parent != p)
            {
                if (_homeBlobHint.Parent != null) _homeBlobHint.Parent.Controls.Remove(_homeBlobHint);
                p.Controls.Add(_homeBlobHint);
            }
            _homeBlob.DockArea = new Rectangle(6, 6, p.Width - 12, p.Height - 12);
            if (_homeBlobHint != null) _homeBlobHint.Visible = false;
            PositionBlobHint();
        }

        void PositionBlobHint()
        {
            if (_homeBlob == null || _homeBlobHint == null || _homeBlob.Parent == null) return;
            int x = _homeBlob.Right + 6;
            int y = _homeBlob.Top + 16;
            int maxX = _homeBlob.Parent.ClientSize.Width - _homeBlobHint.Width - 6;
            if (x > maxX) x = _homeBlob.Left - _homeBlobHint.Width - 6;
            int maxY = _homeBlob.Parent.ClientSize.Height - _homeBlobHint.Height - 6;
            if (y > maxY) y = _homeBlob.Bottom - _homeBlobHint.Height - 4;
            _homeBlobHint.Location = new Point(Math.Max(6, x), Math.Max(6, y));
        }

        void SaveBlobPos()
        {
            if (_homeBlob == null) return;
            ClientPrefs.Set("blobX", _homeBlob.Left.ToString());
            ClientPrefs.Set("blobY", _homeBlob.Top.ToString());
        }

        // ------------------------------------------------------------ 页面容器
        void BuildPages()
        {
            _pages = new Panel[7];
            for (int i = 0; i < 7; i++)
            {
                var p = new PagePanel
                {
                    Bounds = new Rectangle(EdgeMargin + NavW + 8, EdgeMargin + BarH + 6, W - EdgeMargin * 2 - NavW - 16, H - EdgeMargin * 2 - BarH - StatusH - 12),
                    BackColor = T.Bg,
                    PageIndex = i
                };
                Controls.Add(p);
                _pages[i] = p;
            }
            BuildHome(_pages[0]);
            BuildConnect(_pages[1]);
            BuildTransfer(_pages[2]);
            BuildDiag(_pages[3]);
            BuildLog(_pages[4]);
            BuildHelp(_pages[5]);
            BuildAbout(_pages[6]);
        }

        // ============================================================ 首页
        // 首页右侧：两种说明入口（会闪的星图 / 会动的乱码）
        sealed class TutPanel : Control
        {
        readonly System.Windows.Forms.Timer _t = new System.Windows.Forms.Timer();
            float _ph; int _hot = -1; Rectangle _rA, _rB;
            static readonly Color[] Hues = {
                Color.FromArgb(127,178,255), Color.FromArgb(176,140,255),
                Color.FromArgb(53,230,192), Color.FromArgb(255,179,209),
                Color.FromArgb(255,212,121)
            };
            // 五套"星座"：归一化坐标 + 连线
            static readonly float[][][] Shapes = {
                new float[][]{ new float[]{.10f,.62f}, new float[]{.30f,.28f}, new float[]{.52f,.48f}, new float[]{.74f,.20f}, new float[]{.90f,.58f} },
                new float[][]{ new float[]{.12f,.30f}, new float[]{.38f,.62f}, new float[]{.62f,.26f}, new float[]{.88f,.60f} },
                new float[][]{ new float[]{.10f,.70f}, new float[]{.28f,.30f}, new float[]{.50f,.58f}, new float[]{.72f,.26f}, new float[]{.90f,.66f}, new float[]{.50f,.86f} },
                new float[][]{ new float[]{.16f,.40f}, new float[]{.50f,.22f}, new float[]{.84f,.40f}, new float[]{.60f,.78f}, new float[]{.40f,.78f} },
                new float[][]{ new float[]{.14f,.56f}, new float[]{.34f,.24f}, new float[]{.56f,.44f}, new float[]{.78f,.24f}, new float[]{.92f,.62f}, new float[]{.56f,.84f} }
            };
            static readonly int[][] Edges = {
                new int[]{0,1,1,2,2,3,3,4},
                new int[]{0,1,1,2,2,3},
                new int[]{0,1,1,2,2,3,3,4,4,5,5,2},
                new int[]{0,1,1,2,3,4,2,3,3,4},
                new int[]{0,1,1,2,2,3,3,4,4,5,5,2}
            };

            public TutPanel()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer
                       | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                DoubleBuffered = true; BackColor = Color.Transparent;
                _t.Interval = 90;
                _t.Tick += delegate
                {
                    try { if (IsDisposed || !IsHandleCreated) { _t.Stop(); return; } _ph += 1f; Invalidate(); }
                    catch (Exception) { try { _t.Stop(); } catch (Exception) { } }
                };
            }
            protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (Visible) _t.Start(); else _t.Stop(); }
            protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (Visible) _t.Start(); }
            protected override void Dispose(bool disposing) { if (disposing) { try { _t.Stop(); _t.Dispose(); } catch (Exception) { } } base.Dispose(disposing); }

            static GraphicsPath Round(Rectangle r, int rad)
            {
                var p = new GraphicsPath(); int d = rad * 2;
                p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                p.CloseFigure(); return p;
            }

            void Star4(Graphics g, float cx, float cy, float rad, Color c, float ph)
            {
                float pulse = 0.65f + 0.35f * (float)Math.Sin(ph);
                using (var glow = new SolidBrush(Color.FromArgb((int)(70 * pulse), c)))
                    g.FillEllipse(glow, cx - rad * 1.5f, cy - rad * 1.5f, rad * 3f, rad * 3f);
                using (var b = new SolidBrush(c))
                {
                    var pts = new PointF[8];
                    for (int i = 0; i < 8; i++)
                    {
                        double a = -Math.PI / 2 + i * Math.PI / 4;
                        float rr = (i % 2 == 0) ? rad : rad * 0.34f;
                        pts[i] = new PointF(cx + (float)Math.Cos(a) * rr, cy + (float)Math.Sin(a) * rr);
                    }
                    g.FillPolygon(b, pts);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                // 兜底：主题重建后若 Visible/Handle 变化没触发，这里把动画重新拉起来
                if (!_t.Enabled && Visible && IsHandleCreated) { try { _t.Start(); } catch (Exception) { } }
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                var card = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var p = Round(card, 10)) using (var b = new SolidBrush(T.Card)) g.FillPath(b, p);
                using (var p = Round(card, 10)) using (var b = new Pen(T.Line)) g.DrawPath(b, p);
                using (var f = new Font("Microsoft YaHei", 9.4f, FontStyle.Bold))
                using (var b = new SolidBrush(T.Text))
                    g.DrawString("不会配服务端？", f, b, 12, 8);
                using (var f = new Font("Microsoft YaHei", 8f))
                using (var b = new SolidBrush(T.Sub))
                    g.DrawString("两种说明，点哪个都行", f, b, 12, 30);

                int half = (Width - 24) / 2;
                var r1 = new Rectangle(12, 50, half, Height - 62);
                var r2 = new Rectangle(12 + half + 0, 50, Width - 12 - half - 0, Height - 62);
                _rA = r1; _rB = r2;
                if (_hot == 0) using (var p = Round(r1, 8)) using (var b = new SolidBrush(Color.FromArgb(26, Hues[0]))) g.FillPath(b, p);
                if (_hot == 1) using (var p = Round(r2, 8)) using (var b = new SolidBrush(Color.FromArgb(26, Hues[2]))) g.FillPath(b, p);

                // 左：循环星座（每 8 帧换一套，颜色随之换）
                int idx = ((int)(_ph / 8f)) % Shapes.Length;
                var col = Hues[idx % Hues.Length];
                float gx = r1.X + r1.Width / 2f, gy = r1.Y + 26f, R = Math.Min(r1.Width * 0.42f, 24f);
                var pts = Shapes[idx]; 
                using (var pen = new Pen(Color.FromArgb(120, col), 1f))
                    for (int t = 0; t + 1 < Edges[idx].Length; t += 2)
                    {
                        var a = pts[Edges[idx][t]]; var b2 = pts[Edges[idx][t + 1]];
                        g.DrawLine(pen, gx - R + a[0] * R * 2, gy - R + a[1] * R * 2, gx - R + b2[0] * R * 2, gy - R + b2[1] * R * 2);
                    }
                for (int t = 0; t < pts.Length; t++)
                    Star4(g, gx - R + pts[t][0] * R * 2, gy - R + pts[t][1] * R * 2,
                          2.4f + 1.6f * (0.5f + 0.5f * (float)Math.Sin(_ph * 0.5f + t)), col, _ph * 0.35f + t);
                using (var f = new Font("Microsoft YaHei", 7.6f))
                using (var b = new SolidBrush(T.Sub))
                {
                    string t1 = "做一步动一步演示";
                    g.DrawString(t1, f, b, r1.X + (r1.Width - g.MeasureString(t1, f).Width) / 2, r1.Bottom - 20);
                }

                // 右：跳动的乱码
                var rc = Hues[2];
                using (var f = new Font("Consolas", 7.6f))
                using (var b = new SolidBrush(Color.FromArgb(200, rc)))
                {
                    string gl = "#$%&*+=-<>/\\|01x";
                    int seed = (int)_ph;
                    float blockH = 4 * 14, top = r2.Y + (r2.Height - 20 - blockH) / 2f;
                    for (int i = 0; i < 4; i++)
                    {
                        var sb = new System.Text.StringBuilder();
                        for (int c = 0; c < 10; c++)
                            sb.Append(gl[(Math.Abs(seed * 7 + i * 13 + c * 31) % gl.Length)]);
                        string line = sb.ToString();
                        g.DrawString(line, f, b, r2.X + (r2.Width - g.MeasureString(line, f).Width) / 2f, top + i * 14);
                    }
                }
                using (var f = new Font("Microsoft YaHei", 7.6f))
                using (var b = new SolidBrush(T.Sub))
                {
                    string t2 = "纯小白详细版";
                    g.DrawString(t2, f, b, r2.X + (r2.Width - g.MeasureString(t2, f).Width) / 2, r2.Bottom - 20);
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                int h = _rA.Contains(e.Location) ? 0 : (_rB.Contains(e.Location) ? 1 : -1);
                if (h != _hot) { _hot = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
                base.OnMouseMove(e);
            }
            protected override void OnMouseLeave(EventArgs e) { if (_hot != -1) { _hot = -1; Cursor = Cursors.Default; Invalidate(); } base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (_rA.Contains(e.Location)) Tutorial.Open(FindForm(), Tutorial.Anime);
                else if (_rB.Contains(e.Location)) Tutorial.Open(FindForm(), Tutorial.Detail);
                base.OnMouseDown(e);
            }
        }

        void BuildHome(Panel host)
        {
            host.Controls.Add(new HomeTitle
            {
                Text = "让异地的设备，像在同一张内网里",
                Bounds = new Rectangle(8, 2, 640, 34)
            });


            host.Controls.Add(new Label
            {
                Text = "一条加密的虚拟网线，把异地设备接成同一个内网 —— 联机、共享文件、远程访问都行。",
                Font = T.F(9f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                AutoSize = false,
                BorderStyle = BorderStyle.None,
                TabStop = false,
                Bounds = new Rectangle(12, 40, 660, 22)
            });

            _lblUpdateBanner = new Label
            {
                Text = "",
                Font = T.FB(8.5f),
                ForeColor = T.Warn,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(10, 64, 500, 18),
                Visible = false
            };
            // 只有真的显示「发现新版本」时才可点，避免空白区域吞掉点击
            _lblUpdateBanner.Click += delegate
            {
                if (_lblUpdateBanner.Text.Length == 0) return;
                CheckUpdate(true);
            };
            host.Controls.Add(_lblUpdateBanner);

            // 三张环境卡
            var c1 = NewCard(10, 236, 250, 104, "虚拟网卡", "点击一次即可完成配置");
            var c2 = NewCard(272, 236, 250, 104, "运行权限", "配置网卡需管理员权限");
            var c3 = NewCard(534, 236, 250, 104, "驱动状态", "点此更换虚拟网卡");
            _cNic = c1; _cAdmin = c2; _cDrv = c3;
            c1.RailColor = T.Ok;
            c2.RailColor = T.Warn;
            c3.RailColor = T.Accent;

            // 点「驱动状态」整张卡任意位置都能更换虚拟网卡（含卡片内所有子控件）
            c3.Lift = true;
            c3.Cursor = Cursors.Hand;

            _lblNicState = Big(host, c1, 18, 50);
            _lblNicDetail = Small(host, c1, 18, 76, 214);
            _btnTapHelp = new Btn { Text = "怎么装？", Kind = Btn.Style.Ghost, Bounds = new Rectangle(158, 38, 72, 26), Font = T.F(8.5f) };
            _btnTapHelp.Click += delegate { ShowTapHelp(); };
            c1.Controls.Add(_btnTapHelp);


            _lblAdminState = Big(host, c2, 18, 50);
            _lblAdminDetail = Small(host, c2, 18, 76, 214);
            _btnReAdmin = new Btn { Text = "提权重启", Kind = Btn.Style.Ghost, Bounds = new Rectangle(166, 36, 78, 28), Font = T.F(8.5f) };
            _btnReAdmin.Tag = "以管理员身份重新启动 Vela";
            _btnReAdmin.Click += delegate { RestartAsAdmin(); };
            // 挂到页面而不是卡片上并提到最上层：卡片里的子控件会被后创建的状态文字（检测中…）盖住
            _btnReAdmin.Left = 272 + 166; _btnReAdmin.Top = 236 + 34;
            host.Controls.Add(_btnReAdmin);
            _btnReAdmin.BringToFront();

            _lblDrvState = Big(host, c3, 18, 50);
            _lblDrvDetail = Small(host, c3, 18, 76, 214);
            ClickThrough(c3, delegate { PickNic(); });

            _btnRescan = new Btn { Text = "重新检测", BusyText = "检测中", Kind = Btn.Style.Soft, Bounds = new Rectangle(682, 4, 100, 36), Back = T.Bg };
            _btnRescan.MouseDown += delegate (object s, MouseEventArgs e)
            {
                var fx = EnsureFx();
                if (fx != null) fx.Ripple(ClientRect(_btnRescan), e.Location);
            };
            _btnRescan.Click += delegate
            {
                _btnRescan.Busy = true;
                _btnRescan.BusyText = "检测中";
                _btnRescan.Invalidate();
                Rescan();
                var t = new System.Windows.Forms.Timer { Interval = 700 };
                t.Tick += delegate
                {
                    t.Stop(); t.Dispose();
                    if (_btnRescan != null)
                    {
                        _btnRescan.Busy = false;
                        _btnRescan.Text = "重新检测";
                        _btnRescan.Invalidate();
                        var fx = EnsureFx();
                        if (fx != null)
                        {
                            fx.Flash(ClientRect(_btnRescan.Parent), true);
                            fx.Toast("检测完成 · 状态已更新", 0);
                        }
                    }
                };
                t.Start();
            };
            host.Controls.Add(_btnRescan);

            // 红圈位置：标题/副标题右侧、三张卡上方的空白带，放一颗可点击的粉团。
            // 现在它是常驻挂件：拖动/甩动/吸附，位置记在 ClientPrefs，切页面时跟着当前页走。
            int bx = 604, by = 24;
            int.TryParse(ClientPrefs.Get("blobX", "604"), out bx);
            int.TryParse(ClientPrefs.Get("blobY", "24"), out by);
            bx = Math.Max(6, Math.Min(host.Width - 66, bx));
            by = Math.Max(6, Math.Min(host.Height - 66, by));
            _homeBlob = new PinkBlob
            {
                Bounds = new Rectangle(bx, by, 68, 68),
                DockArea = new Rectangle(6, 6, host.Width - 12, host.Height - 12)
            };
            _homeBlob.Blue = ClientPrefs.Get("homeBlobBlue", "0") == "1";
            _homeBlob.SoundEnabled = ClientPrefs.Get("homeBlobSound", "1") != "0";
            _homeBlob.FirstPress += delegate
            {
                if (_homeBlobHint != null) _homeBlobHint.Visible = false;
            };
            _homeBlob.Moved += delegate { SaveBlobPos(); };
            _homeBlob.LocationChanged += delegate { PositionBlobHint(); };
            var blobMenu = new ContextMenuStrip
            {
                BackColor = T.Card,
                ForeColor = T.Text,
                Font = T.F(9f),
                ShowImageMargin = false,
                ShowCheckMargin = false,
                Renderer = new ToolStripProfessionalRenderer(new VelaMenuColors(T.Light))
            };
            var miColor = new ToolStripMenuItem(
                _homeBlob.Blue ? "切换为粉色团子" : "切换为蓝色团子")
            {
                ForeColor = T.Text
            };
            miColor.Click += delegate
            {
                _homeBlob.Blue = !_homeBlob.Blue;
                miColor.Text = _homeBlob.Blue ? "切换为粉色团子" : "切换为蓝色团子";
                ClientPrefs.Set("homeBlobBlue", _homeBlob.Blue ? "1" : "0");
                _homeBlob.Wake();
                if (_blobOverlay != null) _blobOverlay.RefreshNow();
            };
            var miSound = new ToolStripMenuItem(
                _homeBlob.SoundEnabled ? "声音      ✓" : "声音")
            {
                ForeColor = T.Text
            };
            miSound.Click += delegate
            {
                _homeBlob.SoundEnabled = !_homeBlob.SoundEnabled;
                miSound.Text = _homeBlob.SoundEnabled ? "声音      ✓" : "声音";
                ClientPrefs.Set("homeBlobSound", _homeBlob.SoundEnabled ? "1" : "0");
            };
            blobMenu.Opening += delegate
            {
                miColor.Text = _homeBlob.Blue ? "切换为粉色团子" : "切换为蓝色团子";
                miSound.Text = _homeBlob.SoundEnabled ? "声音      ✓" : "声音";
            };
            blobMenu.Items.Add(miColor);
            blobMenu.Items.Add(new ToolStripSeparator());
            blobMenu.Items.Add(miSound);
            blobMenu.Items.Add(new ToolStripSeparator());
            var miHide = new ToolStripMenuItem("藏起来") { ForeColor = T.Text };
            miHide.Click += delegate { HideBlob(); };
            blobMenu.Items.Add(miHide);
            _homeBlob.ContextMenuStrip = blobMenu;
            _homeBlobHint = new Label
            {
                Text = "点我",
                Font = T.F(7.8f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(678, 34, 34, 18),
                TextAlign = ContentAlignment.MiddleLeft
            };
            PositionBlobHint();

            var c4 = NewCard(10, 352, 382, 138, "约三分钟完成", "首次使用请按下列顺序操作");
            _cGuide = c4;
            c4.IconKind = 1;
            var lines = new[]
            {
                "服务器部署服务端，记录公网 IP 与端口",
                "启动客户端，完成虚拟网卡配置",
                "点击「连接」，显示「已连接」即成功"
            };
            for (int i = 0; i < lines.Length; i++)
            {
                var badge = new StepBadge { Number = i + 1, Bounds = new Rectangle(18, 52 + i * 24, 18, 18) };
                c4.Controls.Add(badge);
                var l = new Label
                {
                    Text = lines[i],
                    Font = T.F(9f),
                    ForeColor = T.Text,
                    BackColor = Color.Transparent,
                    AutoSize = false,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Bounds = new Rectangle(44, 49 + i * 24, 320, 22)
                };
                c4.Controls.Add(l);
            }

            var c5 = NewCard(402, 352, 382, 138, "常见问题", "可在客户端内查阅，无需访问网页");
            _cFaq = c5;
            c5.IconKind = 2;
            var faq = new[]
            {
                "无法连接 → 诊断页逐项定位失败环节",
                "无房间 → 确认组名/密码一致、IP 不重复",
                "安全软件拦截 → 参见误报说明"
            };
            for (int i = 0; i < faq.Length; i++)
            {
                var l = new Label
                {
                    Text = faq[i],
                    Font = T.F(8.6f),
                    ForeColor = T.Sub,
                    BackColor = Color.Transparent,
                    AutoSize = false,
                    Bounds = new Rectangle(54, 50 + i * 22, 314, 20)
                };
                c5.Controls.Add(l);
            }

            // 透明 Label 会按父级底色重绘，若不置顶会把团子切成白带
            if (_homeBlob != null) _homeBlob.BringToFront();
            if (_homeBlobHint != null) _homeBlobHint.BringToFront();
        }

        Card NewCard(int x, int y, int w, int h, string title, string hint)
        {
            var c = new Card { Bounds = new Rectangle(x, y, w, h), Title = title, Hint = hint };
            _pages[0].Controls.Add(c);
            return c;
        }

        /// <summary>把点击事件挂到控件本身 + 它的所有子控件，实现「整张卡都能点」。</summary>
        static void ClickThrough(Control c, EventHandler h)
        {
            c.Click += h;
            c.Cursor = Cursors.Hand;
            foreach (Control ch in c.Controls) ClickThrough(ch, h);
        }

        Label Big(Panel host, Card card, int x, int y)
        {
            var l = new Label
            {
                Text = "检测中…",
                Font = T.FB(15f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(x, y, 216, 26)
            };
            card.Controls.Add(l);
            return l;
        }

        Label Small(Panel host, Card card, int x, int y, int w)
        {
            var l = new Label
            {
                Text = "",
                Font = T.F(8.4f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(x, y, w, 30)
            };
            card.Controls.Add(l);
            return l;
        }

        void ShowTapHelp()
        {
            MessageBox.Show(this,
                "虚拟网卡（TAP-Windows）是 Vela 接入虚拟局域网所需的虚拟硬件，安装一次即可长期使用。\n\n" +
                "1. 打开压缩包里的 driver 文件夹\n" +
                "2. 双击 tap-windows-9.21.2.exe，一路“下一步”\n" +
                "3. 回到首页点“重新检测”，看到绿色对勾就好了\n\n" +
                "若系统已存在该网卡（例如曾安装其他联机工具），无需重复安装，重新检测即可。",
                "安装虚拟网卡", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ============================================================ 连接页
        void BuildConnect(Panel host)
        {
            var left = new Card { Bounds = new Rectangle(8, 64, 360, 430), Title = "连接设置", Hint = "参数填写正确即可接入" };
            _cConnLeft = left;
            host.Controls.Add(left);

            _tbServer = Field(left, 18, 78, 258, "服务器地址", "例如 1.2.3.4:9528");
            _btnSrvPick = new Btn
            {
                Text = "\uE70D",
                Kind = Btn.Style.Soft,
                Bounds = new Rectangle(282, 78, 32, 42),
                Font = T.Ico(11f)
            };
            _btnSrvPick.Click += delegate { PickServer(); };
            left.Controls.Add(_btnSrvPick);
            _tbGroup = Field(left, 18, 142, 294, "组名", "大家约定的名字，区分大小写");
            _tbPass = Field(left, 18, 206, 294, "密码", "和服务端配置文件里的一致");
            _tbPass.UseSystemPasswordChar = true;
            _tbVip = Field(left, 18, 270, 140, "我的虚拟 IP", "10.99.7.7 或 10.99.7.7/24");
            _tbPort = Field(left, 172, 270, 140, "本地端口", "留 0 自动选");

            _cbSavePass = new CheckBox
            {
                Text = "保存密码",
                Font = T.F(8.4f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(18, 318, 120, 18)
            };
            left.Controls.Add(_cbSavePass);

            _cbRelay = new CheckBox
            {
                Text = "强制走服务器中转（不走点对点）",
                Font = T.F(8.8f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(18, 342, 290, 22)
            };
            left.Controls.Add(_cbRelay);

            _btnConn = new Btn { Text = "连接", Bounds = new Rectangle(18, 372, 140, 38) };
            _btnConn.MouseDown += delegate (object s, MouseEventArgs e)
            {
                var fx = EnsureFx();
                if (fx != null) fx.Ripple(ClientRect(_btnConn), e.Location);
            };
            _btnConn.Click += delegate { DoConnect(); };
            left.Controls.Add(_btnConn);

            _btnDisc = new Btn { Text = "断开", Kind = Btn.Style.Ghost, Bounds = new Rectangle(168, 372, 80, 38), Enabled = false };
            _btnDisc.MouseDown += delegate (object s, MouseEventArgs e)
            {
                var fx = EnsureFx();
                if (fx != null) fx.Ripple(ClientRect(_btnDisc), e.Location);
            };
            _btnDisc.Click += delegate { DoDisconnect(); };
            left.Controls.Add(_btnDisc);

            _btnSelfCheck = new Btn { Text = "自检", Kind = Btn.Style.Soft, Bounds = new Rectangle(258, 372, 54, 38), Font = T.F(8.8f) };
            _btnSelfCheck.Click += delegate { Navigate(3); DoDiagnose(); };
            left.Controls.Add(_btnSelfCheck);

            _lblConnHint = new Label
            {
                Text = "",
                Font = T.F(8.2f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(18, 412, 294, 18)
            };
            left.Controls.Add(_lblConnHint);

            var right = new Card { Bounds = new Rectangle(380, 64, 414, 250), Title = "连接过程", Hint = "每一步都验过才算连上" };
            _cConnSteps = right;
            host.Controls.Add(right);
            _stepHost = new Panel { Bounds = new Rectangle(14, 56, 386, 184), BackColor = Color.Transparent, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
            right.Controls.Add(_stepHost);

            var peers = new Card { Bounds = new Rectangle(380, 326, 414, 168), Title = "组内成员", Hint = "" };
            _cConnMembers = peers;
            host.Controls.Add(peers);

            _lvPeers = new ListView
            {
                Bounds = new Rectangle(14, 72, 386, 60),
                View = View.Details,
                FullRowSelect = true,
                HeaderStyle = ColumnHeaderStyle.None,
                BorderStyle = BorderStyle.None,
                BackColor = T.Card,
                ForeColor = T.Text,
                Font = T.F(8.6f)
            };
            _lvPeers.HandleCreated += delegate
            {
                // 原生表头本身会跟着横向滚动走，这里只补一个深色主题，免得深色界面里表头发白
                // 自绘表头：无需系统主题
            };
            _lvPeers.Columns.Add("成员", 132);
            _lvPeers.Columns.Add("虚拟 IP", 88);
            _lvPeers.Columns.Add("方式", 48);
            _lvPeers.Columns.Add("延迟", 58);
            _lvPeers.Columns.Add("丢包", 44);
            _lvPeers.OwnerDraw = false;   // 交给系统画：系统原生绘制，最稳
            _lvPeers.ShowItemToolTips = true;
            _lvPeers.BackColor = T.Card;
            _lvPeers.ForeColor = T.Text;
            // 深色下不再调用 SetWindowTheme：个别系统会把隐藏表头的列分隔线画进列表区域

            var peerMenu = new ContextMenuStrip();
            var miPing = new ToolStripMenuItem("刷新延迟（向该成员发一次探测）");
            miPing.Click += delegate
            {
                if (_link == null) return;
                byte[] mac = null;
                if (_lvPeers.SelectedItems.Count > 0)
                    mac = _lvPeers.SelectedItems[0].Tag as byte[];
                _link.PingPeers(mac);
                AppendLog("INFO", mac == null ? "已向全部成员发起延迟探测" : "已向选中的成员发起延迟探测");
            };
            peerMenu.Items.Add(miPing);
            peerMenu.Items.Add(new ToolStripSeparator());

            var miWinPing = new ToolStripMenuItem("Ping 一 Ping");
            miWinPing.Click += delegate
            {
                var it = _lvPeers.SelectedItems.Count > 0 ? _lvPeers.SelectedItems[0] : null;
                if (it == null) return;
                string vip = it.SubItems.Count > 1 ? it.SubItems[1].Text : "";
                if (string.IsNullOrEmpty(vip) || vip == "-") return;
                string who = it.Text;
                string head = "Ping " + who + "（" + vip + "）连续 10 次";
                using (var dlg = new PingBox(who, vip, head)) dlg.ShowDialog(this);
            };
            peerMenu.Items.Add(miWinPing);

            var miCopyIp = new ToolStripMenuItem("复制虚拟 IP");
            miCopyIp.Click += delegate
            {
                var it = _lvPeers.SelectedItems.Count > 0 ? _lvPeers.SelectedItems[0] : null;
                if (it == null) return;
                string vip = it.SubItems.Count > 1 ? it.SubItems[1].Text : "";
                if (!string.IsNullOrEmpty(vip) && vip != "-") { try { Clipboard.SetText(vip); AppendLog("INFO", "已复制虚拟 IP " + vip); } catch (Exception) { } }
            };
            peerMenu.Items.Add(miCopyIp);

            var miCopyMac = new ToolStripMenuItem("复制 MAC 地址");
            miCopyMac.Click += delegate
            {
                var it = _lvPeers.SelectedItems.Count > 0 ? _lvPeers.SelectedItems[0] : null;
                if (it == null || !(it.Tag is byte[])) return;
                try { Clipboard.SetText(ShortMac((byte[])it.Tag)); AppendLog("INFO", "已复制 MAC"); } catch (Exception) { }
            };
            peerMenu.Items.Add(miCopyMac);

            peerMenu.Items.Add(new ToolStripSeparator());
            var miNick = new ToolStripMenuItem("设置昵称…");
            miNick.Click += delegate { EditNick(); };
            peerMenu.Items.Add(miNick);

            var miRemark = new ToolStripMenuItem("设置备注…");
            miRemark.Click += delegate
            {
                var it = _lvPeers.SelectedItems.Count > 0 ? _lvPeers.SelectedItems[0] : null;
                byte[] mac = it == null ? null : it.Tag as byte[];
                if (mac == null) return;
                string key = "remark_" + ShortMac(mac);
                using (var dlg = new NickDialog(ClientPrefs.Get(key, ""), "设置备注（只对自己显示）", "备注只显示在我这边（蓝色）；对方自己设置的昵称不受影响，留空则恢复显示对方昵称"))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    string val = dlg.Value;
                    if (val.Length == 0) ClientPrefs.Set(key, "");
                    else ClientPrefs.Set(key, val);
                    RefreshPeers();
                    AppendLog("INFO", "已设置备注：" + (val.Length == 0 ? "（清除）" : val));
                }
            };
            peerMenu.Items.Add(miRemark);

            // 右键自己 → 设置昵称；右键别人 → 设置备注 / Ping
            peerMenu.Opening += delegate
            {
                var it = _lvPeers.SelectedItems.Count > 0 ? _lvPeers.SelectedItems[0] : null;
                bool self = false;
                if (it != null && it.Tag is byte[] && _link != null && _link.MyMac != null)
                {
                    byte[] a = (byte[])it.Tag, b = _link.MyMac;
                    if (a.Length >= 6 && b.Length >= 6 && a[0] == b[0] && a[1] == b[1] && a[2] == b[2] && a[3] == b[3] && a[4] == b[4] && a[5] == b[5]) self = true;
                }
                miWinPing.Visible = !self;
                miRemark.Visible = !self;
                miNick.Visible = self;
            };
            _lvPeers.ContextMenuStrip = peerMenu;

            // 点「虚拟 IP」那一列直接复制地址
            _lvPeers.MouseClick += delegate (object s2, MouseEventArgs e2)
            {
                if (e2.Button != MouseButtons.Left) return;
                var hit = _lvPeers.HitTest(e2.Location);
                if (hit.Item == null || hit.SubItem == null) return;
                if (hit.Item.SubItems.IndexOf(hit.SubItem) != 1) return;
                string vip = hit.SubItem.Text;
                if (string.IsNullOrEmpty(vip) || vip == "-") return;
                try { Clipboard.SetText(vip); AppendLog("INFO", "已复制虚拟 IP " + vip); } catch (Exception) { }
            };
            // 表头由自己画：ListView 隐藏原生列头（HeaderStyle.None），
            // 这样根本不存在可拖的列边界，也就不可能出现「把列拖塌叠在一起」。
            _peersHead = new PeersHead
            {
                Source = delegate { return _lvPeers; },
                Bounds = new Rectangle(14, 44, 386, 26)
            };
            peers.Controls.Add(_peersHead);
            _peersHead.BringToFront();

            // 只在「控件尺寸」变化（窗口缩放/布局）时重算；滚动条出现只会改变 ClientSize，
            // 若也在那里重算，会和滚动条出现互相触发，形成死循环并把界面卡死。
            _lvPeers.SizeChanged += delegate { FitLastColumn(); };
            _lvPeers.DrawItem += delegate (object s2, DrawListViewItemEventArgs e2) { e2.DrawDefault = false; };
            FitLastColumn();
            _lvPeers.DrawSubItem += delegate (object s2, DrawListViewSubItemEventArgs e2)
            {
                Color bg = e2.Item.Selected ? Color.FromArgb(46, 94, 138, 255)
                        : (e2.ItemIndex % 2 == 0 ? T.Card : Color.FromArgb(30, 24, 32, 38));
                using (var b = new SolidBrush(bg)) e2.Graphics.FillRectangle(b, e2.Bounds);
                Color fg = T.Text;
                string txt = e2.SubItem.Text;
                if (e2.ColumnIndex == 2) fg = txt == "直连" ? T.Ok : (txt == "中转" ? T.Warn : T.Dim);
                else if (e2.ColumnIndex == 4) fg = txt == "0%" ? T.Ok : T.Bad;
                TextRenderer.DrawText(e2.Graphics, txt, T.F(8.6f),
                    new Rectangle(e2.Bounds.X + 5, e2.Bounds.Y, e2.Bounds.Width - 7, e2.Bounds.Height),
                    fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            peers.Controls.Add(_lvPeers);
            _lvPeersScroll = new MiniListScroll(_lvPeers, true) { Bounds = new Rectangle(14 + 386 - 12, 72, 12, 60) };
            peers.Controls.Add(_lvPeersScroll);
            _lvPeersScroll.BringToFront();

            _lblMyAddr = new Label
            {
                Text = "",
                Font = T.F(8f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(14, 126, 386, 20)
            };
            peers.Controls.Add(_lblMyAddr);
        }

        static void tbFocus(TextBox tb)
        {
            if (tb == null) return;
            tb.Focus();
            tb.SelectionStart = tb.TextLength;
        }

        TextBox Field(Control parent, int x, int y, int w, string caption, string hint)
        {
            var cap = new Label
            {
                Text = caption,
                Font = T.F(8.6f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(x, y - 22)
            };
            parent.Controls.Add(cap);

            var box = new Card
            {
                Bounds = new Rectangle(x, y, w, 42),
                Radius = 10,
                FillColor = T.Card2,
                BorderColor = T.Line,
                Back = T.Card,
                Cursor = Cursors.IBeam
            };
            parent.Controls.Add(box);

            var ph = new Label
            {
                Text = hint,
                Font = T.F(9f),
                ForeColor = T.Dim,
                BackColor = T.Card2,
                AutoSize = false,
                Bounds = new Rectangle(12, 12, w - 26, 20)
            };



            var tb = new TextBox
            {
                Bounds = new Rectangle(12, 12, w - 24, 20),
                BorderStyle = BorderStyle.None,
                BackColor = T.Card2,
                ForeColor = T.Text,
                Font = T.F(10f),
                Text = "",
                TabStop = true
            };
            box.Controls.Add(tb);
            box.Click += delegate { tbFocus(tb); };
            ph.Click += delegate { tbFocus(tb); };
            box.Controls.Add(ph);
            ph.BringToFront();      // 关键：占位文字压在文本框之上，空框时才看得见
            tb.TextChanged += delegate { ph.Visible = tb.Text.Length == 0; if (tb.Text.Length > 0) ph.Visible = false; };
            tb.Enter += delegate { ph.Visible = false; };                 // 拿到焦点就让出位置，光标才看得见
            tb.Leave += delegate { ph.Visible = tb.Text.Length == 0; };
            return tb;
        }


        // ============================================================ 传输页
        void BuildTransfer(Panel host)
        {
            var c = new Card { Bounds = new Rectangle(10, 64, 430, 430), Title = "发送文件", Hint = "支持拖拽添加，或使用下方按钮选择" };
            _cXferLeft = c;
            host.Controls.Add(c);

            c.Controls.Add(new Label
            {
                Text = "收件人",
                Font = T.F(8.6f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(18, 54)
            });

            _peerBar = new Panel { Bounds = new Rectangle(18, 80, 392, 32), BackColor = Color.Transparent };
            c.Controls.Add(_peerBar);
            _btnTo = new Btn { Kind = Btn.Style.Soft, Bounds = new Rectangle(0, 0, 392, 30), Font = T.F(8.6f), Text = "选择收件人…" };
            _btnTo.Click += delegate { ShowPeerMenu(); };
            _peerBar.Controls.Add(_btnTo);

            _dropZone = new Card { Bounds = new Rectangle(18, 118, 392, 118), Radius = 14, Back = T.Card, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            _dropZone.BorderColor = Color.Transparent;
            _dropZone.AllowDrop = true;
            _dropZone.Paint += delegate (object s2, PaintEventArgs e2)
            {
                var g = e2.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(6, 6, _dropZone.Width - 13, _dropZone.Height - 13);
                using (var p = new Pen(_dropHot ? T.Accent : Color.FromArgb(70, 94, 116, 170), _dropHot ? 2.0f : 1.6f))
                {
                    p.DashStyle = DashStyle.Dash;
                    p.DashPattern = new float[] { 5f, 4f };
                    DrawRound(g, p, r, 10);
                }
                using (var f1 = T.FB(10.5f))
                using (var b1 = new SolidBrush(T.Sub))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center };
                    g.DrawString("将文件拖放至此处", f1, b1, new RectangleF(0, 44, _dropZone.Width, 22), sf);
                }
                using (var f2 = T.F(8.4f))
                using (var b2 = new SolidBrush(T.Dim))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center };
                    g.DrawString("不限大小 · 传输完成后自动校验，校验失败的文件将被丢弃", f2, b2, new RectangleF(0, 70, _dropZone.Width, 20), sf);
                }
            };
            // 整窗口接受拖放：用户很少正好落在虚线框里，落在别的控件上就会显示禁止光标
            AllowDrop = true;
            DragEnter += delegate (object s2, DragEventArgs e2)
            {
                e2.Effect = e2.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            };
            DragOver += delegate (object s2, DragEventArgs e2)
            {
                e2.Effect = e2.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                _dropHot = true;
                if (_dropZone != null) _dropZone.Invalidate();
            };
            DragLeave += delegate { _dropHot = false; if (_dropZone != null) _dropZone.Invalidate(); };
            DragDrop += delegate (object s2, DragEventArgs e2)
            {
                _dropHot = false;
                if (_dropZone != null) _dropZone.Invalidate();
                HandleDroppedFiles(e2.Data.GetData(DataFormats.FileDrop) as string[]);
            };

            _dropZone.DragEnter += delegate (object s2, DragEventArgs e2)
            {
                e2.Effect = e2.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                _dropHot = true;
                _dropZone.Invalidate();
            };
            _dropZone.DragLeave += delegate { _dropHot = false; _dropZone.Invalidate(); };
            _dropZone.DragDrop += delegate (object s2, DragEventArgs e2)
            {
                _dropHot = false;
                _dropZone.Invalidate();
                HandleDroppedFiles(e2.Data.GetData(DataFormats.FileDrop) as string[]);
            };
            c.Controls.Add(_dropZone);
            IntPtr zh = _dropZone.Handle;                       // 立刻建句柄，好把拖放钩子挂上
            ChangeWindowMessageFilterEx(zh, 0x0233u, MSGFLT_ALLOW, IntPtr.Zero);
            DragAcceptFiles(zh, true);
            _dropHook = new DropHook { Handler = OnDropFilesMessage };
            _dropHook.AssignHandle(zh);

            _btnPick = new Btn { Text = "选择文件…", Kind = Btn.Style.Primary, Bounds = new Rectangle(18, 244, 112, 32), Font = T.F(8.8f) };
            _btnPick.Click += delegate { PickFile(); };
            c.Controls.Add(_btnPick);

            _btnPickDir = new Btn { Text = "选择文件夹…", Kind = Btn.Style.Soft, Bounds = new Rectangle(136, 244, 104, 32), Font = T.F(8.6f) };
            _btnPickDir.Click += delegate { PickFolder(); };
            c.Controls.Add(_btnPickDir);

            _btnOpenDir = new Btn { Text = "接收目录", Kind = Btn.Style.Ghost, Bounds = new Rectangle(246, 244, 108, 32), Font = T.F(8.6f) };
            _btnOpenDir.Click += delegate { OpenSaveDir(); };
            c.Controls.Add(_btnOpenDir);

            _btnChangeDir = new Btn { Text = "更改", Kind = Btn.Style.Ghost, Bounds = new Rectangle(322, 336, 46, 18), Font = T.F(7.4f) };
            _btnChangeDir.Click += delegate { ChangeSaveDir(); };
            c.Controls.Add(_btnChangeDir);

            _lblSaveDir = new Label
            {
                Font = T.F(7.6f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                AutoEllipsis = true,
                Bounds = new Rectangle(18, 338, 300, 16),
                Text = "保存到 " + _hub.SaveDir
            };
            // 只做展示：点它不弹选择框，换目录统一走右边的「更改」按钮
            c.Controls.Add(_lblSaveDir);
            _tip.SetToolTip(_lblSaveDir, "收到的文件会存在这里；要换目录点右边的「更改」");

            // ---- 限速 ----
            c.Controls.Add(new Label
            {
                Text = "限速",
                Font = T.F(8.4f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(18, 288)
            });
            string[] lims = { "不限", "2 MB/s", "5 MB/s", "10 MB/s" };
            int[] limVal = { 0, 2048, 5120, 10240 };
            for (int i = 0; i < lims.Length; i++)
            {
                int idx = i;
                var b = new Btn
                {
                    Text = lims[i],
                    Kind = i == 0 ? Btn.Style.Soft : Btn.Style.Ghost,
                    Toggled = i == 0,
                    Bounds = new Rectangle(52 + i * 82, 284, 76, 26),
                    Font = T.F(8.2f)
                };
                b.Click += delegate
                {
                    _hub.LimitKBps = limVal[idx];
                    for (int k = 0; k < _limBtns.Length; k++)
                    {
                        _limBtns[k].Kind = k == idx ? Btn.Style.Soft : Btn.Style.Ghost;
                        _limBtns[k].Toggled = k == idx;
                        _limBtns[k].Invalidate();
                    }
                    AppendLog("INFO", "发送限速 = " + (limVal[idx] == 0 ? "不限" : lims[idx]));
                };
                _limBtns[i] = b;
                c.Controls.Add(b);
            }

            c.Controls.Add(new Label
            {
                Text = "支持多文件队列 · 中断后重新发送将自动续传",
                Font = T.F(8.2f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(18, 316)
            });

            var note = new Card { Bounds = new Rectangle(18, 360, 392, 130), Title = "速度由三方决定", Hint = "链路物理上限，不是软件限速", Back = T.Card, ClampBottom = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            _noteCard = note;
            note.Paint += delegate (object s2, PaintEventArgs e2)
            {
                string[] lines =
                {
                    "① 发送方上行带宽（家庭宽带 30–100 Mbps）",
                    "② 接收方下行带宽",
                    "③ 经中转时：服务端出网带宽（1–5 Mbps）",
                    "直连优先；都在 NAT 后走中转，上限即服务器带宽。"
                };
                // 高度不够时自动压缩行距与字号，保证四行都在卡片内，不被底边裁掉
                bool tight = note.Height < 112;
                float fs = tight ? 7.4f : 8.3f;
                float step = tight ? 11.5f : 14f;
                for (int i = 0; i < lines.Length; i++)
                {
                    float y = 50 + i * step;
                    if (y + fs * 1.6f > note.Height - 4) break;   // 实在放不下就不画这一行
                    using (var f = T.F(fs))
                    using (var b = new SolidBrush(i == 0 || i == 1 || i == 2 ? T.Sub : T.Dim))
                        e2.Graphics.DrawString(lines[i], f, b, new PointF(18, y));
                }
            };
            c.Controls.Add(note);
            c.SizeChanged += delegate { SyncXferChildren(); };   // 兜底：父卡片尺寸变化时立即纠正

            var c2 = new Card { Bounds = new Rectangle(450, 64, 334, 430), Title = "传输记录", Hint = "点击已完成记录可直接打开对应文件" };
            _cXferRight = c2;
            _cbAllowTx = new CheckBox
            {
                Text = "允许收发文件",
                Font = T.F(8.2f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(210, 22, 130, 20)
            };
            _cbAllowTx.Checked = ClientPrefs.Get("allowtx", "0") == "1";
            _cbAllowTx.CheckedChanged += delegate
            {
                ClientPrefs.Set("allowtx", _cbAllowTx.Checked ? "1" : "0");
                if (_hub != null) _hub.AllowReceive = _cbAllowTx.Checked;
                AppendLog("INFO", _cbAllowTx.Checked ? "已打开文件传输通道" : "已关闭文件传输通道");
            };
            _cXferLeft.Controls.Add(_cbAllowTx);
            if (_hub != null) _hub.AllowReceive = _cbAllowTx.Checked;
            host.Controls.Add(c2);

            _txList = new TxList { Bounds = new Rectangle(14, 56, 306, 362), Hub = _hub, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
            _txList.OpenAsked += delegate (TransferItem it) { OpenPath(it.Incoming ? it.Path : it.Path); };
            c2.Controls.Add(_txList);

            _btnTxClear = new Btn { Text = "清空记录", Kind = Btn.Style.Ghost, Bounds = new Rectangle(14, 428, 88, 30), Font = T.F(8.4f) };
            _btnTxClear.Anchor = AnchorStyles.Left;
            _btnTxClear.Click += delegate
            {
                _hub.ClearFinished();
                _txList.Invalidate();
            };
            c2.Controls.Add(_btnTxClear);

            _lblTxSelf = new Label
            {
                Text = "本机接收端口 " + TransferHub.DefaultPort,
                Font = T.F(8.2f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(c2.Width - 226, 446, 190, 18),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Left | AnchorStyles.Right
            };
            c2.Controls.Add(_lblTxSelf);
            RefreshPeerCombo();
        }

        // 延迟文案：测到就显示毫秒；连续探测无应答（如服务端尚未支持转发探测帧）显示「未知」，避免永远「测量中」
        static string RttText(Peer p)
        {
            if (p.Rtt >= 0) return p.Rtt.ToString("0") + " ms";
            return p.ProbeTries >= 3 ? "未知" : "测量中";
        }

        static void DrawRound(Graphics g, Pen p, Rectangle r, int rad)
        {
            var path = new GraphicsPath();
            int d = rad * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            g.DrawPath(p, path);
            path.Dispose();
        }

        void RefreshPeerCombo()
        {
            if (_peerBar == null || _btnTo == null) return;
            var want = new List<string>();
            if (_link.State == "已连接")
            {
                foreach (var p in _link.Peers())
                    if (p.Vip != null) want.Add(p.Vip.ToString());
            }
            string sig = string.Join(",", want.ToArray());
            if (sig == _peerSig) return;
            _peerSig = sig;

            if (want.Count == 0)
            {
                _selPeer = "";
                _btnTo.Text = "暂无其他成员 · 对方加入同一组后显示";
                _btnTo.Enabled = false;
                _btnTo.Kind = Btn.Style.Soft;
                _btnTo.Invalidate();
                return;
            }
            if (_selPeer.Length == 0 || !want.Contains(_selPeer)) _selPeer = want[0];
            _btnTo.Enabled = true;
            UpdateToButton();
        }

        void UpdateToButton()
        {
            if (_btnTo == null) return;
            if (_selPeer.Length == 0)
            {
                _btnTo.Text = "选择收件人…";
                _btnTo.Kind = Btn.Style.Soft;
            }
            else
            {
                _btnTo.Text = "收件人：" + _selPeer + "    ▾";
                _btnTo.Kind = Btn.Style.Ghost;
            }
            _btnTo.Invalidate();
        }

        void ShowPeerMenu()
        {
            if (_link.State != "已连接") return;
            var peers = new List<Peer>();
            foreach (var p in _link.Peers()) if (p.Vip != null) peers.Add(p);
            if (peers.Count == 0) return;

            var menu = new ContextMenuStrip
            {
                ShowImageMargin = false,
                BackColor = T.Card,
                ForeColor = T.Text,
                Font = T.F(8.8f),
                Renderer = new ToolStripProfessionalRenderer(new VelaMenuColors(T.Light))
            };
            foreach (var p in peers)
            {
                string ip = p.Vip.ToString();
                var it = new ToolStripMenuItem(ip + (p.Direct ? "   · 直连" : "   · 中转"))
                {
                    Checked = ip == _selPeer,
                    CheckOnClick = false
                };
                it.Click += delegate { SelectPeer(ip); };
                menu.Items.Add(it);
            }
            // 关键：Dispose 必须延后一帧。Closed 事件会先于菜单项 Click 到达，
            // 立刻销毁会让 Click 落在已释放的菜单上 —— 表现为“选了但还是显示旧收件人”，
            // 并在下一次访问时报 “无法访问已释放的对象。对象名: ContextMenuStrip”。
            menu.Closed += delegate
            {
                try { BeginInvoke((Action)(delegate { try { menu.Dispose(); } catch (Exception) { } })); }
                catch (Exception) { try { menu.Dispose(); } catch (Exception) { } }
            };
            menu.Show(_btnTo, new Point(0, _btnTo.Height + 4));
        }

        void SelectPeer(string ip)
        {
            _selPeer = ip;
            UpdateToButton();
        }

        string PickedPeer()
        {
            if (_link.State != "已连接") return null;
            var peers = _link.Peers();
            if (peers.Count == 0) return null;
            if (_selPeer.Length > 0) return _selPeer;
            foreach (var p in peers) if (p.Vip != null) return p.Vip.ToString();
            return null;
        }

        void PickFile()
        {
            if (_link.State != "已连接") { MessageBox.Show(this, "先点「连接」，连上之后再发文件。", "还没连接"); return; }
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "选择要发送的文件";
                dlg.Filter = "所有文件 (*.*)|*.*";
                dlg.CheckFileExists = true;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                SendOne(dlg.FileName);
            }
        }

        void PickFolder()
        {
            if (_link.State != "已连接")
            {
                MessageBox.Show(this, "先点「连接」，连上之后再发文件。", "还没连接");
                return;
            }
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "选择要发送的文件夹（会先打包成 zip 再传）";
                dlg.ShowNewFolderButton = false;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                SendOne(dlg.SelectedPath);
            }
        }

        void SendOne(string path) { SendOne(path, null); }

        void SendOne(string path, string forcedPeer)
        {
            if (_link.State != "已连接")
            {
                MessageBox.Show(this, "先点「连接」，连上之后再发文件。", "还没连接");
                return;
            }
            string ip = forcedPeer ?? PickedPeer();
            if (ip == null)
            {
                MessageBox.Show(this, "当前组内没有其他成员。\r\n\r\n请确认对方已填写相同的组名与密码，并已完成连接。", "无可发送对象");
                return;
            }
            try
            {
                TransferItem it = _hub.Enqueue(path, ip);
                if (it != null)
                    AppendLog("INFO", "已加入发送队列：" + it.Name + " → " + ip);
                Navigate(2);
                if (_txList != null) _txList.Invalidate();
            }
            catch (Exception ex) { MessageBox.Show(this, "发送失败：" + ex.Message, "传输"); }
        }

        void ChangeSaveDir()
        {
            using (var d = new FolderBrowserDialog())
            {
                d.Description = "选择接收到的文件保存到哪里";
                d.ShowNewFolderButton = true;
                try
                {
                    if (Directory.Exists(_hub.SaveDir)) d.SelectedPath = _hub.SaveDir;
                }
                catch (Exception) { }

                if (d.ShowDialog(this) != DialogResult.OK) return;
                string p = (d.SelectedPath ?? "").Trim();
                if (p.Length == 0) return;

                try
                {
                    Directory.CreateDirectory(p);
                    _hub.SaveDir = p;
                    ClientPrefs.Set("recvdir", p);
                    if (_lblSaveDir != null)
                    {
                        _lblSaveDir.Text = "保存到：" + p;
                        _tip.SetToolTip(_lblSaveDir, p + "（点这里可以换）");
                    }
                    AppendLog("INFO", "接收目录改为：" + p);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "这个位置不能用：" + ex.Message + "\n\n换一个文件夹试试。", "接收目录");
                }
            }
        }

        void OpenSaveDir()
        {
            try
            {
                Directory.CreateDirectory(_hub.SaveDir);
                Process.Start("explorer.exe", "\"" + _hub.SaveDir + "\"");
            }
            catch (Exception ex) { MessageBox.Show(this, "打开文件夹失败：" + ex.Message); }
        }

        static void OpenPath(string p)
        {
            try
            {
                if (string.IsNullOrEmpty(p)) return;
                if (File.Exists(p)) Process.Start("explorer.exe", "/select,\"" + p + "\"");
                else { string d = Path.GetDirectoryName(p); if (Directory.Exists(d)) Process.Start("explorer.exe", "\"" + d + "\""); }
            }
            catch (Exception) { }
        }

        // ============================================================ 诊断页
        void BuildDiag(Panel host)
        {
            var c = new Card { Bounds = new Rectangle(10, 64, 774, 430), Title = "自检", Hint = "从头到尾跑一遍，哪一步红了就是哪一步的问题" };
            _cDiag = c;
            host.Controls.Add(c);

            _btnDiag = new Btn { Text = "开始自检", Bounds = new Rectangle(18, 56, 110, 36) };
            _btnDiag.Click += delegate { DoDiagnose(); };
            c.Controls.Add(_btnDiag);

            _btnDiagSave = new Btn { Text = "保存报告", Kind = Btn.Style.Soft, Bounds = new Rectangle(136, 56, 96, 36) };
            _btnDiagSave.Click += delegate { SaveDiag(); };
            c.Controls.Add(_btnDiagSave);

            _btnDiagCopy = new Btn { Text = "复制结果", Kind = Btn.Style.Soft, Bounds = new Rectangle(240, 56, 96, 36) };
            _btnDiagCopy.Click += delegate
            {
                try
                {
                    if (_natView != null && _natView.Visible && _natLast != null)
                        Clipboard.SetText("NAT 类型：" + _natLast.Kind + "（打洞成功率 " + _natLast.PunchText + "）\n" +
                                          _natLast.Detail + "\n结论：" + _natLast.Advice);
                    else Clipboard.SetText(_tbDiag.Text);
                    _lblDiagHint.Text = "已复制到剪贴板";
                }
                catch (Exception) { }
            };
            c.Controls.Add(_btnDiagCopy);

            _btnNat = new Btn { Text = "NAT 类型", Kind = Btn.Style.Soft, Bounds = new Rectangle(344, 56, 96, 36) };
            _btnNat.Click += delegate { RunNatTest(); };
            c.Controls.Add(_btnNat);

            _btnFw = new Btn { Text = "一键放行", Kind = Btn.Style.Soft, Bounds = new Rectangle(448, 56, 112, 36) };
            _btnFw.Click += delegate { DoFirewallAllow(); };
            c.Controls.Add(_btnFw);

            _lblDiagHint = new Label
            {
                Text = "只加 Vela 白名单规则，可重复点",
                Font = T.F(8.6f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(570, 62, 190, 20)
            };
            c.Controls.Add(_lblDiagHint);

            _natView = new NatView { Visible = false };
            c.Controls.Add(_natView);

            _tbDiag = new RichTextBox
            {
                Bounds = new Rectangle(18, 104, 726, 380),
                BorderStyle = BorderStyle.None,
                BackColor = T.Card2,
                ForeColor = T.Sub,
                Font = new Font(T.MonoFont, 9.5f),
                ReadOnly = true,
                DetectUrls = false,
                WordWrap = false,
                ScrollBars = RichTextBoxScrollBars.None
            };
            c.Controls.Add(_tbDiag);

            _diagScroll = new MiniScroll(_tbDiag, false);
            _diagScroll.Bounds = new Rectangle(744, 106, 12, 376);
            c.Controls.Add(_diagScroll);
            _lblDiagEmpty = new Label
            {
                Text = "尚未执行自检。\n\n" +
                       "点击上方「开始自检」，客户端将依次检查：\n" +
                       "   1  本机环境（管理员权限 / 虚拟网卡 / 驱动）\n" +
                       "   2  服务端地址与端口可达性\n" +
                       "   3  挑战应答认证（组名与密码）\n" +
                       "   4  回声往返（确认服务端实际转发能力）\n" +
                       "   5  成员列表与本机地址\n\n" +
                       "每项均标注 [ OK ] 或 [FAIL]，并给出失败原因。",
                Font = T.F(9.2f),
                ForeColor = T.Dim,
                BackColor = T.Input,
                AutoSize = false,
                Padding = new Padding(10, 8, 0, 0),
                Bounds = new Rectangle(28, 110, 724, 214)
            };
            c.Controls.Add(_lblDiagEmpty);
            _lblDiagEmpty.BringToFront();
        }

        // ============================================================ 日志页
        void BuildLog(Panel host)
        {
            var c = new Card { Bounds = new Rectangle(10, 64, 774, 430), Title = "运行日志", Hint = "排查问题时把这里的内容发出来" };
            _cLog = c;
            host.Controls.Add(c);

            // 工具条：分段按钮 + 过滤框 + 操作按钮，整体作为一个小组自适应排列
            _logTools = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Location = new Point(16, 54),
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            c.Controls.Add(_logTools);

            string[] segs = { "全部", "信息", "警告", "错误" };
            for (int i = 0; i < segs.Length; i++)
            {
                int idx = i;
                var b = new Btn
                {
                    Text = segs[i],
                    Kind = i == 0 ? Btn.Style.Soft : Btn.Style.Ghost,
                    Size = new Size(52, 28),
                    Margin = new Padding(0, 0, 6, 0),
                    Font = T.F(8.5f)
                };
                b.Click += delegate { SetLogLevel(idx); };
                _segBtns[i] = b;
                _logTools.Controls.Add(b);
            }

            _tbFind = new TextBox
            {
                Text = FindPlaceholder,
                Size = new Size(150, 24),
                Margin = new Padding(8, 0, 6, 0),
                BorderStyle = BorderStyle.None,
                BackColor = T.Card,
                ForeColor = T.Dim,
                Font = T.F(8.6f)
            };
            _tbFind.GotFocus += delegate
            {
                if (_tbFind.Text == FindPlaceholder) { _tbFind.Text = ""; _tbFind.ForeColor = T.Text; }
            };
            _tbFind.LostFocus += delegate
            {
                if (_tbFind.Text.Trim().Length == 0) { _tbFind.Text = FindPlaceholder; _tbFind.ForeColor = T.Dim; }
            };
            _logTools.Controls.Add(_tbFind);
            _tbFind.TextChanged += delegate { FlushLog(); };

            var btnFind = new Btn { Text = "筛选", Kind = Btn.Style.Soft, Size = new Size(54, 28), Margin = new Padding(0, 0, 6, 0), Font = T.F(8.5f) };
            btnFind.Click += delegate { FlushLog(); };
            _logTools.Controls.Add(btnFind);

            _btnLogSave = new Btn { Text = "保存", Kind = Btn.Style.Soft, Size = new Size(54, 28), Margin = new Padding(0, 0, 6, 0), Font = T.F(8.5f) };
            _btnLogSave.Click += delegate { SaveLog(); };
            _logTools.Controls.Add(_btnLogSave);

            _btnLogClear = new Btn { Text = "清空", Kind = Btn.Style.Ghost, Size = new Size(54, 28), Margin = new Padding(0, 0, 0, 0), Font = T.F(8.5f) };
            _btnLogClear.Click += delegate { _tbLog.Clear(); };
            _logTools.Controls.Add(_btnLogClear);

            var auto = new CheckBox
            {
                Text = "自动滚动",
                Checked = true,
                Font = T.F(8.6f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(660, 20, 84, 20),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            auto.CheckedChanged += delegate { _autoScroll = auto.Checked; };
            c.Controls.Add(auto);

            _btnLogReport = new Btn { Text = "上报日志", Kind = Btn.Style.Primary, Size = new Size(104, 28), Margin = new Padding(10, 0, 0, 0), Font = T.F(8.2f) };
            _btnLogReport.Click += delegate { DoReport(); };
            _logTools.Controls.Add(_btnLogReport);

            _tbLog = new RichTextBox
            {
                Bounds = new Rectangle(18, 96, 726, 388),
                BorderStyle = BorderStyle.None,
                BackColor = T.Card2,
                ForeColor = T.Sub,
                Font = new Font(T.MonoFont, 9f),
                ReadOnly = true,
                DetectUrls = false,
                WordWrap = false,
                ScrollBars = RichTextBoxScrollBars.None
            };
            c.Controls.Add(_tbLog);

            _logScroll = new MiniScroll(_tbLog, false);
            _logScroll.Bounds = new Rectangle(744, 98, 12, 384);
            c.Controls.Add(_logScroll);
            _lblLogEmpty = new Label
            {
                Text = "日志将在此处滚动显示。若连接失败，可优先查看以下信息：\n" +
                       "   · 正在连接：请检查服务器地址与端口\n" +
                       "   · 挑战失败：组名或密码不正确\n" +
                       "   · 回声超时：服务端未转发，或被防火墙拦截",
                Font = T.F(8.8f),
                ForeColor = T.Dim,
                BackColor = T.Card2,
                AutoSize = false,
                Bounds = new Rectangle(28, 104, 640, 80)
            };
            c.Controls.Add(_lblLogEmpty);
            _lblLogEmpty.BringToFront();
        }

        // ============================================================ 帮助
        void BuildHelp(Panel host)
        {
            _help = new HelpView(host.Width, host.Height);


            host.Controls.Add(_help.TocCard);
            host.Controls.Add(_help.BodyCard);
            _help.Layout(host.Width, host.Height);
        }

        // ============================================================ 关于页
        void BuildAbout(Panel host)
        {
            var c = new Card { Bounds = new Rectangle(10, 6, 774, 276), Title = "" };
            _cAboutTop = c;
            host.Controls.Add(c);

            var logo = new Card { Bounds = new Rectangle(22, 12, 76, 76), Radius = 18, FillColor = T.Card, BorderColor = T.Card, RestShadow = false, NoHighlight = true };
            logo.Paint += delegate (object s, PaintEventArgs e)
            {
                var ib = T.AppLogo(76);
                if (ib != null)
                {
                    e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    int w = (int)(ib.Width * 1.55f), h = (int)(ib.Height * 1.55f);
                    e.Graphics.DrawImage(ib, new Rectangle((76 - w) / 2, (76 - h) / 2, w, h));
                }
            };
            logo.Cursor = Cursors.Hand;
            logo.Click += delegate { ShowBlob(); };
            c.Controls.Add(logo);

            var abTitle = new T.BrandTitle { TitleF = T.HupoFont(30f), Location = new Point(120, 24), Cursor = Cursors.Hand };
            abTitle.OnDrag = delegate { }; abTitle.OnDbl = delegate { };
            // 点「Vela」这几个字：播放《Vela 的名字》动画故事
            abTitle.Click += delegate { Tutorial.Open(this, Tutorial.Movie); };
            c.Controls.Add(abTitle);
            abTitle.AutoFit();

            _lblAboutVer = new Label
            {
                Text = "版本 " + Brand.Version + " · " + Brand.ProtoName,
                Font = T.F(9f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(120, 70)
            };
            c.Controls.Add(_lblAboutVer);

            c.Controls.Add(new Label
            {
                Text = "一个自带服务端的虚拟局域网工具：组内设备互相可见，像接在同一个路由器下。\n" +
                       "全部数据处理均在自有服务端与本地客户端之间完成，不经过第三方。",
                Font = T.F(9f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(24, 96, 726, 44)
            });

            var btnRepo = new Btn { Text = "GitHub 仓库", Kind = Btn.Style.Primary, Bounds = new Rectangle(24, 150, 118, 32), Font = T.F(8.6f) };
            btnRepo.Click += delegate { OpenUrl(Brand.RepoUrl); };
            c.Controls.Add(btnRepo);

            var btnIss = new Btn { Text = "问题反馈", Kind = Btn.Style.Ghost, Bounds = new Rectangle(238, 150, 80, 32), Font = T.F(8.6f) };
            btnIss.Click += delegate { OpenUrl(Brand.IssuesUrl); };
            c.Controls.Add(btnIss);

            var btnVer = new Btn { Text = "历史版本", Kind = Btn.Style.Ghost, Bounds = new Rectangle(150, 150, 80, 32), Font = T.F(8.6f) };
            btnVer.Click += delegate
            {
                using (var f = new VersionsForm()) f.ShowDialog(this);
            };
            c.Controls.Add(btnVer);

            _btnAboutUpd = new Btn { Text = "检查更新", BusyText = "检查中", Kind = Btn.Style.Primary, Bounds = new Rectangle(326, 150, 96, 32), Font = T.F(8.6f) };
            _btnAboutUpd.Click += delegate { CheckUpdate(true); };
            c.Controls.Add(_btnAboutUpd);

            var btnMirror = new Btn { Text = "更新源", Kind = Btn.Style.Ghost, Bounds = new Rectangle(430, 150, 80, 32), Font = T.F(8.6f) };
            btnMirror.Click += delegate
            {
                using (var f = new MirrorForm()) f.ShowDialog(this);
            };
            c.Controls.Add(btnMirror);

            var btnTutorial = new Btn { Text = "新手教程", Kind = Btn.Style.Ghost, Bounds = new Rectangle(516, 150, 96, 32), Font = T.F(8.6f) };
            btnTutorial.Click += delegate { if (!Tutorial.Open(this)) SetState(_link.State); };
            c.Controls.Add(btnTutorial);

            c.Controls.Add(new Label
            {
                Text = "开源声明：本项目以 MIT 许可开源，全部代码公开可审；不收集任何信息、不上传日志、不内置统计，仅连接用户自行配置的服务端。\r\n" +
                       "请在合法范围内使用，不得用于未授权的访问或突破他人网络限制。问题与建议发到 " + ReportMaker.MailTo + "。",
                Font = T.F(8.3f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(24, 194, 726, 46)
            });

            c.Controls.Add(new Label
            {
                Text = Brand.Copyright + "   ·   " + Brand.RepoUrl,
                Font = T.F(8f),
                ForeColor = Color.FromArgb(90, 100, 120),
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(24, 244, 726, 18)
            });

            // 关于页可视高度不固定：下半卡按剩余空间撑满，避免卡片底边被页面裁掉导致最后几行看不见
            int pageH = host.Height;
            int c2H = Math.Max(150, pageH - 296);
            var c2 = new Card { Bounds = new Rectangle(10, 290, 774, c2H), Title = "更新记录", Hint = "当前是 " + Brand.Version };
            _cAboutBottom = c2;
            host.Controls.Add(c2);

            var notes = new[]
            {
                "1.7.7   新增「一键放行」防火墙（只加 ICMPv4 + UDP 9530 规则，可重复点）；修复音量合成器默认图标（ICO 小尺寸改 BMP）；修复新设备能进组但 ping 不通（MAC 取成派生 02:xx）；右键菜单去掉括号说明",
                "1.7.6   右键成员可 Ping 10 次、点虚拟 IP 复制地址、可设昵称（悬停看 MAC）；修复重连后 TAP 打开失败与丢包下频繁断线",
                "1.7.5   首页两种说明入口（星座轮播/乱码）、双教程与《Vela 的名字》动画内嵌、关于页点标题全屏播放",
                "1.7.4   修复：不勾保存密码时连不上；团子改为隐藏彩蛋（导航/关于页图标唤出）；甩出速度减半",
                "1.7.3   修复：收件人下拉选择不生效/点空处闪退、失败原因显示不全、拖放落点受限",
                "1.7.2   修复：切主题会重复连接、丢「保存密码」勾选、窗口自动缩小",
                "1.7.1   动效与手感：开屏、按钮动效、自绘滚动条、捏捏团子、音效、卡片质感",
                "1.7.0   弹窗改浅粉底与玻璃化顶栏；关于页更新记录自适应；换双团子图标",
                "1.6.10   换新图标（双团子，含 16–256 七个尺寸）",
                "1.6.9   传输安全：保存密码开关、允许收发文件总开关（默认关）、右键取消",
                "1.6.8   传输体验：整窗拖放、行内取消、剩余时间改用平均速度",
                "1.6.7   修复丢包率虚高（ping 正常却显示 60%）",
                "1.6.6   修复长时间挂机后进程无提示消失（异步 IO 破坏托管堆）",
                "1.6.5   长连接稳定性：自动重连、日志上限、保活看门狗",
                "1.6.4   新增 NAT 类型检测；服务端支持 --nat-port",
                "1.6.3   界面修复：占位提示、切页空白、关于页遮挡、更新弹窗双开",
                "1.6.2   状态栏服务器延迟改为实时（含抖动）",
                "1.6.1   修复连接一段时间后闪退；版本信息写入 exe",
                "1.6.0   五个根因全修：媒体状态 IOCTL、重叠 IO、身份 MAC、地址冲突、断开删 IP",
                "1.5.10   修复断开后网卡掉 169.254，导致「显示已连接却 ping 不通」",
                "1.5.9   诊断增强：虚拟 IP 是否生效一眼可见",
                "1.5.8   补对端存活判定与探测节奏",
                "1.5.7   修复双方都收到 ARP 请求却不回，ping 卡在解析",
                "1.5.6   修复「连上却 ping 不通」（重放窗口误杀）；断开还原系统改动",
                "1.5.5   发现类组播（mDNS/LLMNR/SSDP）按广播转发，游戏局域网列表能刷出",
                "1.5.4   传输页接收目录可自定义",
                "1.5.3   修复「检查更新」按钮一直停在检查中",
                "1.5.2   更新源多路兜底；说明 SmartScreen 的真实触发条件",
                "1.5.1   更新源多路兜底：自有镜像 → 国内加速 → GitHub",
                "1.5.0   虚拟网卡改重叠 IO，根治写回卡住与断开卡死"
            };
            // 用 RichTextBox 承载（和诊断/日志页同一种控件，那两页显示正常）；
            // 自绘卡片上既不能放透明 Label、Paint 也被卡片自身覆盖，这条最稳。
            int notesH = Math.Max(56, c2H - 100);   // 高度按卡片算，底部留足空间，避免滚到底最后一行被裁
            var notesBox = new RichTextBox
            {
                Bounds = new Rectangle(18, 56, 726, notesH),
                BorderStyle = BorderStyle.None,
                BackColor = T.Card,
                ForeColor = T.Sub,
                Font = T.F(8.6f),
                ReadOnly = true,
                DetectUrls = false,
                WordWrap = false,
                ScrollBars = RichTextBoxScrollBars.None,
                Text = string.Join("\n", notes) + "\n\n"
            };
            c2.Controls.Add(notesBox);
            notesBox.BringToFront();
            _aboutNotes = notesBox;

            var notesScroll = new MiniScroll(notesBox, true);
            notesScroll.Bounds = new Rectangle(744, 58, 12, Math.Max(20, notesH - 4));
            c2.Controls.Add(notesScroll);
            _aboutNotesScroll = notesScroll;

            // 正文框底部补一条细线：既收住内容，也告诉用户「这里可以往下滚」
            c2.Paint += delegate (object s0, PaintEventArgs e0)
            {
                using (var p = new Pen(T.Line))
                    e0.Graphics.DrawLine(p, 18, c2H - 14, 756, c2H - 14);
            };
        }

        // ============================================================ 状态栏
        void BuildStatusBar()
        {
            var bar = new Panel { Bounds = new Rectangle(0, H - StatusH, W, StatusH), BackColor = T.Bar };
            _statusBar = bar;
            bar.Paint += delegate (object s0, PaintEventArgs e0)
            {
                using (var p = new Pen(T.Line))
                    e0.Graphics.DrawLine(p, 0, 0, bar.Width, 0);
            };
            _status = bar;
            Controls.Add(bar);

            _dot = new Label
            {
                Text = "●",
                Font = T.F(10f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(16, 9)
            };
            bar.Controls.Add(_dot);

            _lblState = new Label
            {
                Text = "未连接",
                Font = T.F(9f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(34, 10)
            };
            bar.Controls.Add(_lblState);

            _lblRight = new Label
            {
                Text = "",
                Font = T.F(8.6f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleRight,
                Bounds = new Rectangle(W - 480, 8, 464, 20)
            };
            _lblRight.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bar.Controls.Add(_lblRight);
        }

        // ============================================================ 状态与刷新
        void Safe(Action a)
        {
            try
            {
                if (IsDisposed) return;
                if (InvokeRequired) BeginInvoke(a);
                else a();
            }
            catch (Exception) { }
        }

        /// <summary>团子可活动的页面区域（主窗客户区坐标）。</summary>
        public Rectangle BlobArea
        {
            get
            {
                if (_pages != null && _pages.Length > 0 && _pages[0] != null)
                    return _pages[0].Bounds;
                return new Rectangle(NavW, BarH, Width - NavW, Height - BarH - StatusH);
            }
        }

        BlobOverlay EnsureBlobOverlay()
        {
            if (!_blobWanted)
            {
                if (_homeBlob != null) _homeBlob.Visible = false;
                if (_homeBlobHint != null) _homeBlobHint.Visible = false;
                if (_blobOverlay != null && !_blobOverlay.IsDisposed) _blobOverlay.Hide();
                return null;
            }
            if (_homeBlob == null || !IsHandleCreated) return null;
            if (_blobOverlay == null || _blobOverlay.IsDisposed)
            {
                _blobOverlay = new BlobOverlay(this, _homeBlob);
                _blobOverlay.ContextMenuStrip = _homeBlob.ContextMenuStrip;
                _blobOverlay.Show();
            }
            return _blobOverlay;
        }

        // 唤起团子：重复调用无副作用（已经在就只前置一次），避免反复点导致多份/抖动
        void ShowBlob()
        {
            _blobWanted = true;
            if (_blobOverlay != null && !_blobOverlay.IsDisposed) _blobOverlay.Suppressed = false;
            if (_homeBlob != null)
            {
                _homeBlob.Visible = true;
                AttachBlobToPage(_page);
                _homeBlob.Wake();
            }
            var ov = EnsureBlobOverlay();
            if (ov == null) return;
            if (!ov.Visible) ov.Show();
            ov.RefreshNow();
        }

        void HideBlob()
        {
            _blobWanted = false;
            if (_blobOverlay != null && !_blobOverlay.IsDisposed)
            {
                _blobOverlay.Suppressed = true;   // 关键：否则 timer/Activated 会把团子又弹回来
                _blobOverlay.Hide();
            }
            if (_homeBlob != null) _homeBlob.Visible = false;
            if (_homeBlobHint != null) _homeBlobHint.Visible = false;
        }

        FxOverlay EnsureFx()
        {
            if (_fx == null || _fx.IsDisposed) _fx = FxOverlay.Attach(this);
            return _fx;
        }

        // 控件矩形 → 主窗客户区坐标（动效层和主窗客户区同尺寸）
        Rectangle ClientRect(Control c)
        {
            if (c == null || c.IsDisposed) return Rectangle.Empty;
            Point p = c.PointToScreen(Point.Empty);
            Point o = PointToScreen(Point.Empty);
            return new Rectangle(p.X - o.X, p.Y - o.Y, c.Width, c.Height);
        }

        void SetState(string st, bool silent = false)
        {
            string prev = _lblState.Text;
            _lblState.Text = st;
            bool ok = st == "已连接";
            bool bad = st == "连接中断" || st == "连接失败";
            _dot.ForeColor = ok ? T.Ok : (bad ? T.Bad : (st == "连接中" ? T.Warn : T.Dim));
            _lblState.ForeColor = ok ? T.Text : T.Sub;
            _btnConn.Enabled = !ok && st != "连接中";
            _btnDisc.Enabled = ok;
            _btnConn.Success = ok;
            if (ok) _btnConn.Text = "已连接";
            else if (!_btnConn.Busy && st != "连接中") _btnConn.Text = "连接";
            _btnConn.Invalidate();
            if (ok)
            {
                ServerBook.Remember(_tbServer != null ? _tbServer.Text : "");
                _lblConnHint.Text = "已连上。可以切到「传输」发文件，也可以直接访问对方的内网服务。";
                string ip = _cfg.Vip.Length > 0 ? _cfg.Vip : (_tbVip != null ? _tbVip.Text.Trim() : "");
                int dot = ip.LastIndexOf('.');
                if (dot > 0) _hub.IpPrefix = ip.Substring(0, dot + 1);
                if (!_hub.Running) _hub.Start();
                RefreshPeerCombo();
            }
            else if (st == "未连接" || st == "连接中断" || st == "连接失败")
            {
                _hub.Stop();
            }

            // 只在“未连接 → 已连接”的跃迁上播一次成功动效
            if (ok && prev != "已连接" && !silent)
            {
                var fx = EnsureFx();
                if (fx != null)
                {
                    Rectangle b = ClientRect(_btnConn);
                    fx.Peek(b);
                    fx.Burst(b);
                    fx.Flash(ClientRect(_btnConn.Parent), true);
                    fx.Glow(ClientRect(_statusBar), true);
                    fx.Toast("已连接 · 可以开始传文件了", 0);
                }
            }
        }

        void RefreshStatus()
        {
            var parts = new List<string>();
            if (_link.State == "已连接")
            {
                parts.Add("服务器延迟 " + _link.SrvRtt.ToString("0") + " ms" + (_link.SrvJitter >= 1 ? "（±" + _link.SrvJitter.ToString("0") + "）" : ""));
                parts.Add("成员 " + _link.Peers().Count + " 人");
            }
            parts.Add("v" + Brand.Version);
            _lblRight.Text = string.Join("   ·   ", parts.ToArray());
        }

        void EditNick()
        {
            string cur = ClientPrefs.Get("nick", "");
            using (var dlg = new NickDialog(cur))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string nick = dlg.Value;
                ClientPrefs.Set("nick", nick);
                if (_link != null) { _link.Nick = nick; _link.SendNick(nick); }
                RefreshPeers();
                AppendLog("INFO", nick.Length == 0 ? "已清空昵称（显示 MAC）" : "昵称已改为「" + nick + "」");
            }
        }

        void RefreshPeers()
        {
            if (_link.State != "已连接")
            {
                if (_lvPeers.Items.Count > 0) _lvPeers.Items.Clear();
                if (_lvPeersScroll != null) _lvPeersScroll.RefreshFromList();
                RefreshPeerCombo();
                return;
            }
            var peers = _link.Peers();
            byte[] myMac = _link.MyMac;
            Color remarkColor = T.Light ? Color.FromArgb(37, 99, 235) : Color.FromArgb(125, 178, 255);
            // 用 MAC 集合作为签名：成员换人/换位就整表重建，避免“新来的人顶着旧人的昵称”
            var sg = new System.Text.StringBuilder();
            if (myMac != null) sg.Append("S").Append(ShortMac(myMac));
            foreach (var p in peers) sg.Append("|").Append(ShortMac(p.Mac));
            string sign = sg.ToString();
            int wantCount = peers.Count + (myMac != null ? 1 : 0);
            if (_lvPeers.Items.Count != wantCount || sign != _peerRowSig)
            {
                _lvPeers.BeginUpdate();
                _lvPeers.Items.Clear();
                if (myMac != null)
                {
                    string myNick = _link.Nick;
                    string myDisp = string.IsNullOrEmpty(myNick) ? ShortMac(myMac) : myNick;
                    var me = new ListViewItem(myDisp);
                    me.Tag = myMac;
                    me.UseItemStyleForSubItems = false;
                    me.ToolTipText = "本机 · MAC: " + ShortMac(myMac) + (string.IsNullOrEmpty(myNick) ? "" : "\n昵称: " + myNick);
                    me.SubItems.Add(_cfg.Vip.Length > 0 ? _cfg.Vip : "-");
                    me.SubItems.Add("本机");
                    me.SubItems.Add("-");
                    me.SubItems.Add("-");
                    foreach (ListViewItem.ListViewSubItem si in me.SubItems) si.ForeColor = T.Text;
                    me.SubItems[2].ForeColor = T.Bad;   // 「本机」标红
                    _lvPeers.Items.Add(me);
                }
                foreach (var p in peers)
                {
                    string remark = ClientPrefs.Get("remark_" + ShortMac(p.Mac), "");
                    string baseName = string.IsNullOrEmpty(p.Name) ? ShortMac(p.Mac) : p.Name;
                    var it = new ListViewItem(remark.Length > 0 ? remark : baseName);
                    it.Tag = p.Mac;
                    it.UseItemStyleForSubItems = false;
                    it.ToolTipText = "MAC: " + ShortMac(p.Mac) + (string.IsNullOrEmpty(p.Name) ? "" : "\n昵称: " + p.Name) + (remark.Length > 0 ? "\n我的备注: " + remark : "");
                    it.SubItems.Add(p.Vip == null ? "-" : p.Vip.ToString());
                    it.SubItems.Add(p.Direct ? "直连" : "中转");
                    it.SubItems.Add(RttText(p));
                    it.SubItems.Add(LossText(p.Loss));
                    foreach (ListViewItem.ListViewSubItem si in it.SubItems) si.ForeColor = T.Text;
                    if (remark.Length > 0) it.SubItems[0].ForeColor = remarkColor;
                    _lvPeers.Items.Add(it);
                }
                _lvPeers.EndUpdate();
                _peerRowSig = sign;
                FitLastColumn();
            }
            else
            {
                int ri = myMac != null ? 1 : 0;
                for (int i = 0; i < peers.Count && i + ri < _lvPeers.Items.Count; i++)
                {
                    var p = peers[i];
                    var it = _lvPeers.Items[i + ri];
                    string remark = ClientPrefs.Get("remark_" + ShortMac(p.Mac), "");
                    string baseName = string.IsNullOrEmpty(p.Name) ? ShortMac(p.Mac) : p.Name;
                    string disp = remark.Length > 0 ? remark : baseName;
                    if (it.Text != disp) it.Text = disp;
                    it.ToolTipText = "MAC: " + ShortMac(p.Mac) + (string.IsNullOrEmpty(p.Name) ? "" : "\n昵称: " + p.Name) + (remark.Length > 0 ? "\n我的备注: " + remark : "");
                    it.SubItems[1].Text = p.Vip == null ? "-" : p.Vip.ToString();
                    it.SubItems[2].Text = p.Direct ? "直连" : "中转";
                    it.SubItems[3].Text = RttText(p);
                    it.SubItems[4].Text = LossText(p.Loss);
                    it.SubItems[0].ForeColor = remark.Length > 0 ? remarkColor : T.Text;
                }
                if (myMac != null && _lvPeers.Items.Count > 0)
                {
                    string myNick = _link.Nick;
                    string myDisp = string.IsNullOrEmpty(myNick) ? ShortMac(myMac) : myNick;
                    if (_lvPeers.Items[0].Text != myDisp) _lvPeers.Items[0].Text = myDisp;
                }
            }
            RefreshPeerCombo();

            int total = 0, direct = 0;
            foreach (ListViewItem it in _lvPeers.Items)
            {
                total++;
                if (it.SubItems.Count > 2 && it.SubItems[2].Text == "直连") direct++;
            }

            _lblMyAddr.Text = "我的虚拟 IP " + (_cfg.Vip.Length > 0 ? _cfg.Vip : "-") +
                              "    直连 " + direct + "/" + total +
                              (total > 0 && direct == 0 ? "    全部经服务器中转（双方在 NAT 后）" : "");
            if (_lvPeersScroll != null) _lvPeersScroll.RefreshFromList();
        }

        static string ShortMac(byte[] mac)
        {
            if (mac == null || mac.Length < 6) return "-";
            return mac[0].ToString("x2") + ":" + mac[1].ToString("x2") + ":" + mac[2].ToString("x2") + ":" +
                   mac[3].ToString("x2") + ":" + mac[4].ToString("x2") + ":" + mac[5].ToString("x2");
        }

        // ============================================================ 连接步骤
        void StepRow(string name, bool ok, string detail)
        {
            Label[] row;
            if (!_stepMap.TryGetValue(name, out row))
            {
                var host = _stepHost;
                int y = _stepRows.Count * 24;
                var icon = new Label
                {
                    Text = "…",
                    Font = T.FB(9f),
                    ForeColor = T.Warn,
                    BackColor = Color.Transparent,
                    AutoSize = false,
                    Bounds = new Rectangle(0, y, 18, 18)
                };
                var nm = new Label
                {
                    Text = name,
                    Font = T.F(8.8f),
                    ForeColor = T.Text,
                    BackColor = Color.Transparent,
                    AutoSize = false,
                    Bounds = new Rectangle(22, y, 110, 18)
                };
                var dt = new Label
                {
                    Text = detail,
                    Font = T.F(8.2f),
                    ForeColor = T.Dim,
                    BackColor = Color.Transparent,
                    AutoSize = false,
                    Bounds = new Rectangle(134, y, 268, 18)
                };
                host.Controls.Add(icon);
                host.Controls.Add(nm);
                host.Controls.Add(dt);
                row = new[] { icon, nm, dt };
                _stepMap[name] = row;
                _stepRows.Add(row);
                if (y > _stepHost.Height - 20) _stepHost.Height = y + 24;
            }
            row[0].Text = ok ? "✓" : "✗";
            row[0].ForeColor = ok ? T.Ok : T.Bad;
            row[2].Text = detail;
            row[2].ForeColor = ok ? T.Dim : T.Bad;
        }

        void ClearSteps()
        {
            _stepMap.Clear();
            _stepRows.Clear();
            _stepHost.Controls.Clear();
            _stepHost.Height = 232;
        }

        // ============================================================ 连接动作
        bool _busy;

        void DoConnect()
        {
            if (_busy) return;
            if (_link != null && _link.State == "已连接") { SetState("已连接"); return; }   // 已连接时再点不重复连
            _wantConnected = true;
            if (_reTimer != null) { _reTimer.Stop(); _reTimer.Dispose(); _reTimer = null; }
            _busy = true;
            ClearSteps();
            SetState("连接中");

            _cfg.Server = _tbServer.Text.Trim();
            _cfg.Group = _tbGroup.Text.Trim();
            _cfg.Password = _tbPass.Text;              // 本次连接用输入的密码；是否落盘由 SaveCfg 决定
            _cfg.Vip = _tbVip.Text.Trim();
            int p;
            _cfg.LocalPort = int.TryParse(_tbPort.Text.Trim(), out p) ? p : 0;
            _cfg.ForceRelay = _cbRelay.Checked;
            ClientPrefs.Set("savepass", _cbSavePass.Checked ? "1" : "0");
            SaveCfg();
            _btnConn.Text = "连接中…";

            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = null;
                bool ok = false;
                try { _link.Nick = ClientPrefs.Get("nick", ""); ok = _link.Start(_cfg, out err); }
                catch (Exception ex) { err = ex.Message; }
                Safe(delegate
                {
                    SetUpdBusy(false);_busy = false;
                    _btnConn.Success = ok;
                    _btnConn.Text = ok ? "已连接" : "连接";
                    if (!ok)
                    {
                        SetState("连接失败");
                        _lblConnHint.Text = string.IsNullOrEmpty(err) ? "没连上，去「诊断」页跑一次自检。" : err;
                        AppendLog("ERROR", "连接失败：" + err);
                    }
                    else
                    {
                        _reTries = 0;
                        // 不依赖链路事件是否先到：主动把界面切到已连接，成功动效只触发一次
                        SetState("已连接");
                        _lblConnHint.Text = "已连上。现在可以去「传输」传文件，或访问对方的内网服务。";
                    }
                });
            });
        }

        void DoDisconnect()
        {
            _wantConnected = false;
            if (_reTimer != null) { _reTimer.Stop(); _reTimer.Dispose(); _reTimer = null; }
            // 立刻把界面切成“未连接”，收尾放到后台做 —— 否则 TAP 驱动卡住时整窗会冻十几秒
            SetState("未连接");
            _lblConnHint.Text = "已断开。";
            var fx = EnsureFx();
            if (fx != null) fx.Toast("已断开", 0);
            try { _link.Stop(); } catch (Exception) { }
        }


        /// <summary>链路异常断开时自动重连：最多 3 次，逐次退避；用户主动断开则不触发。</summary>
        void StartReconnect()
        {
            if (!_wantConnected) return;
            if (_reTries >= 6)
            {
                AppendLog("ERROR", "自动重连已尝试 3 次仍未成功，请手动点「连接」并查看日志");
                _lblConnHint.Text = "自动重连失败，点「连接」重试，或去「诊断」页跑一次自检。";
                return;
            }
            _reTries++;
            int delay = Math.Min(1500 * _reTries, 12000);   // 1.5/3/4.5…最多 12 秒，给服务端/路由器喘息
            AppendLog("WARN", "检测到异常断开，" + (delay / 1000) + " 秒后自动重连（第 " + _reTries + " 次）");
            _lblConnHint.Text = "连接异常，正在自动重连（第 " + _reTries + " 次）…";
            if (_reTimer != null) { _reTimer.Stop(); _reTimer.Dispose(); }
            _reTimer = new System.Windows.Forms.Timer { Interval = delay };
            _reTimer.Tick += delegate
            {
                _reTimer.Stop();
                if (_wantConnected && !_busy && _link != null && _link.State != "已连接") DoConnect();
            };
            _reTimer.Start();
        }

        /// <summary>跑一次 NAT 类型检测：后台探测，逐步把过程写进自检框，完成后切到结果视图。</summary>
        void RunNatTest()
        {
            if (_natBusy) return;

            string raw = (_tbServer.Text ?? "").Trim();
            int colon = raw.LastIndexOf(':');
            if (colon <= 0)
            {
                _lblDiagHint.Text = "先在「连接」页填好服务器地址，再回来检测";
                return;
            }
            string host = raw.Substring(0, colon).Trim();
            int port;
            if (!int.TryParse(raw.Substring(colon + 1).Trim(), out port) || port <= 0 || port > 65535)
            {
                _lblDiagHint.Text = "服务器端口不合法";
                return;
            }

            IPEndPoint srv;
            try
            {
                IPAddress ip;
                if (!IPAddress.TryParse(host, out ip))
                {
                    var addrs = Dns.GetHostAddresses(host);
                    ip = null;
                    foreach (var a in addrs) if (a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) { ip = a; break; }
                    if (ip == null) { _lblDiagHint.Text = "解析不到这个域名的 IPv4 地址"; return; }
                }
                srv = new IPEndPoint(ip, port);
            }
            catch (Exception ex)
            {
                _lblDiagHint.Text = "地址解析失败：" + ex.Message;
                return;
            }

            int natPort = 0;
            try { int.TryParse(ClientPrefs.Get("natport", "0"), out natPort); }
            catch (Exception) { natPort = 0; }

            _natBusy = true;
            _btnNat.Text = "检测中…";
            ShowDiagBox();
            _tbDiag.Clear();
            if (_lblDiagEmpty != null) _lblDiagEmpty.Visible = false;
            _lblDiagHint.Text = "正在检测，约 1–3 秒…";
            AppendDiag("[ INFO ] NAT 类型检测 → " + srv, T.Sub);

            ThreadPool.QueueUserWorkItem(delegate
            {
                NatResult r = null;
                try
                {
                    r = NatProbe.Run(srv, natPort, delegate(string line)
                    {
                        if (IsDisposed) return;
                        try { BeginInvoke((Action)delegate { AppendDiag("  · " + line, T.Dim); }); }
                        catch (Exception) { }
                    }, 900);
                }
                catch (Exception ex)
                {
                    try { BeginInvoke((Action)delegate { AppendDiag("[ FAIL ] " + ex.Message, T.Bad); }); }
                    catch (Exception) { }
                }

                if (IsDisposed) return;
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        _natBusy = false;
                        _btnNat.Text = "NAT 类型";
                        if (r != null)
                        {
                            _natLast = r;
                            AppendDiag("[ OK   ] " + r.Kind + "（打洞成功率 " + r.PunchText + "）", Tone(r.PunchLevel));
                            AppendLog("INFO", "NAT 类型：" + r.Kind + "，打洞成功率 " + r.PunchText +
                                              "，端口保持=" + r.PortPreserving + "，随目的变化=" + r.DestDependent);
                            ShowNatView(r);
                        }
                        else _lblDiagHint.Text = "检测失败，详见上方输出";
                    });
                }
                catch (Exception) { }
            });
        }

        Color Tone(int lv) { return lv >= 2 ? T.Ok : lv == 1 ? T.Warn : T.Bad; }

        /// <summary>仅测试用：直接把一条结果喂给视图。</summary>
        public void TestShowNat(NatResult r) { _natLast = r; ShowNatView(r); }

        void ShowNatView(NatResult r)
        {
            if (_natView == null) return;
            _natView.Res = r;
            _natView.Visible = true;
            _natView.Invalidate();
            if (_tbDiag != null) _tbDiag.Visible = false;
            if (_lblDiagEmpty != null) _lblDiagEmpty.Visible = false;
            if (_btnDiagSave != null) _btnDiagSave.Enabled = true;
            _lblDiagHint.Text = "可随时重测";
        }

        void ShowDiagBox()
        {
            if (_lblDiagHint != null) _lblDiagHint.Text = "自检不会修改任何设置，可以随时重复跑。";
            if (_natView != null) _natView.Visible = false;
            if (_tbDiag != null) _tbDiag.Visible = true;
        }

        void DoDiagnose()
        {
            ShowDiagBox();   // 重新自检时从结果视图切回文本视图
            DoDiagnoseCore();
        }

        void DoDiagnoseCore()
        {
            if (_busy) return;
            _busy = true;
            _tbDiag.Clear();
            if (_lblDiagEmpty != null) _lblDiagEmpty.Visible = false;
            _btnDiag.Enabled = false;
            _btnDiag.Busy = true;
            _btnDiag.BusyText = "自检中";
            _btnDiag.Invalidate();
            _lblDiagHint.Text = "正在执行自检，预计 5–10 秒…";
            AppendDiag("[ INFO ] 开始自检，请确保服务器地址填写正确", T.Sub);

            var cfg = new Cfg();
            cfg.Server = _tbServer.Text.Trim();
            cfg.Group = _tbGroup.Text.Trim();
            cfg.Password = _tbPass.Text;
            cfg.Vip = _tbVip.Text.Trim();
            cfg.ForceRelay = _cbRelay.Checked;
            int p; cfg.LocalPort = int.TryParse(_tbPort.Text.Trim(), out p) ? p : 0;

            ThreadPool.QueueUserWorkItem(delegate
            {
                string report = "";
                try
                {
                    report = _link.Diagnose(delegate (string step, bool ok, string detail)
                    {
                        Safe(delegate
                        {
                            AppendDiag((ok ? "[  OK  ] " : "[ FAIL ] ") + step + "   " + detail, ok ? T.Ok : T.Bad);
                        });
                    });
                }
                catch (Exception ex) { report = "自检出错：" + ex.Message; }
                Safe(delegate
                {
                    if (report.Length > 0) AppendDiag("\n" + report, T.Text);
                    _btnDiag.Enabled = true;
                    _btnDiag.Busy = false;
                    _btnDiag.Text = "开始自检";
                    _btnDiag.Invalidate();
                    _busy = false;
                    _lblDiagHint.Text = "自检完成。红色那一行就是问题所在，可以“保存报告”。";
                });
            });
        }

        static bool IsAdminNow()
        {
            try
            {
                using (var id = System.Security.Principal.WindowsIdentity.GetCurrent())
                    return new System.Security.Principal.WindowsPrincipal(id)
                        .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch (Exception) { return false; }
        }
        static string RunHidden(string exe, string args)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true
                };
                using (var p = System.Diagnostics.Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(8000);
                    return o.Trim();
                }
            }
            catch (Exception ex) { return ex.Message; }
        }
        void DoFirewallAllow()
        {
            if (_fwBusy) return;                 // 防连点：跑完前忽略重复触发
            if (!IsAdminNow())
            {
                AppendDiag("[ ERR ] 放行防火墙需要管理员权限：请先点右上角「以管理员重启」，再回来点一次。", T.Bad);
                return;
            }
            _fwBusy = true;
            _btnFw.Enabled = false;
            _btnFw.Text = "放行中...";
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                // 先删后加：同名规则永远只留一份，反复点不堆叠；只开 Vela 的入站，不关整机防火墙
                RunHidden("netsh", "advfirewall firewall delete rule name=\"Vela ICMPv4\"");
                RunHidden("netsh", "advfirewall firewall add rule name=\"Vela ICMPv4\" dir=in action=allow protocol=icmpv4:8,any profile=any enable=yes");
                RunHidden("netsh", "advfirewall firewall delete rule name=\"Vela-UDP-9530\"");
                RunHidden("netsh", "advfirewall firewall add rule name=\"Vela-UDP-9530\" dir=in action=allow protocol=udp localport=9530 profile=any enable=yes");
                Safe(delegate
                {
                    AppendDiag("[ OK ] 已放行：ICMPv4（ping）+ UDP 9530（文件传输）。只加了 Vela 的白名单规则，未关闭系统防火墙；重复点击会覆盖同名规则，不会叠加。", T.Ok);
                    _btnFw.Text = "一键放行";
                    _btnFw.Enabled = true;
                    _fwBusy = false;
                });
            });
        }

        void AppendDiag(string s, Color c)
        {
            _tbDiag.SelectionStart = _tbDiag.TextLength;
            _tbDiag.SelectionLength = 0;
            _tbDiag.SelectionColor = c;
            _tbDiag.AppendText(s + "\n");
            _tbDiag.SelectionStart = _tbDiag.TextLength;
            _tbDiag.ScrollToCaret();
            if (_diagScroll != null) _diagScroll.RefreshFromBox();
        }

        void SaveDiag()
        {
            var sfd = new SaveFileDialog { Filter = "文本文件|*.txt", FileName = "vela-诊断-" + DateTime.Now.ToString("MMdd-HHmm") + ".txt" };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;
            File.WriteAllText(sfd.FileName, _tbDiag.Text, Encoding.UTF8);
            _lblDiagHint.Text = "已保存到 " + sfd.FileName;
        }

        // ============================================================ 日志刷新（批量）
        static readonly object _logFileLock = new object();

        // 同时落一份到 exe 同目录的 vela-client.log，方便用户直接把文件发过来排查
        static void WriteLogFile(string level, string msg)
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "vela-client.log");
                var fi = new FileInfo(path);
                if (fi.Exists && fi.Length > 2 * 1024 * 1024)
                    File.Move(path, path + ".1");     // 只保留一份历史，超过 2MB 滚动
                lock (_logFileLock)
                    File.AppendAllText(path,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "\t" + level + "\t" + msg + "\r\n",
                        new UTF8Encoding(false));
            }
            catch (Exception) { }
        }

        void AppendLog(string level, string msg)
        {
            try { if (_tbLog == null || _tbLog.IsDisposed) { WriteLogFile(level, msg); return; } } catch (Exception) { }
            _logQ.Enqueue(new[] { level, msg });
            while (_logQ.Count > 5000) { string[] drop; _logQ.TryDequeue(out drop); }   // 界面卡住时也不让日志队列吃满内存
            WriteLogFile(level, msg);
        }

        void FlushLog()
        {
            if (_logQ.IsEmpty) return;
            string level = _logLevel == 1 ? "INFO" : (_logLevel == 2 ? "WARN" : (_logLevel == 3 ? "ERROR" : ""));
            string find = _tbFind.Text == FindPlaceholder ? "" : _tbFind.Text.Trim();
            int n = 0;
            string[] item;
            _tbLog.SuspendLayout();
            while (n < 300 && _logQ.TryDequeue(out item))
            {
                n++;
                if (!Pass(item[0], level)) continue;
                string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + item[0].PadRight(5) + " " + item[1];
                if (find.Length > 0 && line.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (_logAll.Count > 2000) _logAll.RemoveRange(0, _logAll.Count - 1600);
                _logAll.Add(line);
                if (_lblLogEmpty != null && _lblLogEmpty.Visible) _lblLogEmpty.Visible = false;
                bool isErr = item[0] == "ERROR", isWarn = item[0] == "WARN";
                if (_logBold == null) { _logBold = new Font(_tbLog.Font, FontStyle.Bold); _logNorm = _tbLog.Font; }
                _tbLog.SelectionStart = _tbLog.TextLength;
                _tbLog.SelectionColor = isErr ? T.Bad : (isWarn ? T.Warn : LevelColor(item[0]));
                _tbLog.SelectionFont = (isErr || isWarn) ? _logBold : _logNorm;
                _tbLog.AppendText(line + "\n");
            }
            // 上限 1500 行，超出从头部裁掉
            if (_tbLog.Lines.Length > 1500)
            {
                var keep = new List<string>(_tbLog.Lines);
                keep.RemoveRange(0, keep.Count - 1400);
                _tbLog.Text = string.Join("\n", keep.ToArray());
            }
            if (_autoScroll)
            {
                _tbLog.SelectionStart = _tbLog.TextLength;
                _tbLog.ScrollToCaret();
            }
            _tbLog.ResumeLayout();
            if (_logScroll != null) _logScroll.RefreshFromBox();
        }

        void SetLogLevel(int idx)
        {
            _logLevel = idx;
            for (int i = 0; i < _segBtns.Length; i++)
            {
                if (_segBtns[i] == null) continue;
                _segBtns[i].Kind = i == idx ? Btn.Style.Soft : Btn.Style.Ghost;
                _segBtns[i].Toggled = i == idx;
                _segBtns[i].Invalidate();
            }
            FlushLog();
        }

        static bool Pass(string lv, string min)
        {
            if (min.Length == 0) return true;
            int a = Rank(lv), b = Rank(min);
            return a >= b;
        }

        static int Rank(string lv)
        {
            if (lv == "ERROR") return 3;
            if (lv == "WARN") return 2;
            if (lv == "INFO") return 1;
            return 0;
        }

        static Color LevelColor(string lv)
        {
            if (lv == "ERROR") return T.Bad;
            if (lv == "WARN") return T.Warn;
            if (lv == "INFO") return T.Sub;
            return T.Dim;
        }

        void DoReport()
        {
            try
            {
                var peerLines = new List<string>();
                if (_link.State == "已连接")
                {
                    foreach (var p in _link.Peers())
                        peerLines.Add(p.Vip + "  " + p.Mac + "  " + (p.Direct ? "直连" : "中转") +
                                      "  " + p.Rtt.ToString("0") + "ms  丢包 " + LossText(p.Loss));
                }
                string text = ReportMaker.Build(
                    Brand.Version,
                    _tbServer == null ? "" : _tbServer.Text.Trim(),
                    _tbGroup == null ? "" : _tbGroup.Text.Trim(),
                    _tbVip == null ? "" : _tbVip.Text.Trim(),
                    peerLines,
                    _logAll,
                    _tbDiag == null ? "" : _tbDiag.Text,
                    IsAdmin());
                string path = ReportMaker.SaveToDesktop(text);
                try { Clipboard.SetText(path); } catch (Exception) { }
                _logQ.Enqueue(new[] { "INFO", "已生成上报报告：" + path });
                var r = MessageBox.Show(this,
                    "报告已生成：\r\n" + path + "\r\n\r\n路径已复制到剪贴板。\r\n" +
                    "现在打开邮件客户端，把这份文件作为附件发到 " + ReportMaker.MailTo + " 吗？\r\n\r\n" +
                    "（报告只有版本、系统、连接参数和日志文本，不含密码与文件内容）",
                    "上报日志", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (r == DialogResult.Yes) ReportMaker.OpenMail(path, Brand.Version);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "生成报告失败：" + ex.Message, "上报日志", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void SaveLog()
        {
            var sfd = new SaveFileDialog { Filter = "文本文件|*.txt", FileName = "vela-日志-" + DateTime.Now.ToString("MMdd-HHmm") + ".txt" };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;
            File.WriteAllText(sfd.FileName, _tbLog.Text, Encoding.UTF8);
        }

        // ============================================================ 环境检测
        void Rescan()
        {
            // 网卡
            try
            {
                var taps = Tap.List();
                if (taps.Count > 0)
                {
                    var t = taps[0];
                    foreach (var x in taps) if (x.Desc.IndexOf("TAP-Windows Adapter V9", StringComparison.OrdinalIgnoreCase) >= 0) { t = x; break; }
                    _lblNicState.Text = "已就绪";
                    _lblNicState.ForeColor = T.Ok;
                    _lblNicDetail.Text = t.Desc;
                    _btnTapHelp.Visible = false;
                }
                else
                {
                    _lblNicState.Text = "未安装";
                    _lblNicState.ForeColor = T.Bad;
                    _lblNicDetail.Text = "需安装虚拟网卡驱动";
                    _btnTapHelp.Visible = true;
                }
            }
            catch (Exception e)
            {
                _lblNicState.Text = "检测失败";
                _lblNicState.ForeColor = T.Bad;
                _lblNicDetail.Text = e.Message;
            }

            // 权限
            if (IsAdmin())
            {
                _lblAdminState.Text = "管理员";
                _lblAdminState.ForeColor = T.Ok;
                _lblAdminDetail.Text = "具备配置权限";
                _btnReAdmin.Visible = false;
            }
            else
            {
                _lblAdminState.Text = "普通权限";
                _lblAdminState.ForeColor = T.Warn;
                _lblAdminDetail.Text = "需以管理员身份重启";
                _btnReAdmin.Visible = true;
            }

            RefreshDrvCard();
        }

        /// <summary>当前连接真正使用的网卡连接名；没有连接时返回空串。</summary>
        string LiveTapName()
        {
            try
            {
                if (_link == null || _link.State != "已连接" || string.IsNullOrEmpty(_link.TapName)) return "";
                string n = _link.TapName;
                int cut = n.IndexOf(" (", StringComparison.Ordinal);
                return cut > 0 ? n.Substring(0, cut) : n;
            }
            catch (Exception) { }
            return "";
        }

        /// <summary>刷新「驱动状态」卡片。网卡在连接成功后才会变成 Up，所以要能独立重算。</summary>
        void RefreshDrvCard()
        {
            if (_lblDrvState == null || _lblDrvDetail == null) return;
            // 驱动
            try
            {
                var taps = Tap.List();
                if (taps.Count > 0)
                {
                    _lblDrvState.Text = "TAP-Windows";
                    _lblDrvState.ForeColor = T.Ok;

                    // 已连接时以「真正在用」的那张卡为准，否则按用户指定 / 第一张
                    string live = LiveTapName();
                    TapInfo use = null;
                    if (live.Length > 0)
                        foreach (var t in taps) if (t.ConnName == live) { use = t; break; }
                    if (use == null)
                        foreach (var t in taps)
                            if (!string.IsNullOrEmpty(_cfg.TapConn) && t.ConnName == _cfg.TapConn) { use = t; break; }
                    bool auto = use == null;
                    if (use == null) use = taps[0];
                    _lblDrvDetail.Text = (auto ? "" : "指定：") + use.ConnName
                        + "（" + Tap.StatusOf(use) + "）";
                }
                else
                {
                    _lblDrvState.Text = "待安装";
                    _lblDrvState.ForeColor = T.Sub;
                    _lblDrvDetail.Text = "装完驱动这里会变绿";
                }
            }
            catch (Exception) { }
        }

        static bool IsAdmin()
        {
            try
            {
                var p = new WindowsPrincipal(WindowsIdentity.GetCurrent());
                return p.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception) { return false; }
        }

        void RestartAsAdmin()
        {
            try
            {
                var psi = new ProcessStartInfo(Updater.CurExe());
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                Process.Start(psi);
                Close();
            }
            catch (Exception)
            {
                MessageBox.Show(this, "提权被取消，或者系统不允许。\n请右键 Vela.exe → 以管理员身份运行。", "需要管理员权限");
            }
        }

        // ============================================================ 更新
        void StartSilentUpdateCheck()
        {
            var t = new Thread(delegate ()
            {
                Thread.Sleep(2500);
                try
                {
                    var info = Updater.Check(Brand.UpdateUrl);
                    if (Updater.Newer(info.Version, Brand.Version))
                    {
                        _newVersion = info.Version;
                        Safe(delegate
                        {
                            _lblNewVer.Text = "有新版本 v" + info.Version;
                            _lblUpdateBanner.Text = "发现新版本 v" + info.Version + "，点这里查看并更新（当前 v" + Brand.Version + "）";
            _lblUpdateBanner.Visible = true;
            _lblUpdateBanner.Cursor = Cursors.Hand;
                            if (ClientPrefs.IsSkipped(info.Version)) return;   // 用户勾过“本版本不再提醒”
                            PromptUpdate(info, false);
                        });
                    }
                }
                catch (Exception) { }
            });
            t.IsBackground = true;
            t.Start();
        }

        volatile bool _updChecking;

        void SetUpdBusy(bool busy)
        {
            if (busy) { if (_updChecking) return; _updChecking = true; } else { _updChecking = false; }
            if (_btnAboutUpd == null) return;
            _btnAboutUpd.Busy = busy;
            _btnAboutUpd.Text = busy ? "检查中" : "检查更新";
            _btnAboutUpd.Invalidate();
        }

        void CheckUpdate(bool manual)
        {
            if (_updChecking) return;      // 连点两次不重复发请求
            SetUpdBusy(true);
            var t = new Thread(delegate ()
            {
                UpdateInfo info = null;
                string err = null;
                try { info = Updater.Check(Brand.UpdateUrl); }
                catch (Exception ex) { err = ex.Message; }
                Safe(delegate
                {
                  SetUpdBusy(false);      // 网络请求已结束，先收起「检查中」，再弹提示
                  try
                  {
                    
                    if (info == null)
                    {
                        if (manual)
                        {
                            var r = MessageBox.Show(this,
                                "检查更新失败：\n" + err +
                                "\n\n可以打开下载页手动下载最新版，覆盖旧的 Vela.exe 即可（配置与虚拟网卡都不用重装）。",
                                "检查更新", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
                            if (r == DialogResult.OK) OpenUrl(Brand.ReleasesUrl);
                        }
                        return;
                    }
                    if (!Updater.Newer(info.Version, Brand.Version))
                    {
                        if (manual)
                        {
                            string skipped = ClientPrefs.Get("skipupdate", "");
                            string tail = skipped.Length > 0 ? "\n\n（已设置跳过 v" + skipped + " 的提醒，可在「历史版本」窗口里恢复）" : "";
                            MessageBox.Show(this, "已经是最新版本 v" + Brand.Version + "。" + tail, "检查更新");
                        }
                        return;
                    }
                    PromptUpdate(info, manual);
                  }
                  finally
                  {
                      // 无论成功/失败/已是最新，都要把「检查中」收回来
                      SetUpdBusy(false);
                      if (_btnAboutUpd != null) _btnAboutUpd.Invalidate();
                  }
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        static bool _updPromptOpen;

        void PromptUpdate(UpdateInfo info, bool manual)
        {
            if (_updPromptOpen) return;          // 已有一个更新弹窗在等用户，其它检查直接放弃
            _updPromptOpen = true;
            try { ShowUpdatePrompt(info, manual); }
            finally { _updPromptOpen = false; }
        }

        void ShowUpdatePrompt(UpdateInfo info, bool manual)
        {
            using (var f = new UpdateForm(info, manual))
            {
                f.ShowDialog(this);
                if (f.Suppress) ClientPrefs.Skip(info.Version);
                if (f.WantsUpdate) DoUpdate(info);
            }
        }

        void DoUpdate(UpdateInfo info)
        {
            var t = new Thread(delegate ()
            {
                while (true)
                {
                    var prog = new DownloadForm(info.Version);
                    Safe(delegate { prog.Show(this); });

                    string dest = Path.Combine(Paths.UpdateDir(), "Vela-" + info.Version + ".exe");
                    string err = null;
                    bool ok = Updater.Download(info.Url, dest, info.Sha256,
                        delegate (long got, long total) { prog.SetProgress(got, total); }, out err);

                    Safe(delegate { try { prog.Close(); } catch (Exception) { } });

                    if (ok)
                    {
                        SaveCfgFromUi();
                        Safe(delegate
                        {
                            string e2 = null;
                            if (!Updater.ApplyAndRestart(dest, info.Version, out e2))
                                MessageBox.Show(this, "更新未完成：" + e2 + "\n程序会继续使用当前版本。", "更新");
                        });
                        return;
                    }

                    int choice = 0;
                    Safe(delegate
                    {
                        choice = (int)MessageBox.Show(this,
                            "更新包下载失败：" + err +
                            "\n\n是：重新下载（共试三次，仍失败会再次询问）" +
                            "\n否：打开下载页面，手动下载后替换 Vela.exe" +
                            "\n取消：稍后再说",
                            "更新失败", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
                    });
                    if (choice == (int)DialogResult.Yes) continue;
                    if (choice == (int)DialogResult.No)
                        Safe(delegate { try { Process.Start(Brand.ReleasesUrl); } catch (Exception) { } });
                    return;
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        // ============================================================ 配置
        void LoadCfg()
        {
            try
            {
                if (File.Exists(_cfgPath)) _cfg = Cfg.Load(_cfgPath);
            }
            catch (Exception) { }
            _tbServer.Text = _cfg.Server;
            _tbGroup.Text = _cfg.Group;
            _cbSavePass.Checked = ClientPrefs.Get("savepass", "0") == "1";
            _tbPass.Text = _cbSavePass.Checked ? _cfg.Password : "";
            _tbVip.Text = _cfg.Vip;
            _tbPort.Text = _cfg.LocalPort == 0 ? "" : _cfg.LocalPort.ToString();
            _cbRelay.Checked = _cfg.ForceRelay;
        }

        void SaveCfg()
        {
            string keep = _cfg.Password;
            try
            {
                if (_cbSavePass != null && !_cbSavePass.Checked) _cfg.Password = "";
                _cfg.Save(_cfgPath);
            }
            catch (Exception) { }
            finally { _cfg.Password = keep; }
        }

        // 把界面上的参数写回配置：连接前、退出前、切到后台前都会调用
        void SaveCfgFromUi()
        {
            try
            {
                if (_tbServer == null || _tbGroup == null) return;
                _cfg.Server = _tbServer.Text.Trim();
                _cfg.Group = _tbGroup.Text.Trim();
                _cfg.Password = _tbPass.Text;
                _cfg.Vip = _tbVip.Text.Trim();
                int p;
                _cfg.LocalPort = int.TryParse(_tbPort.Text.Trim(), out p) ? p : 0;
                _cfg.ForceRelay = _cbRelay.Checked;
                ClientPrefs.Set("savepass", _cbSavePass.Checked ? "1" : "0");
                // 这里不能清空输入框：本方法在“连接前/退出前”都会被调用，
                // 清空会把用户刚输入的密码抹掉，表现为“不勾选保存密码就连不上”。
                SaveCfg();
            }
            catch (Exception) { }
        }

        // ============================================================ 杂项
        static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception) { }
        }

        void OpenDocs()
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                var cands = new[] { Path.Combine(dir, "docs"), Path.Combine(dir, "..", "docs") };
                foreach (var d in cands)
                {
                    if (Directory.Exists(d)) { Process.Start("explorer.exe", "\"" + Path.GetFullPath(d) + "\""); return; }
                }
                MessageBox.Show(this, "文档在压缩包的 docs 文件夹里。", "说明文档");
            }
            catch (Exception) { }
        }
    }

    static class Program
    {
        [STAThread]
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

        static void Main(string[] args)
        {
            // 任何线程上的未处理异常都先把现场写进 vela-crash.log 再让进程结束，
            // 否则客户端会"自己消失"、什么线索都不留
            AppDomain.CurrentDomain.UnhandledException += delegate (object o, UnhandledExceptionEventArgs ee)
            {
                WriteCrashLog("后台线程未处理异常", ee.ExceptionObject as Exception);
            };
            Application.ThreadException += delegate (object o, ThreadExceptionEventArgs ee)
            {
                WriteCrashLog("界面线程未处理异常", ee.Exception);
            };
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

            try
            {
                // 显式声明进程身份，音量合成器/任务栏按此取应用图标；
                // 不设置时部分系统会把进程归到“无图标”的默认壳里，继续显示空白图标。
                try { SetCurrentProcessExplicitAppUserModelID("NSmuying.Vela"); } catch (Exception) { }
                // 把 AUMID 映射到 exe 图标：Windows 音量合成器等按 AUMID 取图标，
                // 未注册时即使 exe 有图标也会回落成默认图标。
                try
                {
                    string k = @"Software\Classes\AppUserModelId\NSmuying.Vela";
                    Microsoft.Win32.Registry.CurrentUser.CreateSubKey(k).SetValue("DisplayName", "Vela");
                    Microsoft.Win32.Registry.CurrentUser.CreateSubKey(k).SetValue("IconUri", System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName);
                }
                catch (Exception) { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                ExeSwap.Cleanup();                 // 清掉上次更新残留的 .old / .new
                // 主窗先构造（隐藏），开屏播完再显示；--no-splash 可跳过
                var main = new MainForm();
                SplashFlow.Run(main, SplashFlow.HasFlag(args, "--no-splash"));
            }
            catch (Exception e)
            {
                try
                {
                    File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "vela-crash.log"),
                        DateTime.Now + "\n" + e, Encoding.UTF8);
                }
                catch (Exception) { }
                MessageBox.Show("Vela 启动失败：\n" + e.Message, "Vela", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        internal static void WriteCrashLog(string kind, Exception e)
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "vela-crash.log");
                var sb = new StringBuilder();
                sb.AppendLine("==== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + kind + " ====");
                sb.AppendLine("版本 " + Brand.Version + " · 系统 " + Environment.OSVersion.VersionString);
                sb.AppendLine(e == null ? "(无异常对象)" : e.ToString());
                File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception) { }
        }
    }

    // 关闭确认：最小化到托盘 / 退出 / 取消
    internal class CloseDialog : MiniForm
    {
        public int Result;

        public CloseDialog() : base("关闭 " + Brand.Name, 480, 262, true)
        {
            Body.Paint += PaintBody;

            var bTray = new Btn { Text = "最小化到托盘", Kind = Btn.Style.Primary, Bounds = new Rectangle(24, 168, 132, 32), Font = T.F(9f) };
            bTray.Click += delegate { Result = 1; DialogResult = DialogResult.OK; };

            var bExit = new Btn { Text = "退出程序", Kind = Btn.Style.Soft, Bounds = new Rectangle(166, 168, 96, 32), Font = T.F(9f) };
            bExit.Click += delegate { Result = 2; DialogResult = DialogResult.OK; };

            var bCancel = new Btn { Text = "取消", Kind = Btn.Style.Ghost, Bounds = new Rectangle(272, 168, 72, 32), Font = T.F(9f) };
            bCancel.Click += delegate { DialogResult = DialogResult.Cancel; };

            Body.Controls.Add(bTray);
            Body.Controls.Add(bExit);
            Body.Controls.Add(bCancel);
        }

        void PaintBody(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var f1 = T.FB(12f))
            using (var b1 = new SolidBrush(T.Text))
            using (var f2 = T.F(9f))
            using (var b2 = new SolidBrush(T.Sub))
            {
                g.DrawString("要关闭 " + Brand.Name + " 吗？", f1, b1, new PointF(24, 16));
                g.DrawString("选择「最小化到托盘」后，程序继续在后台运行：", f2, b2, new PointF(24, 54));
                g.DrawString("· 窗口从任务栏隐藏，只在托盘显示图标", f2, b2, new PointF(24, 78));
                g.DrawString("· 双击托盘图标可恢复，右键「退出」才会真正结束", f2, b2, new PointF(24, 102));
            }
        }
    }
}
