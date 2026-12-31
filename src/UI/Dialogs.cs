using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopUPsetting.UI
{
    public static class AppIcon
    {
        private static Icon _icon;
        public static Icon Get()
        {
            if (_icon == null)
            {
                try { _icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
                catch { }
            }
            return _icon;
        }
    }

    public class DarkDialog : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        public static void ApplyDarkTitle(IntPtr handle)
        {
            try { int v = 1; DwmSetWindowAttribute(handle, 20, ref v, 4); } catch { }
            try { int v = 1; DwmSetWindowAttribute(handle, 19, ref v, 4); } catch { }
        }

        protected DarkDialog()
        {
        }

        public DarkDialog(string title, int width, int height)
        {
            this.Text = title;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Theme.Bg;
            this.ForeColor = Theme.Text;
            this.Font = Theme.FontBase;
            this.AutoScaleMode = AutoScaleMode.None;
            this.ClientSize = new Size(Theme.S(width), Theme.S(height));
            this.Icon = AppIcon.Get();
            try { this.KeyPreview = true; } catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyDarkTitle(this.Handle);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && this.CancelButton != null)
            {
                this.DialogResult = DialogResult.Cancel;
            }
            base.OnKeyDown(e);
        }
    }

    public class ConfirmDialog : DarkDialog
    {
        public ConfirmDialog(string title, string message, string okText, bool danger)
            : base(title, 480, 200)
        {
            int W = this.ClientSize.Width;
            Size measured = TextRenderer.MeasureText(message, Theme.FontBase, new Size(W - Theme.S(52), 2000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int textH = Math.Max(measured.Height, Theme.S(40));
            int h = Math.Max(200, Theme.S(112) + textH + Theme.S(10));
            this.ClientSize = new Size(W, h);

            Label lbl = new Label();
            lbl.Text = message;
            lbl.ForeColor = Theme.Text;
            lbl.BackColor = Theme.Bg;
            lbl.Font = Theme.FontBase;
            lbl.AutoSize = false;
            lbl.UseMnemonic = false;
            lbl.Bounds = new Rectangle(Theme.S(26), Theme.S(22), W - Theme.S(52), textH + Theme.S(8));
            this.Controls.Add(lbl);

            int bw = Theme.S(116), bh = Theme.S(38);
            int by = h - bh - Theme.S(22);
            StarButton ok = new StarButton();
            ok.Text = okText;
            ok.Style = danger ? ButtonStyle.Danger : ButtonStyle.Primary;
            ok.HostBack = Theme.Bg;
            ok.Bounds = new Rectangle(W - bw - Theme.S(24), by, bw, bh);
            ok.DialogResult = DialogResult.OK;
            this.Controls.Add(ok);

            StarButton cancel = new StarButton();
            cancel.Text = "取消";
            cancel.Style = ButtonStyle.Secondary;
            cancel.HostBack = Theme.Bg;
            cancel.Bounds = new Rectangle(W - bw * 2 - Theme.S(36), by, bw, bh);
            cancel.DialogResult = DialogResult.Cancel;
            this.Controls.Add(cancel);

            this.AcceptButton = ok;
            this.CancelButton = cancel;
            this.Shown += delegate(object s, EventArgs e) { cancel.Focus(); };
        }
    }

    public class MessageDialog : DarkDialog
    {
        public MessageDialog(string title, string message, string okText)
            : base(title, 480, 190)
        {
            int W = this.ClientSize.Width;
            Size measured = TextRenderer.MeasureText(message, Theme.FontBase, new Size(W - Theme.S(52), 3000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int textH = Math.Max(measured.Height, Theme.S(30));
            int h = Math.Max(180, Theme.S(104) + textH + Theme.S(8));
            this.ClientSize = new Size(W, h);

            Label lbl = new Label();
            lbl.Text = message;
            lbl.ForeColor = Theme.Text;
            lbl.BackColor = Theme.Bg;
            lbl.Font = Theme.FontBase;
            lbl.AutoSize = false;
            lbl.UseMnemonic = false;
            lbl.Bounds = new Rectangle(Theme.S(26), Theme.S(22), W - Theme.S(52), textH + Theme.S(8));
            this.Controls.Add(lbl);

            int bw = Theme.S(116), bh = Theme.S(38);
            int by = h - bh - Theme.S(22);
            StarButton ok = new StarButton();
            ok.Text = okText;
            ok.Style = ButtonStyle.Primary;
            ok.HostBack = Theme.Bg;
            ok.Bounds = new Rectangle(W - bw - Theme.S(24), by, bw, bh);
            ok.DialogResult = DialogResult.OK;
            this.Controls.Add(ok);
            this.AcceptButton = ok;
            this.CancelButton = ok;
        }
    }

    public class AgreementDialog : DarkDialog
    {
        public AgreementDialog(bool requireConsent)
            : base(LegalText.AgreementTitle, 760, 660)
        {
            int W = this.ClientSize.Width;
            int H = this.ClientSize.Height;
            Panel card = new Panel();
            card.BackColor = Theme.Card;
            card.Bounds = new Rectangle(Theme.S(24), Theme.S(22), W - Theme.S(48), H - Theme.S(140));
            card.Paint += delegate(object s, PaintEventArgs pe)
            {
                Theme.DrawRound(pe.Graphics, new RectangleF(0.5f, 0.5f, card.Width - 1.5f, card.Height - 1.5f), Theme.SF(10), Theme.Border, 1f);
            };
            this.Controls.Add(card);

            RichTextBox rtb = new RichTextBox();
            rtb.BackColor = Theme.Card;
            rtb.ForeColor = Theme.Text;
            rtb.Font = Theme.FontBase;
            rtb.BorderStyle = BorderStyle.None;
            rtb.ReadOnly = true;
            rtb.DetectUrls = false;
            rtb.ScrollBars = RichTextBoxScrollBars.Vertical;
            rtb.Text = LegalText.UserAgreement + "\r\n\r\n" + LegalText.Disclaimer;
            rtb.Bounds = new Rectangle(Theme.S(18), Theme.S(16), card.Width - Theme.S(40), card.Height - Theme.S(32));
            rtb.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            rtb.Select(0, 0);
            card.Controls.Add(rtb);

            StarToggle chk = new StarToggle();
            chk.Text = "我已阅读并同意《用户协议》与《免责声明》";
            chk.ForeColor = Theme.Text;
            chk.BackColor = Theme.Bg;
            chk.Location = new Point(Theme.S(26), H - Theme.S(92));
            chk.Visible = requireConsent;
            this.Controls.Add(chk);

            int bw = Theme.S(140), bh = Theme.S(40);
            int by = H - bh - Theme.S(26);
            StarButton accept = new StarButton();
            accept.Text = requireConsent ? "同意并继续" : "关闭";
            accept.Style = ButtonStyle.Primary;
            accept.HostBack = Theme.Bg;
            accept.Bounds = new Rectangle(W - bw - Theme.S(24), by, bw, bh);
            accept.Enabled = !requireConsent;
            accept.Click += delegate(object s, EventArgs e) { this.DialogResult = DialogResult.OK; };
            this.Controls.Add(accept);

            StarButton cancel = new StarButton();
            cancel.Text = requireConsent ? "不同意并退出" : "取消";
            cancel.Style = ButtonStyle.Secondary;
            cancel.HostBack = Theme.Bg;
            cancel.Bounds = new Rectangle(W - bw - Theme.S(24) - bw - Theme.S(12), by, bw, bh);
            cancel.Click += delegate(object s, EventArgs e) { this.DialogResult = DialogResult.Cancel; };
            this.Controls.Add(cancel);

            chk.CheckedChanged += delegate(object s, EventArgs e) { accept.Enabled = chk.Checked; };
            this.CancelButton = cancel;
            this.AcceptButton = accept;
            this.Shown += delegate(object s, EventArgs e)
            {
                if (requireConsent) chk.Focus();
                else accept.Focus();
            };
        }
    }

    public class TextDialog : DarkDialog
    {
        public TextDialog(string title, string text)
            : base(title, 720, 620)
        {
            int W = this.ClientSize.Width;
            int H = this.ClientSize.Height;
            Panel card = new Panel();
            card.BackColor = Theme.Card;
            card.Bounds = new Rectangle(Theme.S(24), Theme.S(22), W - Theme.S(48), H - Theme.S(104));
            card.Paint += delegate(object s, PaintEventArgs pe)
            {
                Theme.DrawRound(pe.Graphics, new RectangleF(0.5f, 0.5f, card.Width - 1.5f, card.Height - 1.5f), Theme.SF(10), Theme.Border, 1f);
            };
            this.Controls.Add(card);

            RichTextBox rtb = new RichTextBox();
            rtb.BackColor = Theme.Card;
            rtb.ForeColor = Theme.Text;
            rtb.Font = Theme.FontBase;
            rtb.BorderStyle = BorderStyle.None;
            rtb.ReadOnly = true;
            rtb.DetectUrls = false;
            rtb.ScrollBars = RichTextBoxScrollBars.Vertical;
            rtb.Text = text ?? "";
            rtb.Bounds = new Rectangle(Theme.S(18), Theme.S(16), card.Width - Theme.S(40), card.Height - Theme.S(32));
            rtb.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            rtb.Select(0, 0);
            card.Controls.Add(rtb);

            int bw = Theme.S(116), bh = Theme.S(38);
            StarButton ok = new StarButton();
            ok.Text = "关闭";
            ok.Style = ButtonStyle.Primary;
            ok.HostBack = Theme.Bg;
            ok.Bounds = new Rectangle(W - bw - Theme.S(24), H - bh - Theme.S(22), bw, bh);
            ok.Click += delegate(object s, EventArgs e) { this.DialogResult = DialogResult.OK; };
            this.Controls.Add(ok);
            this.CancelButton = ok;
        }
    }
}
