using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Vela
{
    // 把 B1 方案（鲜黄→粉 + 两组递减光点交叉）离线渲染成 PNG，用于预览
    static class LogoRender
    {
        static GraphicsPath Circle(float cx, float cy, float r)
        {
            var p = new GraphicsPath();
            p.AddEllipse(cx - r, cy - r, r * 2, r * 2);
            return p;
        }

        static GraphicsPath Round(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath();
            p.AddArc(x, y, r * 2, r * 2, 180, 90);
            p.AddArc(x + w - r * 2, y, r * 2, r * 2, 270, 90);
            p.AddArc(x + w - r * 2, y + h - r * 2, r * 2, r * 2, 0, 90);
            p.AddArc(x, y + h - r * 2, r * 2, r * 2, 90, 90);
            p.CloseFigure();
            return p;
        }

        static void Ball(Graphics g, float cx, float cy, float r, Color baseC, Color bright, Color nei, float halo)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (halo > 0)
            {
                float hr = r * 1.9f;
                using (var hp = Circle(cx, cy, hr))
                using (var pgb = new PathGradientBrush(hp))
                {
                    pgb.CenterColor = Color.FromArgb((int)(150 * halo), baseC);
                    pgb.SurroundColors = new[] { Color.FromArgb(0, baseC) };
                    pgb.CenterPoint = new PointF(cx, cy);
                    g.FillPath(pgb, hp);
                }
            }

            using (var bp = Circle(cx, cy, r))
            using (var b = new SolidBrush(baseC))
                g.FillPath(b, bp);

            // 亮心
            using (var hp = Circle(cx, cy, r))
            using (var pgb = new PathGradientBrush(hp))
            {
                pgb.CenterColor = Color.FromArgb(235, bright);
                pgb.SurroundColors = new[] { Color.FromArgb(0, bright) };
                pgb.CenterPoint = new PointF(cx - r * 0.26f, cy - r * 0.30f);
                g.FillPath(pgb, hp);
            }

            // 边缘染邻色
            using (var rp = Circle(cx, cy, r))
            using (var pgb = new PathGradientBrush(rp))
            {
                pgb.CenterColor = Color.FromArgb(0, nei);
                pgb.SurroundColors = new[] { Color.FromArgb(120, nei) };
                pgb.CenterPoint = new PointF(cx, cy);
                g.FillPath(pgb, rp);
            }
        }

        static void Draw(Graphics g, float size)
        {
            float s = size / 64f;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var rect = new RectangleF(0, 0, size, size);
            using (var edge = Round(0, 0, size, size, 15f * s))
            {
                using (var bg = new LinearGradientBrush(rect,
                    Color.FromArgb(0xFF, 0xE0, 0x66), Color.FromArgb(0xFF, 0x6F, 0xA5), 45f))
                {
                    bg.InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(0xFF, 0xE0, 0x66), Color.FromArgb(0xFF, 0xB5, 0x5C), Color.FromArgb(0xFF, 0x6F, 0xA5) },
                        Positions = new[] { 0f, 0.52f, 1f }
                    };
                    g.FillPath(bg, edge);
                }

                // 顶部高光
                var glossRect = new RectangleF(0, 0, size, size * 0.47f);
                using (var gl = new LinearGradientBrush(glossRect,
                    Color.FromArgb(90, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                {
                    var old = g.Clip;
                    g.SetClip(edge, CombineMode.Intersect);
                    g.FillRectangle(gl, glossRect);
                    g.Clip = old;
                }
            }

            Color R = Color.FromArgb(0xFF, 0x4D, 0x6D), Rb = Color.FromArgb(0xFF, 0xF0, 0xF2), Rn = Color.FromArgb(0xFF, 0x2E, 0x7E);
            Color G = Color.FromArgb(0x35, 0xD0, 0x7F), Gb = Color.FromArgb(0xF0, 0xFF, 0xF6), Gn = Color.FromArgb(0x00, 0xB8, 0xC4);
            Color B = Color.FromArgb(0x4C, 0x7D, 0xFF), Bb = Color.FromArgb(0xF2, 0xF6, 0xFF), Bn = Color.FromArgb(0x9A, 0x5B, 0xFF);
            Color Y = Color.FromArgb(0xFF, 0xC8, 0x3D), Yb = Color.FromArgb(0xFF, 0xFD, 0xF0), Yn = Color.FromArgb(0xFF, 0x7A, 0x3D);

            // 帆 1：左下(大) → 右上(小)
            Ball(g, 20f * s, 46f * s, 4.6f * s, R, Rb, Rn, 1.0f);
            Ball(g, 26.7f * s, 37f * s, 3.4f * s, G, Gb, Gn, 0.9f);
            Ball(g, 37.3f * s, 23f * s, 2.9f * s, B, Bb, Bn, 0.5f);
            Ball(g, 44f * s, 14f * s, 2.2f * s, Y, Yb, Yn, 0f);

            // 帆 2：右下(小) → 左上(大)
            Ball(g, 44f * s, 46f * s, 2.2f * s, Y, Yb, Yn, 0f);
            Ball(g, 37.3f * s, 37f * s, 2.9f * s, B, Bb, Bn, 0.4f);
            Ball(g, 26.7f * s, 23f * s, 3.4f * s, R, Rb, Rn, 0.9f);
            Ball(g, 20f * s, 14f * s, 4.6f * s, G, Gb, Gn, 1.0f);
        }

        static Bitmap Make(float px)
        {
            int n = (int)Math.Round(px);
            var bmp = new Bitmap(n, n, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.ScaleTransform(n / 64f, n / 64f);
                Draw(g, 64f);
            }
            return bmp;
        }

        static Bitmap Scale(Bitmap src, int n)
        {
            var dst = new Bitmap(n, n, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(dst))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.DrawImage(src, new Rectangle(0, 0, n, n));
            }
            return dst;
        }

        public static void Main(string[] argv)
        {
            string dir = argv.Length > 0 ? argv[0] : ".";
            string mode = argv.Length > 1 ? argv[1] : "dark";

            using (var big = Make(512))
            {
                big.Save(Path.Combine(dir, "logo-preview.png"), ImageFormat.Png);

                // 尺寸条：128 / 64 / 48 / 32 / 24 / 16
                int[] sizes = new int[] { 128, 64, 48, 32, 24, 16 };
                int pad = 22, gap = 18;
                int w = pad * 2 + gap * (sizes.Length - 1);
                foreach (int s in sizes) w += s;
                int h = pad * 2 + 128;

                using (var strip = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(strip))
                {
                    g.Clear(mode == "light" ? Color.FromArgb(0xF4, 0xF6, 0xFB) : Color.FromArgb(0x0B, 0x0D, 0x13));
                    int x = pad;
                    foreach (int s in sizes)
                    {
                        using (var sm = Scale(big, s))
                            g.DrawImageUnscaled(sm, x, pad + (128 - s) / 2);
                        x += s + gap;
                    }
                    strip.Save(Path.Combine(dir, "logo-strip-" + mode + ".png"), ImageFormat.Png);
                }
            }
            Console.WriteLine("ok");
        }
    }
}
