using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Vela
{
    /// <summary>
    /// 动效层用的调色板。和 T 解耦，离屏预览工具可以直接构造，
    /// 正式客户端用 FromTheme 从当前主题取色。
    /// </summary>
    public sealed class FxPalette
    {
        public bool Light;
        public Color Bg, SplashBg, Card, Ink, Sub, Dim, Line;
        public Color Pink, PinkFill, PinkStroke;
        public Color Blue, BlueFill, BlueStroke;
        public Color Blush, Eye, Accent, Ok, Bad;

        public static FxPalette Create(bool light)
        {
            var p = new FxPalette();
            p.Light = light;
            if (light)
            {
                p.Bg = Color.FromArgb(243, 245, 250);
                p.SplashBg = Color.FromArgb(243, 245, 250);
                p.Card = Color.FromArgb(255, 255, 255);
                p.Ink = Color.FromArgb(32, 38, 51);
                p.Sub = Color.FromArgb(90, 99, 117);
                p.Dim = Color.FromArgb(142, 150, 168);
                p.Line = Color.FromArgb(219, 224, 234);
                p.Pink = Color.FromArgb(215, 124, 150);
                p.PinkFill = Color.FromArgb(231, 201, 207);
                p.PinkStroke = Color.FromArgb(199, 159, 167);
                p.Blue = Color.FromArgb(110, 154, 205);
                p.BlueFill = Color.FromArgb(195, 213, 227);
                p.BlueStroke = Color.FromArgb(140, 163, 181);
                p.Blush = Color.FromArgb(217, 154, 162);
                p.Eye = Color.FromArgb(26, 29, 36);
                p.Accent = Color.FromArgb(76, 118, 240);
                p.Ok = Color.FromArgb(30, 158, 108);
                p.Bad = Color.FromArgb(212, 72, 86);
            }
            else
            {
                p.Bg = Color.FromArgb(17, 19, 25);
                p.SplashBg = Color.FromArgb(11, 14, 21);
                p.Card = Color.FromArgb(21, 26, 37);
                p.Ink = Color.FromArgb(233, 237, 246);
                p.Sub = Color.FromArgb(154, 164, 184);
                p.Dim = Color.FromArgb(108, 117, 136);
                p.Line = Color.FromArgb(36, 42, 56);
                p.Pink = Color.FromArgb(224, 143, 174);
                p.PinkFill = Color.FromArgb(222, 197, 203);
                p.PinkStroke = Color.FromArgb(191, 156, 163);
                p.Blue = Color.FromArgb(127, 166, 217);
                p.BlueFill = Color.FromArgb(180, 201, 218);
                p.BlueStroke = Color.FromArgb(128, 147, 164);
                p.Blush = Color.FromArgb(226, 166, 172);
                p.Eye = Color.FromArgb(19, 19, 19);
                p.Accent = Color.FromArgb(94, 138, 255);
                p.Ok = Color.FromArgb(66, 200, 145);
                p.Bad = Color.FromArgb(240, 104, 116);
            }
            return p;
        }

        public static FxPalette FromTheme(bool light, Color bg, Color card, Color ink,
            Color sub, Color dim, Color line, Color accent, Color ok, Color bad)
        {
            var p = Create(light);
            p.Bg = bg;
            p.SplashBg = bg;
            p.Card = card;
            p.Ink = ink;
            p.Sub = sub;
            p.Dim = dim;
            p.Line = line;
            p.Accent = accent;
            p.Ok = ok;
            p.Bad = bad;
            return p;
        }
    }

    public static class FxDraw
    {
        public static float Clamp01(double v) { return (float)Math.Max(0, Math.Min(1, v)); }
        public static double Clamp01d(double v) { return Math.Max(0, Math.Min(1, v)); }

        public static float EaseOutCubic(double t)
        {
            t = Clamp01d(t);
            double u = 1 - t;
            return (float)(1 - u * u * u);
        }

        public static float EaseInCubic(double t)
        {
            t = Clamp01d(t);
            return (float)(t * t * t);
        }

        public static float EaseOutBack(double t)
        {
            t = Clamp01d(t);
            const double c1 = 1.70158;
            const double c3 = c1 + 1;
            double u = t - 1;
            return (float)(1 + c3 * u * u * u + c1 * u * u);
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static Color Alpha(Color c, int alpha)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), c);
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            if (radius <= 0 || r.Width <= 1 || r.Height <= 1)
            {
                path.AddRectangle(r);
                return path;
            }
            radius = Math.Min(radius, Math.Min(r.Width, r.Height) / 2);
            int d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d - 1, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d - 1, r.Bottom - d - 1, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d - 1, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void Fill(Graphics g, Rectangle r, int radius, Color c)
        {
            if (c.A <= 0) return;
            using (var path = Round(r, radius))
            using (var b = new SolidBrush(c))
                g.FillPath(b, path);
        }

        public static void Stroke(Graphics g, Rectangle r, int radius, Color c, float width)
        {
            if (c.A <= 0) return;
            using (var path = Round(r, radius))
            using (var p = new Pen(c, width))
                g.DrawPath(p, path);
        }

        /// <summary>径向渐变柔光。之前用同心椭圆会有明显的“鸡蛋纹”，这里改成真正的渐变。</summary>
        public static void SoftEllipse(Graphics g, Rectangle r, Color c, int alpha)
        {
            if (r.Width <= 2 || r.Height <= 2 || alpha <= 0) return;
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(r);
                using (var br = new PathGradientBrush(path))
                {
                    br.CenterColor = Color.FromArgb(alpha, c);
                    br.SurroundColors = new[] { Color.FromArgb(0, c) };
                    br.FocusScales = new PointF(0.12f, 0.12f);
                    g.FillPath(br, path);
                }
            }
        }

        public static void QuadTo(GraphicsPath path, PointF p0, PointF c, PointF p1)
        {
            PointF c1 = new PointF(p0.X + (c.X - p0.X) * 2f / 3f, p0.Y + (c.Y - p0.Y) * 2f / 3f);
            PointF c2 = new PointF(p1.X + (c.X - p1.X) * 2f / 3f, p1.Y + (c.Y - p1.Y) * 2f / 3f);
            path.AddBezier(p0, c1, c2, p1);
        }
    }

    /// <summary>
    /// 双团子绘制器。splash、按钮探头共用同一套路径，避免两边长得不一样。
    /// </summary>
    public static class DuoPainter
    {
        struct MapCtx
        {
            public float X, Y, SX, SY, PivotX, PivotY, SqX, SqY, DX, Blink;

            public PointF P(float x, float y)
            {
                float bx = X + (x - 5.75f) * SX + DX;
                float by = Y + (y - 21.10f) * SY;
                return new PointF(
                    PivotX + (bx - PivotX) * SqX,
                    PivotY + (by - PivotY) * SqY);
            }

            public PointF Eye(float x, float y)
            {
                float bx = X + (x - 5.75f) * SX + DX;
                float by = Y + (y - 21.10f) * SY;
                // 眨眼只压眼睛，不压团子本体；30.4 是内容坐标，不是盒子高度
                float eyeY = Y + (30.4f - 21.10f) * SY;
                by = eyeY + (by - eyeY) * (1f - Blink * 0.92f);
                return new PointF(
                    PivotX + (bx - PivotX) * SqX,
                    PivotY + (by - PivotY) * SqY);
            }
        }

        public static void Draw(Graphics g, Rectangle box, FxPalette p,
            float dxPink, float dxBlue, float sqX, float sqY, float blink, float blushAlpha)
        {
            if (box.Width < 8 || box.Height < 6) return;
            float sx = box.Width / 52.5f;
            float sy = box.Height / 22.2f;
            var pink = new MapCtx
            {
                X = box.X, Y = box.Y, SX = sx, SY = sy,
                PivotX = box.X + box.Width / 2f, PivotY = box.Bottom,
                SqX = sqX, SqY = sqY, DX = dxPink, Blink = blink
            };
            var blue = pink;
            blue.DX = dxBlue;

            // 粉团
            using (var path = PinkPath(pink))
            {
                using (var b = new SolidBrush(p.PinkFill)) g.FillPath(b, path);
                using (var pen = new Pen(p.PinkStroke, Math.Max(1f, 0.85f * sx)))
                    g.DrawPath(pen, path);
            }
            DrawPinkFace(g, pink, p, sx, sy, blushAlpha);

            // 蓝团压在粉团右边，和 Logo 的层叠顺序一致
            using (var path = BluePath(blue))
            {
                using (var b = new SolidBrush(p.BlueFill)) g.FillPath(b, path);
                using (var pen = new Pen(p.BlueStroke, Math.Max(1f, 0.85f * sx)))
                    g.DrawPath(pen, path);
            }
            DrawBlueFace(g, blue, p, sx, sy, blushAlpha);
        }

        static GraphicsPath PinkPath(MapCtx m)
        {
            var path = new GraphicsPath();
            PointF p0 = m.P(5.75f, 38.70f);
            path.AddBezier(p0, m.P(5.75f, 30.55f), m.P(8.65f, 21.10f), m.P(20.25f, 21.10f));
            path.AddBezier(m.P(20.25f, 21.10f), m.P(31.85f, 21.10f), m.P(34.75f, 30.55f), m.P(34.75f, 38.70f));
            FxDraw.QuadTo(path, m.P(34.75f, 38.70f), m.P(34.75f, 42.10f), m.P(31.35f, 42.10f));
            FxDraw.QuadTo(path, m.P(31.35f, 42.10f), m.P(20.25f, 43.30f), m.P(9.15f, 42.10f));
            FxDraw.QuadTo(path, m.P(9.15f, 42.10f), m.P(5.75f, 42.10f), m.P(5.75f, 38.70f));
            path.CloseFigure();
            return path;
        }

        static GraphicsPath BluePath(MapCtx m)
        {
            var path = new GraphicsPath();
            path.AddBezier(m.P(30.25f, 38.70f), m.P(30.25f, 30.99f), m.P(33.05f, 21.90f), m.P(44.25f, 21.90f));
            path.AddBezier(m.P(44.25f, 21.90f), m.P(55.45f, 21.90f), m.P(58.25f, 30.99f), m.P(58.25f, 38.70f));
            FxDraw.QuadTo(path, m.P(58.25f, 38.70f), m.P(58.25f, 42.10f), m.P(54.85f, 42.10f));
            FxDraw.QuadTo(path, m.P(54.85f, 42.10f), m.P(44.25f, 43.30f), m.P(33.65f, 42.10f));
            FxDraw.QuadTo(path, m.P(33.65f, 42.10f), m.P(30.25f, 42.10f), m.P(30.25f, 38.70f));
            path.CloseFigure();
            return path;
        }

        static void DrawPinkFace(Graphics g, MapCtx m, FxPalette p, float sx, float sy, float blush)
        {
            using (var eye = new Pen(p.Eye, Math.Max(1f, 1.70f * sx)))
            {
                eye.StartCap = LineCap.Round;
                eye.EndCap = LineCap.Round;
                using (var path = new GraphicsPath())
                {
                    FxDraw.QuadTo(path, m.Eye(18.60f, 26.40f), m.Eye(15.60f, 30.20f), m.Eye(17.40f, 34.60f));
                    g.DrawPath(eye, path);
                }
                using (var path = new GraphicsPath())
                {
                    FxDraw.QuadTo(path, m.Eye(25.00f, 26.40f), m.Eye(22.00f, 30.20f), m.Eye(23.80f, 34.60f));
                    g.DrawPath(eye, path);
                }
            }

            int a = (int)(255 * Math.Max(0, Math.Min(1, blush)) * 0.55f);
            using (var b = new SolidBrush(Color.FromArgb(a, p.Blush)))
            {
                PointF c1 = m.P(13.20f, 37.50f);
                PointF c2 = m.P(25.60f, 37.90f);
                float r1 = 3.00f * sx;
                float r2 = 2.80f * sx;
                g.FillEllipse(b, c1.X - r1, c1.Y - r1, r1 * 2, r1 * 2);
                g.FillEllipse(b, c2.X - r2, c2.Y - r2, r2 * 2, r2 * 2);
            }
        }

        static void DrawBlueFace(Graphics g, MapCtx m, FxPalette p, float sx, float sy, float blush)
        {
            using (var eye = new Pen(p.Eye, Math.Max(1f, 1.70f * sx)))
            {
                eye.StartCap = LineCap.Round;
                eye.EndCap = LineCap.Round;
                eye.LineJoin = LineJoin.Round;
                g.DrawLines(eye, new[] {
                    m.Eye(33.40f, 26.50f), m.Eye(36.00f, 28.90f), m.Eye(35.60f, 35.30f)
                });
                g.DrawLines(eye, new[] {
                    m.Eye(50.20f, 26.50f), m.Eye(47.60f, 28.90f), m.Eye(48.00f, 35.30f)
                });
            }

            int a = (int)(200 * Math.Max(0, Math.Min(1, blush)) * 0.55f);
            using (var pen = new Pen(Color.FromArgb(a, p.Blush), Math.Max(0.8f, 0.50f * sx)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, m.P(34.10f, 39.10f), m.P(35.70f, 41.70f));
                g.DrawLine(pen, m.P(35.50f, 38.30f), m.P(37.10f, 40.90f));
                g.DrawLine(pen, m.P(36.90f, 37.50f), m.P(38.50f, 40.10f));
                g.DrawLine(pen, m.P(48.20f, 39.10f), m.P(46.60f, 41.70f));
                g.DrawLine(pen, m.P(46.80f, 38.30f), m.P(45.20f, 40.90f));
                g.DrawLine(pen, m.P(45.40f, 37.50f), m.P(43.80f, 40.10f));
            }
        }
    }

    /// <summary>
    /// 开屏场景。纯绘制，不依赖 Form，方便离屏逐帧预览。
    /// 时间用 0..1 的进度，完整版 2.2 秒、短版 1.2 秒共用一套分镜。
    /// </summary>
    public sealed class SplashScene : IDisposable
    {
        public FxPalette P;
        public Font WordFont, TagFont, MetaFont;
        public string Tagline = "让异地的设备，像在同一张内网里";
        public string MetaText = "自建服务器的虚拟局域网与组内文件传输";

        Bitmap _bg;
        int _bgW, _bgH;
        bool _bgLight;
        bool _transparent;

        public SplashScene(FxPalette p, Font word, Font tag, Font meta)
        {
            P = p;
            WordFont = word;
            TagFont = tag;
            MetaFont = meta;
        }

        public void Draw(Graphics g, Rectangle bounds, double elapsedMs, double totalMs)
        {
            Draw(g, bounds, elapsedMs, totalMs, false);
        }

        public void Draw(Graphics g, Rectangle bounds, double elapsedMs, double totalMs, bool transparent)
        {
            double p = totalMs <= 1 ? 1 : FxDraw.Clamp01d(elapsedMs / totalMs);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.CompositingMode = CompositingMode.SourceOver;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            _transparent = transparent;
            if (!transparent)
            {
                EnsureBg(bounds);
                if (_bg != null) g.DrawImageUnscaled(_bg, bounds.X, bounds.Y);
            }

            double exit = FxDraw.Clamp01d((p - 0.80) / 0.18);
            GraphicsState st = g.Save();
            if (exit > 0)
                g.TranslateTransform(0, (float)(-24 * FxDraw.EaseInCubic(exit)));
            DrawForeground(g, bounds, p);
            g.Restore(st);
        }

        void EnsureBg(Rectangle b)
        {
            if (_bg != null && _bgW == b.Width && _bgH == b.Height && _bgLight == P.Light) return;
            if (_bg != null) _bg.Dispose();
            _bgW = b.Width; _bgH = b.Height; _bgLight = P.Light;
            _bg = new Bitmap(b.Width, b.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(_bg))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.CompositingMode = CompositingMode.SourceOver;
                using (var br = new LinearGradientBrush(
                    new Rectangle(0, 0, b.Width, b.Height),
                    FxDraw.Mix(P.SplashBg, P.Blue, 0.035f),
                    P.SplashBg, LinearGradientMode.Vertical))
                    g.FillRectangle(br, 0, 0, b.Width, b.Height);

                int step = 30;
                using (var dot = new SolidBrush(Color.FromArgb(P.Light ? 12 : 15, P.Ink)))
                {
                    for (int y = step; y < b.Height; y += step)
                        for (int x = step; x < b.Width; x += step)
                            g.FillRectangle(dot, x, y, 1, 1);
                }

                using (var glow = new SolidBrush(Color.FromArgb(P.Light ? 18 : 24, P.Pink)))
                    g.FillEllipse(glow, b.Width * 0.06f, b.Height * 0.18f, b.Width * 0.55f, b.Height * 0.55f);
                using (var glow = new SolidBrush(Color.FromArgb(P.Light ? 16 : 22, P.Blue)))
                    g.FillEllipse(glow, b.Width * 0.46f, b.Height * 0.30f, b.Width * 0.52f, b.Height * 0.50f);
            }
        }

        void DrawForeground(Graphics g, Rectangle b, double p)
        {
            float cx = b.Width / 2f;
            int duoW = (int)Math.Min(520, b.Width * 0.56);
            int duoH = (int)(duoW * 0.42);
            int duoTop = (int)(b.Height * 0.20f);
            var box = new Rectangle((int)(cx - duoW / 2f), duoTop, duoW, duoH);
            int wordTop = box.Bottom + 6;
            float wordSize = b.Height * 0.15f;
            int wordH = (int)(wordSize * 1.05f);
            int tagY = wordTop + wordH + 10;
            int metaY = tagY + 34;

            float enter = FxDraw.EaseOutCubic(FxDraw.Clamp01(p / 0.25));
            float dxPink = -(1 - enter) * 470f;
            float dxBlue = (1 - enter) * 470f;

            if (p > 0.25)
            {
                float rec = (float)(Math.Exp(-(p - 0.25) * 11) * Math.Sin((p - 0.25) * 38) * 9);
                dxPink -= rec;
                dxBlue += rec;
            }

            double q = Math.Exp(-Math.Pow((p - 0.255) / 0.048, 2));
            float sqX = 1f + (float)q * 0.065f;
            float sqY = 1f - (float)q * 0.125f;

            double blinkD = (p - 0.40) / 0.085;
            float blink = blinkD > 0 && blinkD < 1 ? (float)Math.Sin(blinkD * Math.PI) : 0;
            float blush = 0.55f + 0.18f * (float)Math.Sin(Math.Max(0, p - 0.30) * 12);

            DrawShock(g, box, p);
            DrawArc(g, box, p);
            DuoPainter.Draw(g, box, P, dxPink, dxBlue, sqX, sqY, blink, blush);
            DrawFlash(g, box, p);
            DrawDust(g, box, p);
            DrawWordmark(g, b, wordTop, wordH, p);
            DrawTagline(g, b, tagY, p);
            DrawMeta(g, b, metaY, p);
        }

        static PointF QuadPoint(PointF a, PointF c, PointF b, float t)
        {
            float u = 1 - t;
            return new PointF(
                u * u * a.X + 2 * u * t * c.X + t * t * b.X,
                u * u * a.Y + 2 * u * t * c.Y + t * t * b.Y);
        }

        void DrawArc(Graphics g, Rectangle box, double p)
        {
            float ap = FxDraw.Clamp01((p - 0.28) / 0.11);
            if (ap <= 0) return;

            float sx = box.Width / 52.5f;
            float sy = box.Height / 22.2f;
            float ox = box.X + (0 - 5.75f) * sx;
            float oy = box.Y + (0 - 21.10f) * sy;
            PointF a = new PointF(ox + 29.4f * sx, oy + 21.4f * sy);
            PointF c = new PointF(ox + 32.0f * sx, oy + 18.2f * sy);
            PointF e = new PointF(ox + 34.6f * sx, oy + 21.4f * sy);

            int n = 32;
            var pts = new List<PointF>();
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                if (t > ap) break;
                pts.Add(QuadPoint(a, c, e, t));
            }
            if (pts.Count < 2) return;

            var rect = new RectangleF(
                Math.Min(a.X, e.X) - 2, Math.Min(c.Y, a.Y) - 2,
                Math.Abs(e.X - a.X) + 4, Math.Max(Math.Abs(a.Y - c.Y), Math.Abs(e.Y - c.Y)) + 4);
            using (var br = new LinearGradientBrush(rect, P.Pink, P.Blue, LinearGradientMode.Horizontal))
            {
                using (var glow = new Pen(Color.FromArgb(P.Light ? 26 : 40, P.Blue), 5f))
                {
                    glow.StartCap = LineCap.Round;
                    glow.EndCap = LineCap.Round;
                    g.DrawLines(glow, pts.ToArray());
                }
                using (var core = new Pen(br, 1.6f))
                {
                    core.StartCap = LineCap.Round;
                    core.EndCap = LineCap.Round;
                    g.DrawLines(core, pts.ToArray());
                }
            }

            if (ap > 0.55)
            {
                using (var dot = new SolidBrush(Color.FromArgb(235, 245, 250)))
                {
                    for (int k = 0; k < 3; k++)
                    {
                        float u = (float)((p * 2.4 + k * 0.33) % 1.0);
                        if (u > ap) continue;
                        PointF q = QuadPoint(a, c, e, u);
                        g.FillEllipse(dot, q.X - 1.7f, q.Y - 1.7f, 3.4f, 3.4f);
                    }
                }
            }

            float node = 2.4f + 0.6f * (float)Math.Sin(p * 10);
            using (var b = new SolidBrush(Color.FromArgb(210, P.Pink)))
                g.FillEllipse(b, a.X - node, a.Y - node, node * 2, node * 2);
            using (var b = new SolidBrush(Color.FromArgb(210, P.Blue)))
                g.FillEllipse(b, e.X - node, e.Y - node, node * 2, node * 2);
        }

        void DrawShock(Graphics g, Rectangle box, double p)
        {
            float r = FxDraw.Clamp01((p - 0.245) / 0.12);
            if (r <= 0) return;
            float cx = box.X + box.Width / 2f;
            float cy = box.Y + box.Height * 0.79f;
            for (int k = 0; k < 2; k++)
            {
                float rr = FxDraw.Clamp01(r - k * 0.14f);
                if (rr <= 0) continue;
                float radius = 18 + 120 * FxDraw.EaseOutCubic(rr);
                int alpha = (int)((P.Light ? 70 : 110) * (1 - rr));
                using (var pen = new Pen(Color.FromArgb(alpha, k == 0 ? P.Pink : P.Blue), 2f))
                    g.DrawEllipse(pen, cx - radius, cy - radius * 0.45f, radius * 2, radius * 0.9f);
            }
        }

        void DrawFlash(Graphics g, Rectangle box, double p)
        {
            float f = FxDraw.Clamp01((p - 0.245) / 0.055);
            if (f <= 0 || f >= 1) return;
            float cx = box.X + box.Width / 2f;
            float cy = box.Y + box.Height * 0.78f;
            int alpha = (int)((P.Light ? 80 : 120) * (1 - f));
            FxDraw.SoftEllipse(g, new Rectangle((int)cx - 66, (int)cy - 48, 132, 96), Color.White, alpha);
        }

        void DrawDust(Graphics g, Rectangle box, double p)
        {
            float d = FxDraw.Clamp01((p - 0.245) / 0.24);
            if (d <= 0 || d >= 1) return;
            float cx = box.X + box.Width / 2f;
            float cy = box.Y + box.Height * 0.78f;
            var cols = new[] { P.Pink, P.Blue, Color.White, P.Pink, P.Blue };
            for (int i = 0; i < 10; i++)
            {
                double ang = -Math.PI * 0.92 + i * (Math.PI * 1.84 / 9.0);
                float sp = 26 + (i % 4) * 13;
                float x = cx + (float)Math.Cos(ang) * sp * d * 2.2f;
                float y = cy + (float)Math.Sin(ang) * sp * d * 1.4f + 65 * d * d;
                int a = (int)(210 * (1 - d));
                float sz = 2.2f + (i % 3);
                using (var b = new SolidBrush(Color.FromArgb(a, cols[i % cols.Length])))
                    g.FillEllipse(b, x - sz / 2, y - sz / 2, sz, sz);
            }
        }

        void DrawWordmark(Graphics g, Rectangle b, int top, int height, double p)
        {
            float w = FxDraw.EaseOutCubic(FxDraw.Clamp01((p - 0.40) / 0.18));
            if (w <= 0 || WordFont == null) return;

            using (var sf = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                sf.FormatFlags |= StringFormatFlags.NoWrap;
                var sizeVe = g.MeasureString("Ve", WordFont, PointF.Empty, sf);
                var sizeLa = g.MeasureString("la", WordFont, PointF.Empty, sf);
                float total = sizeVe.Width + sizeLa.Width - 2;
                float x = (b.Width - total) / 2f;
                float laX = x + sizeVe.Width - 2;

                GraphicsState st = g.Save();
                g.SetClip(new RectangleF(x - 42, top + (1 - w) * height, total + 84, height + 12));
                if (_transparent)
                    using (var shadow = new SolidBrush(Color.FromArgb(48, 0, 0, 0)))
                    {
                        g.DrawString("Ve", WordFont, shadow, x + 0.8f, top + 1.8f, sf);
                        g.DrawString("la", WordFont, shadow, laX + 0.8f, top + 1.8f, sf);
                    }
                using (var pink = new SolidBrush(P.Pink))
                using (var blue = new SolidBrush(P.Blue))
                {
                    g.DrawString("Ve", WordFont, pink, x, top, sf);
                    g.DrawString("la", WordFont, blue, laX, top, sf);
                }
                g.Restore(st);
            }
        }

        void DrawTagline(Graphics g, Rectangle b, int y, double p)
        {
            float t = FxDraw.Clamp01((p - 0.55) / 0.12);
            if (t <= 0 || TagFont == null) return;
            int a = (int)(255 * t);
            using (var sf = new StringFormat { Alignment = StringAlignment.Center })
            {
                if (_transparent)
                    using (var sh = new SolidBrush(Color.FromArgb((int)(70 * t), 0, 0, 0)))
                        g.DrawString(Tagline, TagFont, sh, new RectangleF(0, y + 1.2f + (1 - t) * 7, b.Width, 26), sf);
                using (var br = new SolidBrush(Color.FromArgb(a, P.Sub)))
                    g.DrawString(Tagline, TagFont, br, new RectangleF(0, y + (1 - t) * 7, b.Width, 26), sf);
            }
        }

        void DrawMeta(Graphics g, Rectangle b, int y, double p)
        {
            float t = FxDraw.Clamp01((p - 0.66) / 0.12);
            if (t <= 0 || MetaFont == null) return;
            int a = (int)(210 * t);
            using (var sf = new StringFormat { Alignment = StringAlignment.Center })
            {
                if (_transparent)
                    using (var sh = new SolidBrush(Color.FromArgb((int)(60 * t), 0, 0, 0)))
                        g.DrawString(MetaText, MetaFont, sh, new RectangleF(0, y + 1, b.Width, 22), sf);
                using (var br = new SolidBrush(Color.FromArgb(a, P.Dim)))
                    g.DrawString(MetaText, MetaFont, br, new RectangleF(0, y, b.Width, 22), sf);
            }
        }

        public void Dispose()
        {
            if (_bg != null) { _bg.Dispose(); _bg = null; }
        }
    }

    /// <summary>
    /// 按钮动效：波纹、团子探头、成功粒子、卡片闪光、状态栏光带、顶部 Toast。
    /// 坐标是主窗体客户区坐标，叠加窗按同一坐标系绘制。
    /// </summary>
    public sealed class ButtonFx
    {
        public FxPalette Palette;
        public Font ToastFont;

        readonly Stopwatch _sw = Stopwatch.StartNew();
        readonly List<RippleFx> _ripples = new List<RippleFx>();
        readonly List<PeekFx> _peeks = new List<PeekFx>();
        readonly List<BurstFx> _bursts = new List<BurstFx>();
        readonly List<FlashFx> _flashes = new List<FlashFx>();
        readonly List<GlowFx> _glows = new List<GlowFx>();
        ToastFx _toast;

        class RippleFx { public double Start; public Rectangle Btn; public Point P; }
        class PeekFx { public double Start; public Rectangle Btn; }
        class FlashFx { public double Start; public Rectangle Rect; public bool Ok; }
        class GlowFx { public double Start; public Rectangle Rect; public bool Ok; }
        class ToastFx { public double Start; public string Text; public int Kind; }
        class Particle { public float VX, VY, Size; public Color Color; }
        class BurstFx { public double Start; public Rectangle Btn; public List<Particle> Particles; }

        public ButtonFx(FxPalette palette, Font toastFont)
        {
            Palette = palette;
            ToastFont = toastFont;
        }

        public double Now { get { return _sw.Elapsed.TotalSeconds; } }

        public void Ripple(Rectangle btn, Point p)
        {
            if (btn.Width < 4) return;
            _ripples.Add(new RippleFx { Start = Now, Btn = btn, P = p });
            if (_ripples.Count > 4) _ripples.RemoveAt(0);
        }

        public void Peek(Rectangle btn)
        {
            if (btn.Width < 4) return;
            _peeks.Add(new PeekFx { Start = Now, Btn = btn });
            if (_peeks.Count > 2) _peeks.RemoveAt(0);
        }

        public void Burst(Rectangle btn)
        {
            if (btn.Width < 4) return;
            var rnd = new Random((int)(Now * 1000) ^ btn.X ^ (btn.Y << 8));
            var cols = new[] { Palette.Pink, Palette.Blue, Palette.Ok, Color.White, Palette.Accent };
            var ps = new List<Particle>();
            for (int i = 0; i < 26; i++)
            {
                double a = rnd.NextDouble() * Math.PI * 2;
                float sp = 55 + (float)rnd.NextDouble() * 190;
                ps.Add(new Particle
                {
                    VX = (float)Math.Cos(a) * sp,
                    VY = (float)Math.Sin(a) * sp - 40,
                    Size = 2.2f + (float)rnd.NextDouble() * 3.6f,
                    Color = cols[i % cols.Length]
                });
            }
            _bursts.Add(new BurstFx { Start = Now, Btn = btn, Particles = ps });
            if (_bursts.Count > 3) _bursts.RemoveAt(0);
        }

        public void Flash(Rectangle rect, bool ok)
        {
            if (rect.Width < 4) return;
            _flashes.Add(new FlashFx { Start = Now, Rect = rect, Ok = ok });
            if (_flashes.Count > 3) _flashes.RemoveAt(0);
        }

        public void Glow(Rectangle rect, bool ok)
        {
            if (rect.Width < 4) return;
            _glows.Add(new GlowFx { Start = Now, Rect = rect, Ok = ok });
            if (_glows.Count > 2) _glows.RemoveAt(0);
        }

        public void Toast(string text, int kind)
        {
            _toast = new ToastFx { Start = Now, Text = text, Kind = kind };
        }

        public bool Active
        {
            get
            {
                Prune();
                return _ripples.Count > 0 || _peeks.Count > 0 || _bursts.Count > 0 ||
                       _flashes.Count > 0 || _glows.Count > 0 || _toast != null;
            }
        }

        void Prune()
        {
            double t = Now;
            _ripples.RemoveAll(x => t - x.Start > 0.70);
            _peeks.RemoveAll(x => t - x.Start > 1.75);
            _bursts.RemoveAll(x => t - x.Start > 1.20);
            _flashes.RemoveAll(x => t - x.Start > 0.75);
            _glows.RemoveAll(x => t - x.Start > 0.95);
            if (_toast != null && t - _toast.Start > 2.55) _toast = null;
        }

        public void Draw(Graphics g, double now)
        {
            Prune();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.CompositingMode = CompositingMode.SourceOver;

            for (int i = 0; i < _flashes.Count; i++) DrawFlash(g, _flashes[i], now);
            for (int i = 0; i < _bursts.Count; i++) DrawBurst(g, _bursts[i], now);
            for (int i = 0; i < _ripples.Count; i++) DrawRipple(g, _ripples[i], now);
            for (int i = 0; i < _peeks.Count; i++) DrawPeek(g, _peeks[i], now);
            for (int i = 0; i < _glows.Count; i++) DrawGlow(g, _glows[i], now);
            if (_toast != null) DrawToast(g, _toast, now);
        }

        void DrawRipple(Graphics g, RippleFx x, double now)
        {
            float t = FxDraw.Clamp01((now - x.Start) / 0.62);
            if (t <= 0 || t >= 1) return;
            float e = FxDraw.EaseOutCubic(t);
            float rad = Math.Max(x.Btn.Width, x.Btn.Height) * (0.35f + e * 1.15f);
            int a = (int)(80 * (1 - t));
            using (var clip = FxDraw.Round(x.Btn, 9))
            {
                GraphicsState st = g.Save();
                g.SetClip(clip);
                using (var b = new SolidBrush(Color.FromArgb(a, 255, 255, 255)))
                    g.FillEllipse(b, x.Btn.X + x.P.X - rad, x.Btn.Y + x.P.Y - rad, rad * 2, rad * 2);
                g.Restore(st);
            }
        }

        void DrawPeek(Graphics g, PeekFx x, double now)
        {
            double t = now - x.Start;
            if (t < 0 || t > 1.72) return;
            float up;
            if (t < 0.26) up = FxDraw.EaseOutCubic(t / 0.26);
            else if (t < 1.12) up = 1f;
            else if (t < 1.42) up = 1f - FxDraw.EaseInCubic((t - 1.12) / 0.30);
            else up = 0;
            if (up <= 0.001f) return;

            int bw = 128;
            int bh = 58;
            int top = x.Btn.Top + 12 - (int)(bh * up);
            var box = new Rectangle(x.Btn.X + x.Btn.Width / 2 - bw / 2, top, bw, bh);
            float blinkD = (float)((t - 0.52) / 0.14);
            float blink = blinkD > 0 && blinkD < 1 ? (float)Math.Sin(blinkD * Math.PI) : 0;

            GraphicsState st = g.Save();
            g.SetClip(new Rectangle(x.Btn.X - 40, x.Btn.Top - 90, x.Btn.Width + 80, 90));
            DuoPainter.Draw(g, box, Palette, 0, 0, 1f, 1f, blink, 0.8f);
            g.Restore(st);
        }

        void DrawBurst(Graphics g, BurstFx x, double now)
        {
            double t = now - x.Start;
            if (t < 0 || t > 1.15) return;
            float cx = x.Btn.X + x.Btn.Width / 2f;
            float cy = x.Btn.Y + x.Btn.Height / 2f;

            for (int k = 0; k < 2; k++)
            {
                float tt = FxDraw.Clamp01((float)t / 0.60f - k * 0.12f);
                if (tt <= 0) continue;
                float r = 10 + 62 * FxDraw.EaseOutCubic(tt);
                int a = (int)((Palette.Light ? 80 : 120) * (1 - tt));
                using (var pen = new Pen(Color.FromArgb(a, k == 0 ? Palette.Ok : Palette.Blue), 2.0f))
                    g.DrawEllipse(pen, cx - r, cy - r * 0.64f, r * 2, r * 1.28f);
            }

            foreach (var p in x.Particles)
            {
                float px = cx + p.VX * (float)t;
                float py = cy + p.VY * (float)t + 150 * (float)(t * t);
                int a = (int)(220 * (1 - t / 1.12));
                using (var b = new SolidBrush(Color.FromArgb(Math.Max(0, a), p.Color)))
                    g.FillEllipse(b, px - p.Size / 2, py - p.Size / 2, p.Size, p.Size);
            }
        }

        void DrawFlash(Graphics g, FlashFx x, double now)
        {
            double t = now - x.Start;
            if (t < 0 || t > 0.72) return;
            float f = FxDraw.Clamp01((float)t / 0.62f);
            Color c = x.Ok ? Palette.Ok : Palette.Bad;
            int a = (int)((Palette.Light ? 85 : 130) * (1 - f));
            using (var path = FxDraw.Round(x.Rect, 14))
            using (var pen = new Pen(Color.FromArgb(a, c), 2f + 2f * (1 - f)))
                g.DrawPath(pen, path);
            // 卡片内侧一层很淡的色，强调“刚刷新过”
            using (var path = FxDraw.Round(x.Rect, 14))
            using (var b = new SolidBrush(Color.FromArgb((int)(a * 0.10), c)))
                g.FillPath(b, path);
        }

        void DrawGlow(Graphics g, GlowFx x, double now)
        {
            double t = now - x.Start;
            if (t < 0 || t > 0.92) return;
            float f = FxDraw.Clamp01((float)t / 0.82f);
            Color c = x.Ok ? Palette.Ok : Palette.Bad;
            int a = (int)((Palette.Light ? 90 : 150) * (1 - f));
            int h = 5;
            var r = new Rectangle(x.Rect.X + 10, x.Rect.Bottom - h, Math.Max(2, x.Rect.Width - 20), h);
            using (var br = new LinearGradientBrush(r, Color.Transparent, Color.FromArgb(a, c), LinearGradientMode.Vertical))
                g.FillRectangle(br, r);
        }

        void DrawToast(Graphics g, ToastFx x, double now)
        {
            double t = now - x.Start;
            if (t < 0 || t > 2.5) return;
            float enter = FxDraw.EaseOutBack(t / 0.24);
            float exit = FxDraw.Clamp01((float)(t - 2.05) / 0.30f);
            int alpha = (int)(255 * (1 - exit));
            if (alpha <= 0) return;

            Color accent = x.Kind == 0 ? Palette.Ok : (x.Kind == 1 ? Palette.Bad : Palette.Accent);
            string text = x.Text ?? "";
            Font f = ToastFont;
            {
                SizeF sz = g.MeasureString(text, f);
                int w = Math.Min(560, (int)sz.Width + 58);
                int h = 38;
                int left = (int)((g.VisibleClipBounds.Width - w) / 2);
                int top = (int)(54 + (1 - enter) * -10 - exit * 8);
                var r = new Rectangle(left, top, w, h);

                using (var shadow = new SolidBrush(Color.FromArgb((int)(alpha * 0.35), 0, 0, 0)))
                    FxDraw.Fill(g, new Rectangle(r.X, r.Y + 2, r.Width, r.Height), 19, Color.FromArgb((int)(alpha * 0.30), 0, 0, 0));
                FxDraw.Fill(g, r, 19, Color.FromArgb(alpha, Palette.Card));
                FxDraw.Stroke(g, r, 19, Color.FromArgb((int)(alpha * 0.35), accent), 1f);

                int cx = r.X + 19;
                int cy = r.Y + h / 2;
                using (var b = new SolidBrush(Color.FromArgb(alpha, accent)))
                    g.FillEllipse(b, cx - 8, cy - 8, 16, 16);
                using (var pen = new Pen(Color.FromArgb(alpha, Palette.Card), 1.8f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    if (x.Kind == 0)
                    {
                        g.DrawLines(pen, new[] {
                            new PointF(cx - 3.6f, cy), new PointF(cx - 1.0f, cy + 2.8f), new PointF(cx + 4.0f, cy - 3.0f)
                        });
                    }
                    else if (x.Kind == 1)
                    {
                        g.DrawLine(pen, cx - 3, cy - 3, cx + 3, cy + 3);
                        g.DrawLine(pen, cx + 3, cy - 3, cx - 3, cy + 3);
                    }
                    else
                    {
                        g.DrawLine(pen, cx, cy - 4, cx, cy + 1);
                        g.DrawLine(pen, cx, cy + 4, cx, cy + 4.4f);
                    }
                }

                using (var sf = new StringFormat { LineAlignment = StringAlignment.Center })
                using (var b = new SolidBrush(Color.FromArgb(alpha, Palette.Ink)))
                    g.DrawString(text, f, b, new RectangleF(r.X + 34, r.Y, r.Width - 46, h), sf);
            }
        }
    }
}
