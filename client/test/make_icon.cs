using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Vela
{
    // 生成 app.ico（PNG 压缩条目，Vista+ 支持；Explorer / 任务栏 / 托盘都能正确显示）
    internal static class MakeIcon
    {
        static Bitmap Draw(int s)
        {
            var bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                float pad = s * 0.03f;
                var rect = new RectangleF(pad, pad, s - pad * 2, s - pad * 2);
                float rad = s * 0.22f;

                using (var path = Round(rect, rad))
                using (var brush = new LinearGradientBrush(rect,
                           Color.FromArgb(255, 94, 138, 255), Color.FromArgb(255, 158, 108, 255), 45f))
                    g.FillPath(brush, path);

                // 顶部高光，小尺寸下让图形更立体
                if (s >= 32)
                {
                    using (var path = Round(new RectangleF(pad, pad, s - pad * 2, (s - pad * 2) * 0.5f), rad))
                    using (var hl = new LinearGradientBrush(new RectangleF(0, 0, s, s),
                               Color.FromArgb(46, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                        g.FillPath(hl, path);
                }

                // 白色 V
                string ch = "V";
                using (var f = new Font("Segoe UI", s * 0.60f, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    var sz = g.MeasureString(ch, f);
                    var pt = new PointF((s - sz.Width) / 2f + s * 0.02f, (s - sz.Height) / 2f + s * 0.01f);
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(ch, f, Brushes.White, new RectangleF(0, 0, s, s), sf);
                }
            }
            return bmp;
        }

        static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2f;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // 生成 32bpp DIB 条目（BITMAPINFOHEADER + BGRA 自下而上 + AND 掩码）
        static byte[] Dib(Bitmap bmp)
        {
            int w = bmp.Width, h = bmp.Height;
            int xorBytes = w * h * 4;
            int maskRow = ((w + 31) / 32) * 4;
            int maskBytes = maskRow * h;
            var buf = new byte[40 + xorBytes + maskBytes];

            using (var ms = new MemoryStream(buf, true))
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(40);            // biSize
                bw.Write(w);             // biWidth
                bw.Write(h * 2);         // biHeight (XOR + AND)
                bw.Write((ushort)1);     // biPlanes
                bw.Write((ushort)32);    // biBitCount
                bw.Write(0);             // biCompression = BI_RGB
                bw.Write(xorBytes + maskBytes);
                bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
            }

            for (int y = h - 1; y >= 0; y--)
            {
                int row = 40 + (h - 1 - y) * w * 4;
                for (int x = 0; x < w; x++)
                {
                    Color c = bmp.GetPixel(x, y);
                    buf[row + x * 4 + 0] = c.B;
                    buf[row + x * 4 + 1] = c.G;
                    buf[row + x * 4 + 2] = c.R;
                    buf[row + x * 4 + 3] = c.A;
                }
            }
            // AND 掩码全 0（表示“全部可见”，透明度由 alpha 通道决定）
            return buf;
        }

        [STAThread]
        static int Main(string[] args)
        {
            string outPath = args.Length > 0 ? args[0] : "app.ico";
            int[] sizes = { 16, 24, 32, 48, 64, 128 };

            var blobs = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++)
            {
                using (var bmp = Draw(sizes[i])) blobs[i] = Dib(bmp);
            }

            using (var fs = new FileStream(outPath, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                w.Write((ushort)0);              // reserved
                w.Write((ushort)1);              // type = icon
                w.Write((ushort)sizes.Length);   // count

                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    byte dim = (byte)(sizes[i] >= 256 ? 0 : sizes[i]);
                    w.Write(dim);                // width  (0 = 256)
                    w.Write(dim);                // height
                    w.Write((byte)0);            // colors
                    w.Write((byte)0);            // reserved
                    w.Write((ushort)1);          // planes
                    w.Write((ushort)32);         // bpp
                    w.Write((uint)blobs[i].Length);
                    w.Write((uint)offset);
                    offset += blobs[i].Length;
                }
                foreach (var b in blobs) w.Write(b);
            }

            Console.WriteLine("saved " + Path.GetFullPath(outPath) + "  " + new FileInfo(outPath).Length + " bytes");
            return 0;
        }
    }
}
