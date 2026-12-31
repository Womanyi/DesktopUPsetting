using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace DesktopUPsetting.UI
{
    public static class Theme
    {
        public static float Scale = 1f;

        public static int S(float v) { return (int)Math.Round(v * Scale); }
        public static float SF(float v) { return v * Scale; }

        public static readonly Color Bg = Color.FromArgb(0x15, 0x12, 0x2B);
        public static readonly Color Bg2 = Color.FromArgb(0x1B, 0x17, 0x36);
        public static readonly Color Sidebar = Color.FromArgb(0x10, 0x0D, 0x22);
        public static readonly Color Card = Color.FromArgb(0x1D, 0x19, 0x38);
        public static readonly Color CardHover = Color.FromArgb(0x24, 0x20, 0x44);
        public static readonly Color HeaderBg = Color.FromArgb(0x18, 0x15, 0x31);
        public static readonly Color Border = Color.FromArgb(0x30, 0x2A, 0x58);
        public static readonly Color Input = Color.FromArgb(0x14, 0x11, 0x2A);
        public static readonly Color Text = Color.FromArgb(0xF3, 0xF0, 0xFF);
        public static readonly Color Sub = Color.FromArgb(0xA9, 0xA3, 0xCC);
        public static readonly Color Muted = Color.FromArgb(0x7A, 0x74, 0xA2);
        public static readonly Color Accent = Color.FromArgb(0xBD, 0xA4, 0xFF);
        public static readonly Color Accent2 = Color.FromArgb(0x7E, 0xE4, 0xE8);
        public static readonly Color OnAccent = Color.FromArgb(0x18, 0x12, 0x30);
        public static readonly Color Ok = Color.FromArgb(0x7B, 0xE6, 0xB8);
        public static readonly Color Warn = Color.FromArgb(0xFF, 0xD2, 0x7A);
        public static readonly Color Danger = Color.FromArgb(0xFF, 0x82, 0xA2);
        public static readonly Color Hidden = Color.FromArgb(0xCB, 0xB8, 0xFF);
        public static readonly Color RowSel = Color.FromArgb(0x2E, 0x28, 0x59);

        public static Font FontBase, FontBold, FontSmall, FontSmallBold, FontTitle, FontSubtitle, FontBig, FontMono, FontPill, FontHero, FontDialogTitle, FontTiny;

        private static string PickFamily(string[] candidates, string fallback)
        {
            try
            {
                using (InstalledFontCollection col = new InstalledFontCollection())
                {
                    foreach (string c in candidates)
                    {
                        foreach (FontFamily f in col.Families)
                        {
                            if (string.Equals(f.Name, c, StringComparison.OrdinalIgnoreCase)) return c;
                        }
                    }
                }
            }
            catch { }
            return fallback;
        }

        public static void Init(float scale)
        {
            Scale = scale;
            string fam = PickFamily(new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei" }, "Microsoft YaHei");
            string mono = PickFamily(new string[] { "Cascadia Mono", "Consolas", "Courier New" }, "Consolas");
            // Pixel-unit fonts: sizes are multiplied by our own layout scale instead of the system DPI,
            // so the interface stays intact on very small screens with huge DPI settings.
            FontBase = new Font(fam, 13f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            FontBold = new Font(fam, 13f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            FontSmall = new Font(fam, 11.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            FontSmallBold = new Font(fam, 11.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            FontTiny = new Font(fam, 10f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            FontTitle = new Font(fam, 20f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            FontSubtitle = new Font(fam, 12f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            FontBig = new Font(fam, 16f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            FontDialogTitle = new Font(fam, 17.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            FontMono = new Font(mono, 11.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            FontPill = new Font(fam, 10.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            FontHero = new Font(fam, 27f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        public static Color Alpha(Color c, int a)
        {
            if (a < 0) a = 0;
            if (a > 255) a = 255;
            return Color.FromArgb(a, c.R, c.G, c.B);
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            if (radius <= 0.1f)
            {
                p.AddRectangle(r);
                return p;
            }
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

        public static void FillRound(Graphics g, RectangleF r, float radius, Color c)
        {
            using (GraphicsPath p = Round(r, radius))
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void DrawRound(Graphics g, RectangleF r, float radius, Color c, float width)
        {
            using (GraphicsPath p = Round(r, radius))
            using (Pen pen = new Pen(c, width)) g.DrawPath(pen, p);
        }

        public static void FillRoundGradient(Graphics g, RectangleF r, float radius, Color c1, Color c2, float angle)
        {
            using (GraphicsPath p = Round(r, radius))
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), c1, c2, angle))
            {
                b.WrapMode = WrapMode.TileFlipXY;
                g.FillPath(b, p);
            }
        }

        public static void DrawText(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, s ?? "", f, r, c, flags | TextFormatFlags.NoPrefix);
        }

        public static string Ellipsis(Graphics g, string s, Font f, int maxWidth)
        {
            try
            {
                return TextRenderer.MeasureText(g, s ?? "", f, new Size(maxWidth, 10000), TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis).Width <= maxWidth ? (s ?? "") : (s ?? "");
            }
            catch { return s ?? ""; }
        }
    }

    public static class IconFactory
    {
        private static readonly Dictionary<string, Bitmap> Cache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

        public static Bitmap GetBitmap(string exePath)
        {
            if (string.IsNullOrEmpty(exePath)) return null;
            lock (Cache)
            {
                if (Cache.ContainsKey(exePath)) return Cache[exePath];
            }
            Bitmap bmp = null;
            try
            {
                if (File.Exists(exePath))
                {
                    using (Icon ic = Icon.ExtractAssociatedIcon(exePath))
                    {
                        if (ic != null)
                        {
                            using (Bitmap src = ic.ToBitmap())
                            {
                                int size = Theme.S(22);
                                if (size < 16) size = 16;
                                bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                                using (Graphics g = Graphics.FromImage(bmp))
                                {
                                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                    g.SmoothingMode = SmoothingMode.AntiAlias;
                                    g.DrawImage(src, new Rectangle(0, 0, size, size));
                                }
                            }
                        }
                    }
                }
            }
            catch { bmp = null; }
            lock (Cache) Cache[exePath] = bmp;
            return bmp;
        }

        public static void Clear()
        {
            lock (Cache) { Cache.Clear(); }
        }

        public static void DrawFallbackTile(Graphics g, RectangleF r, string name)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.FillRoundGradient(g, r, r.Width * 0.26f, Theme.Alpha(Theme.Accent, 220), Theme.Alpha(Theme.Accent2, 200), 45f);
            string ch = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
            using (Font f = new Font("Microsoft YaHei UI", Math.Max(8f * Theme.Scale, r.Height * 0.42f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (SolidBrush b = new SolidBrush(Theme.OnAccent))
            {
                g.DrawString(ch, f, b, new RectangleF(r.X, r.Y, r.Width, r.Height), sf);
            }
        }

        public static void DrawStar(Graphics g, float cx, float cy, float r, Color color)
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

        /// <summary>Vector brand mark: rounded gradient tile + four-point star + orbit ripple.</summary>
        public static void DrawLogo(Graphics g, RectangleF r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float rad = r.Width * 0.28f;
            Theme.FillRoundGradient(g, r, rad, Color.FromArgb(0x9B, 0x7C, 0xFF), Color.FromArgb(0x4E, 0xC9, 0xE6), 45f);
            // inner glow
            using (GraphicsPath clip = Theme.Round(r, rad))
            {
                GraphicsState st = g.Save();
                g.SetClip(clip);
                using (GraphicsPath glow = new GraphicsPath())
                {
                    glow.AddEllipse(r.X + r.Width * 0.25f, r.Y - r.Height * 0.25f, r.Width * 0.95f, r.Height * 0.95f);
                    using (PathGradientBrush pb = new PathGradientBrush(glow))
                    {
                        pb.CenterColor = Color.FromArgb(110, 255, 255, 255);
                        pb.SurroundColors = new Color[] { Color.FromArgb(0, 255, 255, 255) };
                        g.FillPath(pb, glow);
                    }
                }
                // orbit ripple
                using (Pen pen = new Pen(Color.FromArgb(120, 255, 255, 255), Math.Max(1f, r.Width * 0.045f)))
                {
                    g.DrawArc(pen, r.X + r.Width * 0.10f, r.Y + r.Height * 0.52f, r.Width * 1.25f, r.Height * 0.52f, 190, 150);
                }
                g.Restore(st);
            }
            // main star
            DrawStar(g, r.X + r.Width * 0.46f, r.Y + r.Height * 0.44f, r.Width * 0.26f, Color.White);
            // small twinkle
            DrawStar(g, r.X + r.Width * 0.74f, r.Y + r.Height * 0.28f, r.Width * 0.09f, Color.FromArgb(230, 255, 255, 255));
            DrawStar(g, r.X + r.Width * 0.26f, r.Y + r.Height * 0.74f, r.Width * 0.07f, Color.FromArgb(210, 255, 255, 255));
        }
    }
}
