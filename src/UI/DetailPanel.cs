using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using DesktopUPsetting.Core;

namespace DesktopUPsetting.UI
{
    public class DetailPanel : Control
    {
        private StartupItem _item;

        public StartupItem Item
        {
            get { return _item; }
            set { _item = value; Invalidate(); }
        }

        public DetailPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            Font = Theme.FontBase;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Bg);
            RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRound(g, card, Theme.SF(12), Theme.Card);
            Theme.DrawRound(g, card, Theme.SF(12), Theme.Border, 1f);
            int pad = Theme.S(18);
            if (Width < Theme.S(120) || Height < Theme.S(120)) return;

            if (_item == null)
            {
                float cx = Width / 2f, cy = Height / 2f - Theme.S(30);
                using (SolidBrush sb = new SolidBrush(Theme.Alpha(Theme.Accent, 60))) g.FillEllipse(sb, cx - Theme.S(30), cy - Theme.S(30), Theme.S(60), Theme.S(60));
                IconFactory.DrawStar(g, cx, cy, Theme.SF(18), Theme.Alpha(Theme.Accent, 170));
                Rectangle hint = new Rectangle(Theme.S(24), (int)cy + Theme.S(42), Width - Theme.S(48), Theme.S(48));
                Theme.DrawText(g, "从左侧选择一个启动项\r\n查看详细信息", Theme.FontSmall, hint, Theme.Sub, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak);
                return;
            }

            StartupItem it = _item;
            int x = pad;
            int w = Width - pad * 2;
            int y = pad;

            int tile = Theme.S(46);
            IconFactory.DrawFallbackTile(g, new RectangleF(x, y, tile, tile), it.Name);
            int tx = x + tile + Theme.S(12);
            int tw = w - tile - Theme.S(12);
            Size ts = TextRenderer.MeasureText(g, it.Name, Theme.FontBig, new Size(tw, 1000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int titleH = Math.Min(ts.Height, Theme.S(52));
            Theme.DrawText(g, it.Name, Theme.FontBig, new Rectangle(tx, y, tw, titleH), Theme.Text, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            y += Math.Max(tile, titleH) + Theme.S(8);

            int bw1 = TextRenderer.MeasureText(g, it.StateLabel, Theme.FontPill, new Size(400, 40), TextFormatFlags.NoPrefix).Width + Theme.S(16);
            StarListView.DrawBadge(g, it.StateLabel, StarListView.StateColor(it), x, y, Theme.S(22), true);
            int bx = x + bw1 + Theme.S(6);
            if (it.IsSystem)
            {
                int bw2 = TextRenderer.MeasureText(g, "系统组件", Theme.FontPill, new Size(400, 40), TextFormatFlags.NoPrefix).Width + Theme.S(16);
                if (bx + bw2 <= Width - pad) StarListView.DrawBadge(g, "系统组件", Theme.Accent, bx, y, Theme.S(22), true);
            }
            y += Theme.S(22) + Theme.S(12);

            using (Pen pen = new Pen(Theme.Alpha(Theme.Border, 150))) g.DrawLine(pen, x, y, Width - pad, y);
            y += Theme.S(10);
            Theme.DrawText(g, "基本信息", Theme.FontSmallBold, new Rectangle(x, y, w, Theme.S(18)), Theme.Accent2, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            y += Theme.S(24);

            DrawRow(g, ref y, x, w, "类型", it.KindLabel, Theme.Text);
            string state = string.IsNullOrEmpty(it.StateDetail) ? (it.Enabled ? "已启用" : "已禁用") : it.StateDetail;
            DrawRow(g, ref y, x, w, "状态", state, Theme.Text);
            DrawRow(g, ref y, x, w, "位置", string.IsNullOrEmpty(it.Location) ? "—" : it.Location, Theme.Sub);
            DrawRow(g, ref y, x, w, "用户", string.IsNullOrEmpty(it.User) ? "—" : it.User, Theme.Sub);
            if (it.Kind == ItemKind.ScheduledTask && !string.IsNullOrEmpty(it.ScheduleInfo))
                DrawRow(g, ref y, x, w, "触发", it.ScheduleInfo, Theme.Sub);
            if (it.Kind == ItemKind.Service && !string.IsNullOrEmpty(it.ExtraInfo))
                DrawRow(g, ref y, x, w, "服务名", it.ExtraInfo, Theme.Sub);
            DrawRow(g, ref y, x, w, "发布者", string.IsNullOrEmpty(it.Publisher) ? "未知" : it.Publisher, Theme.Text);
            DrawRow(g, ref y, x, w, "版本", string.IsNullOrEmpty(it.ProductVersion) ? "—" : it.ProductVersion, Theme.Sub);
            if (it.SignatureChecked)
                DrawRow(g, ref y, x, w, "签名", it.SignatureValid ? "已签名（含签名证书）" : "未签名", it.SignatureValid ? Theme.Ok : Theme.Warn);
            if (!string.IsNullOrEmpty(it.Executable) || it.Kind != ItemKind.ScheduledTask)
                DrawRow(g, ref y, x, w, "文件", it.FileExists ? "存在" : (string.IsNullOrEmpty(it.Executable) ? "—" : "目标文件不存在或已移动"), it.FileExists ? Theme.Ok : Theme.Warn);
            string desc = it.Description;
            if (string.IsNullOrEmpty(desc) && it.Kind == ItemKind.ScheduledTask && !string.IsNullOrEmpty(it.ExtraInfo)) desc = "任务作者：" + it.ExtraInfo;
            if (!string.IsNullOrEmpty(desc)) DrawRow(g, ref y, x, w, "说明", desc, Theme.Sub);
            if (it.Hidden)
            {
                if (!string.IsNullOrEmpty(it.HiddenAt)) DrawRow(g, ref y, x, w, "隐藏于", it.HiddenAt, Theme.Sub);
                if (!string.IsNullOrEmpty(it.BackupId)) DrawRow(g, ref y, x, w, "备份号", it.BackupId, Theme.Sub);
            }

            // command line block
            int cmdTop = y + Theme.S(4);
            int boxH = Theme.S(70);
            if (cmdTop + boxH <= Height - pad)
            {
                using (Pen pen = new Pen(Theme.Alpha(Theme.Border, 150))) g.DrawLine(pen, x, cmdTop - Theme.S(8), Width - pad, cmdTop - Theme.S(8));
                Theme.DrawText(g, "命令行 / 目标", Theme.FontSmallBold, new Rectangle(x, cmdTop, w, Theme.S(18)), Theme.Accent2, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                int by = cmdTop + Theme.S(24);
                int avail = Height - pad - by;
                int bh = Math.Min(Math.Max(avail, Theme.S(40)), Theme.S(110));
                Theme.FillRound(g, new RectangleF(x, by, w, bh), Theme.SF(8), Theme.Input);
                Theme.DrawRound(g, new RectangleF(x + 0.5f, by + 0.5f, w - 1f, bh - 1f), Theme.SF(8), Theme.Border, 1f);
                string cmd = string.IsNullOrEmpty(it.CommandLine) ? "（无可执行命令行）" : it.CommandLine;
                Rectangle cr = new Rectangle(x + Theme.S(10), by + Theme.S(8), w - Theme.S(20), bh - Theme.S(16));
                Theme.DrawText(g, cmd, Theme.FontMono, cr, Theme.Sub, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
            }
        }

        private void DrawRow(Graphics g, ref int y, int x, int w, string label, string value, Color valueColor)
        {
            int lw = Theme.S(58);
            Size vs = TextRenderer.MeasureText(g, value ?? "", Theme.FontSmall, new Size(w - lw, 2000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int vh = Math.Max(vs.Height, Theme.S(18));
            if (y + vh > Height - Theme.S(6)) return;
            Rectangle lr = new Rectangle(x, y, lw, Theme.S(18));
            Theme.DrawText(g, label, Theme.FontSmall, lr, Theme.Muted, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine);
            Rectangle vr = new Rectangle(x + lw, y, w - lw, vh + 2);
            Theme.DrawText(g, value ?? "", Theme.FontSmall, vr, valueColor, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Top | TextFormatFlags.Left);
            y += vh + Theme.S(7);
        }
    }
}
