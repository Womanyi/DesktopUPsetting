using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class IconGen
{
    static GraphicsPath Round(RectangleF r, float radius)
    {
        GraphicsPath p = new GraphicsPath();
        float d = radius * 2f;
        if (d > r.Width) d = r.Width;
        if (d > r.Height) d = r.Height;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static void DrawStar(Graphics g, float cx, float cy, float r, Color color)
    {
        PointF[] pts = new PointF[8];
        for (int i = 0; i < 8; i++)
        {
            double ang = -Math.PI / 2 + i * Math.PI / 4;
            float rr = (i % 2 == 0) ? r : r * 0.28f;
            pts[i] = new PointF(cx + (float)(Math.Cos(ang) * rr), cy + (float)(Math.Sin(ang) * rr));
        }
        using (SolidBrush b = new SolidBrush(color)) g.FillPolygon(b, pts);
    }

    static Bitmap Render(int size)
    {
        Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            float m = size * 0.035f;
            RectangleF r = new RectangleF(m, m, size - 2 * m, size - 2 * m);
            float rad = r.Width * 0.27f;
            using (GraphicsPath p = Round(r, rad))
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, 0, size, size), Color.FromArgb(0x9B, 0x7C, 0xFF), Color.FromArgb(0x45, 0xC2, 0xE3), 45f))
            {
                g.FillPath(b, p);
            }
            GraphicsState st = g.Save();
            using (GraphicsPath clip = Round(r, rad))
            {
                g.SetClip(clip);
                using (GraphicsPath glow = new GraphicsPath())
                {
                    glow.AddEllipse(r.X + r.Width * 0.22f, r.Y - r.Height * 0.28f, r.Width * 0.95f, r.Height * 0.95f);
                    using (PathGradientBrush pb = new PathGradientBrush(glow))
                    {
                        pb.CenterColor = Color.FromArgb(105, 255, 255, 255);
                        pb.SurroundColors = new Color[] { Color.FromArgb(0, 255, 255, 255) };
                        g.FillPath(pb, glow);
                    }
                }
                if (size >= 24)
                {
                    using (Pen pen = new Pen(Color.FromArgb(115, 255, 255, 255), Math.Max(1f, size * 0.042f)))
                        g.DrawArc(pen, r.X + r.Width * 0.06f, r.Y + r.Height * 0.50f, r.Width * 1.32f, r.Height * 0.56f, 185, 155);
                }
            }
            g.Restore(st);
            DrawStar(g, r.X + r.Width * 0.45f, r.Y + r.Height * 0.44f, r.Width * 0.27f, Color.White);
            if (size >= 24)
            {
                DrawStar(g, r.X + r.Width * 0.74f, r.Y + r.Height * 0.26f, r.Width * 0.10f, Color.FromArgb(235, 255, 255, 255));
                DrawStar(g, r.X + r.Width * 0.25f, r.Y + r.Height * 0.76f, r.Width * 0.075f, Color.FromArgb(215, 255, 255, 255));
            }
            using (GraphicsPath p = Round(r, rad))
            using (Pen pen = new Pen(Color.FromArgb(70, 255, 255, 255), Math.Max(1f, size * 0.02f)))
            {
                g.DrawPath(pen, p);
            }
        }
        return bmp;
    }

    static int Main(string[] args)
    {
        string outIco = args.Length > 0 ? args[0] : "icon.ico";
        string outPng = args.Length > 1 ? args[1] : "";
        int[] sizes = new int[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        List<byte[]> pngs = new List<byte[]>();
        foreach (int s in sizes)
        {
            using (Bitmap bmp = Render(s))
            {
                if (s == 256 && outPng.Length > 0) bmp.Save(outPng, ImageFormat.Png);
                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    pngs.Add(ms.ToArray());
                }
            }
        }
        string dir = Path.GetDirectoryName(Path.GetFullPath(outIco));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using (FileStream fs = File.Create(outIco))
        using (BinaryWriter bw = new BinaryWriter(fs))
        {
            bw.Write((short)0);
            bw.Write((short)1);
            bw.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                bw.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                bw.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                bw.Write((byte)0);
                bw.Write((byte)0);
                bw.Write((short)1);
                bw.Write((short)32);
                bw.Write(pngs[i].Length);
                bw.Write(offset);
                offset += pngs[i].Length;
            }
            foreach (byte[] p in pngs) bw.Write(p);
        }
        Console.WriteLine("ICO written: " + outIco + " (" + new FileInfo(outIco).Length + " bytes)");
        return 0;
    }
}
