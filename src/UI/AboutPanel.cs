using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using DesktopUPsetting.Core;

namespace DesktopUPsetting.UI
{
    public class AboutPanel : Control
    {
        public event Action<string> Action;
        private readonly List<KeyValuePair<Rectangle, string>> _hits = new List<KeyValuePair<Rectangle, string>>();
        private string _hoverKey = "";

        public AboutPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            Font = Theme.FontBase;
            Cursor = Cursors.Default;
        }

        private static readonly string[] Keys = new string[] { "agreement", "disclaimer", "changelog", "github" };
        private static readonly string[] Labels = new string[] { "用户协议", "免责声明", "更新日志", "GitHub 仓库" };

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.Bg);
            _hits.Clear();

            int cardW = Math.Min(Theme.S(840), Width - Theme.S(60));
            int cardH = Math.Min(Height - Theme.S(24), Theme.S(620));
            if (cardW < Theme.S(200) || cardH < Theme.S(200)) return;
            float cx = Width / 2f;
            float left = (Width - cardW) / 2f;
            float top = (Height - cardH) / 2f;
            RectangleF card = new RectangleF(left + 0.5f, top + 0.5f, cardW - 1f, cardH - 1f);
            Theme.FillRound(g, card, Theme.SF(14), Theme.Card);
            Theme.DrawRound(g, card, Theme.SF(14), Theme.Border, 1f);

            // decorative glows
            GraphicsState st = g.Save();
            using (GraphicsPath clip = Theme.Round(card, Theme.SF(14)))
            {
                g.SetClip(clip);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(26, Theme.Accent))) g.FillEllipse(b, left + cardW / 2f - Theme.S(160), top - Theme.S(90), Theme.S(320), Theme.S(190));
                using (SolidBrush b = new SolidBrush(Color.FromArgb(18, Theme.Accent2))) g.FillEllipse(b, left + cardW / 2f - Theme.S(40), top - Theme.S(120), Theme.S(280), Theme.S(190));
            }
            g.Restore(st);

            float y = top + Theme.S(30);
            int logoSize = Theme.S(78);
            IconFactory.DrawLogo(g, new RectangleF(cx - logoSize / 2f, y, logoSize, logoSize));
            y += logoSize + Theme.S(14);

            Size titleSize = TextRenderer.MeasureText(g, "DesktopUPsetting", Theme.FontHero, new Size(cardW, 100), TextFormatFlags.NoPrefix);
            Theme.DrawText(g, "DesktopUPsetting", Theme.FontHero, new Rectangle((int)left, (int)y, cardW, titleSize.Height + 2), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
            y += titleSize.Height + Theme.S(2);
            Theme.DrawText(g, "星启 · 开机自启动管家", Theme.FontBig, new Rectangle((int)left, (int)y, cardW, Theme.S(26)), Theme.Accent2, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
            y += Theme.S(28);
            Theme.DrawText(g, "版本 " + AppInfo.Version + "  ·  " + AppInfo.License + " 开源许可", Theme.FontSmall, new Rectangle((int)left, (int)y, cardW, Theme.S(20)), Theme.Sub, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
            y += Theme.S(28);

            using (Pen pen = new Pen(Theme.Alpha(Theme.Border, 170))) g.DrawLine(pen, left + Theme.S(46), y, left + cardW - Theme.S(46), y);
            y += Theme.S(16);

            string desc = "一站式管理 Windows 开机自启动项：浏览 · 添加 · 编辑 · 隐藏与恢复 · 禁用与启用 · 删除 · 撤销。支持注册表 Run（含 32 位视图）、启动文件夹、计划任务与 Windows 服务；所有操作仅在本机生效，修改前自动备份。";
            int tw = Math.Min(cardW - Theme.S(100), Theme.S(640));
            Size ds = TextRenderer.MeasureText(g, desc, Theme.FontBase, new Size(tw, 1000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            Theme.DrawText(g, desc, Theme.FontBase, new Rectangle((int)(cx - tw / 2f), (int)y, tw, ds.Height + Theme.S(6)), Theme.Sub, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
            y += ds.Height + Theme.S(18);

            string[] info = new string[]
            {
                "作者：ManYi（LuLu）",
                "邮箱：womanyi2023@outlook.com",
                "仓库：" + AppInfo.GitHubUrl,
                "数据：%ProgramData%\\DesktopUPsetting\\"
            };
            int iw = Theme.S(470);
            int ix = (int)(cx - iw / 2f);
            foreach (string line in info)
            {
                Theme.DrawText(g, line, Theme.FontSmall, new Rectangle(ix, (int)y, iw, Theme.S(22)), Theme.Sub, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                y += Theme.S(23);
            }
            y += Theme.S(8);
            Theme.DrawText(g, "界面与代码为原创实现，功能思路参考开源社区与 LuLu 自启动管理器；感谢所有开源贡献者。", Theme.FontTiny, new Rectangle((int)left + Theme.S(30), (int)y, cardW - Theme.S(60), Theme.S(20)), Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
            y += Theme.S(30);

            // buttons
            int bw = Theme.S(118), bh = Theme.S(38), gap = Theme.S(10);
            int totalW = bw * 4 + gap * 3;
            int bx = (int)(cx - totalW / 2f);
            for (int i = 0; i < 4; i++)
            {
                Rectangle r = new Rectangle(bx + i * (bw + gap), (int)y, bw, bh);
                bool hov = _hoverKey == Keys[i];
                Color fill = hov ? Theme.RowSel : Color.FromArgb(0x27, 0x22, 0x4C);
                Color border = hov ? Theme.Accent : Theme.Border;
                Theme.FillRound(g, r, Theme.SF(9), fill);
                Theme.DrawRound(g, r, Theme.SF(9), border, 1f);
                Theme.DrawText(g, Labels[i], Theme.FontBold, r, hov ? Theme.Text : Theme.Sub, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                _hits.Add(new KeyValuePair<Rectangle, string>(r, Keys[i]));
            }
            int footY = (int)(top + cardH) - Theme.S(30);
            Theme.DrawText(g, "Copyright © 2026 ManYi (LuLu)  ·  本软件依据 GPL-3.0 许可发布", Theme.FontTiny, new Rectangle((int)left, footY, cardW, Theme.S(18)), Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
        }

        private string HitKey(Point p)
        {
            foreach (KeyValuePair<Rectangle, string> kv in _hits) if (kv.Key.Contains(p)) return kv.Value;
            return "";
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string k = HitKey(e.Location);
            if (k != _hoverKey)
            {
                _hoverKey = k;
                Cursor = k.Length > 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverKey.Length > 0) { _hoverKey = ""; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            string k = HitKey(e.Location);
            if (k.Length > 0 && Action != null) Action(k);
        }
    }
}
