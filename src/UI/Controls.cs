using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;
using DesktopUPsetting.Core;

namespace DesktopUPsetting.UI
{
    public enum ButtonStyle
    {
        Primary,
        Secondary,
        Danger,
        Ghost
    }

    public class StarButton : Control, IButtonControl
    {
        private bool _hover, _pressed;
        public ButtonStyle Style = ButtonStyle.Secondary;
        public Color HostBack = Theme.Bg;

        public DialogResult DialogResult { get; set; }
        public void NotifyDefault(bool value) { }
        public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new StarButtonAccessibleObject(this);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (DialogResult != DialogResult.None)
            {
                Form f = this.FindForm();
                if (f != null) f.DialogResult = DialogResult;
            }
        }

        public StarButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Font = Theme.FontBold;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Focus(); Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                if (Enabled) OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(HostBack);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float rad = Theme.SF(8);
            Color textColor;
            if (Style == ButtonStyle.Primary)
            {
                Color c1 = _pressed ? Color.FromArgb(0x95, 0x7C, 0xE8) : Theme.Accent;
                Color c2 = _pressed ? Color.FromArgb(0x59, 0xBE, 0xC8) : Theme.Accent2;
                if (_hover && !_pressed) { c1 = Color.FromArgb(0xCB, 0xB8, 0xFF); c2 = Color.FromArgb(0x9A, 0xEE, 0xF1); }
                if (!Enabled) { c1 = Color.FromArgb(0x4A, 0x46, 0x68); c2 = Color.FromArgb(0x45, 0x42, 0x60); }
                using (GraphicsPath p = Theme.Round(r, rad))
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, 0, Width, Height), c1, c2, 0f))
                {
                    g.FillPath(b, p);
                }
                textColor = Enabled ? Theme.OnAccent : Theme.Muted;
            }
            else if (Style == ButtonStyle.Danger)
            {
                Color fill = _pressed ? Theme.Alpha(Theme.Danger, 70) : (_hover ? Theme.Alpha(Theme.Danger, 48) : Theme.Alpha(Theme.Danger, 20));
                Theme.FillRound(g, r, rad, Enabled ? fill : Theme.Alpha(Theme.Danger, 10));
                Theme.DrawRound(g, r, rad, Enabled ? Theme.Alpha(Theme.Danger, _hover ? 210 : 130) : Theme.Alpha(Theme.Danger, 60), 1f);
                textColor = Enabled ? Theme.Danger : Theme.Alpha(Theme.Danger, 90);
            }
            else if (Style == ButtonStyle.Ghost)
            {
                if (_hover && Enabled) Theme.FillRound(g, r, rad, Theme.CardHover);
                if (_pressed && Enabled) Theme.FillRound(g, r, rad, Theme.RowSel);
                textColor = Enabled ? Theme.Sub : Theme.Muted;
            }
            else
            {
                Color fill = _pressed ? Theme.RowSel : (_hover ? Theme.CardHover : Color.FromArgb(0x25, 0x21, 0x48));
                Theme.FillRound(g, r, rad, Enabled ? fill : Color.FromArgb(0x1F, 0x1C, 0x36));
                Theme.DrawRound(g, r, rad, Enabled ? (_hover ? Theme.Accent : Theme.Border) : Theme.Alpha(Theme.Border, 110), 1f);
                textColor = Enabled ? Theme.Text : Theme.Muted;
            }
            if (Focused && Enabled) Theme.DrawRound(g, new RectangleF(2.5f, 2.5f, Width - 5f, Height - 5f), Math.Max(1f, rad - 2f), Theme.Alpha(Theme.Accent2, 150), 1f);
            Rectangle tr = new Rectangle(0, 0, Width, Height);
            Theme.DrawText(g, Text, Font, tr, textColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    public class StarButtonAccessibleObject : Control.ControlAccessibleObject
    {
        private readonly StarButton _owner;
        public StarButtonAccessibleObject(StarButton owner) : base(owner) { _owner = owner; }
        public override AccessibleRole Role { get { return AccessibleRole.PushButton; } }
        public override string DefaultAction { get { return "点击"; } }
        public override void DoDefaultAction() { if (_owner.Enabled) _owner.PerformClick(); }
    }

    public class StarToggleAccessibleObject : Control.ControlAccessibleObject
    {
        private readonly StarToggle _owner;
        public StarToggleAccessibleObject(StarToggle owner) : base(owner) { _owner = owner; }
        public override AccessibleRole Role { get { return AccessibleRole.CheckButton; } }
        public override string DefaultAction { get { return "切换"; } }
        public override void DoDefaultAction() { if (_owner.Enabled) _owner.Checked = !_owner.Checked; }
        public override AccessibleStates State
        {
            get
            {
                AccessibleStates s = base.State;
                if (_owner.Checked) s |= AccessibleStates.Checked;
                return s;
            }
        }
    }

    public class StarToggle : Control
    {
        private bool _checked;
        public event EventHandler CheckedChanged;
        public Color KnobColor = Color.White;

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new StarToggleAccessibleObject(this);
        }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        public StarToggle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.FontBase;
            Height = Theme.S(26);
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            AutoWidth();
        }

        private void AutoWidth()
        {
            if (Theme.FontBase == null) return;
            int tw = TextRenderer.MeasureText(Text ?? "", Font).Width;
            Width = Theme.S(44) + tw + Theme.S(8);
        }

        protected override void OnCreateControl()
        {
            base.OnCreateControl();
            if (Width <= 1) AutoWidth();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location))
            {
                Focus();
                Checked = !Checked;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                Checked = !Checked;
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            float h = Theme.SF(20);
            float w = Theme.SF(38);
            float x = 0.5f;
            float y = (Height - h) / 2f;
            RectangleF track = new RectangleF(x, y, w, h);
            Color trackColor = _checked ? Theme.Accent : Color.FromArgb(0x3C, 0x37, 0x63);
            if (!Enabled) trackColor = Theme.Alpha(trackColor, 90);
            Theme.FillRound(g, track, h / 2f, trackColor);
            float kd = h - Theme.SF(4);
            float kx = _checked ? x + w - kd - Theme.SF(2) : x + Theme.SF(2);
            using (SolidBrush kb = new SolidBrush(_checked ? Theme.OnAccent : Color.FromArgb(0xD8, 0xD4, 0xEE))) g.FillEllipse(kb, kx, y + Theme.SF(2), kd, kd);
            if (Focused) Theme.DrawRound(g, new RectangleF(0f, 0f, w + 1, Height - 1), h / 2f, Theme.Alpha(Theme.Accent2, 150), 1f);
            Rectangle tr = new Rectangle((int)w + Theme.S(8), 0, Width - (int)w - Theme.S(8), Height);
            Theme.DrawText(g, Text, Font, tr, Enabled ? ForeColor : Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Owner-drawn dark list view with starlight badges.</summary>
    public class StarListView : ListView
    {
        private int _rowHeight = 44;
        private ImageList _spacer;

        public StarListView()
        {
            OwnerDraw = true;
            View = View.Details;
            FullRowSelect = true;
            HideSelection = false;
            MultiSelect = false;
            BorderStyle = BorderStyle.None;
            HeaderStyle = ColumnHeaderStyle.Nonclickable;
            BackColor = Theme.Card;
            ForeColor = Theme.Text;
            Font = Theme.FontBase;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            try
            {
                typeof(Control).GetProperty("DoubleBuffered", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(this, true, null);
            }
            catch { }
            DrawColumnHeader += OnDrawColumnHeader;
            DrawItem += OnDrawItem;
            DrawSubItem += OnDrawSubItem;
        }

        public int RowHeight
        {
            get { return _rowHeight; }
            set
            {
                _rowHeight = Math.Max(24, value);
                if (_spacer != null) { SmallImageList = null; _spacer.Dispose(); }
                _spacer = new ImageList();
                _spacer.ImageSize = new Size(1, _rowHeight);
                _spacer.ColorDepth = ColorDepth.Depth32Bit;
                _spacer.Images.Add(new Bitmap(1, _rowHeight));
                SmallImageList = _spacer;
            }
        }

        public void AddRow(StartupItem item, string[] subItems)
        {
            ListViewItem lvi = new ListViewItem(subItems);
            lvi.Tag = item;
            lvi.ImageIndex = 0;
            lvi.UseItemStyleForSubItems = false;
            Items.Add(lvi);
        }

        private void OnDrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush b = new SolidBrush(Theme.HeaderBg)) g.FillRectangle(b, e.Bounds);
            Rectangle tr = new Rectangle(e.Bounds.X + Theme.S(10), e.Bounds.Y, e.Bounds.Width - Theme.S(10), e.Bounds.Height - 2);
            Theme.DrawText(g, e.Header.Text, Theme.FontSmallBold, tr, Theme.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            using (Pen pen = new Pen(Theme.Border)) g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }

        private void OnDrawItem(object sender, DrawListViewItemEventArgs e)
        {
            Graphics g = e.Graphics;
            bool sel = (e.State & ListViewItemStates.Selected) != 0;
            Color bg = sel ? Theme.RowSel : Theme.Card;
            using (SolidBrush b = new SolidBrush(bg)) g.FillRectangle(b, e.Bounds);
            if (sel)
            {
                using (SolidBrush b2 = new SolidBrush(Theme.Accent)) g.FillRectangle(b2, e.Bounds.X, e.Bounds.Y + Theme.S(8), Theme.S(3), e.Bounds.Height - Theme.S(16));
            }
            using (Pen pen = new Pen(Theme.Alpha(Theme.Border, 110))) g.DrawLine(pen, e.Bounds.Left + Theme.S(6), e.Bounds.Bottom - 1, e.Bounds.Right - Theme.S(6), e.Bounds.Bottom - 1);
        }

        public static Color StateColor(StartupItem it)
        {
            if (it.Hidden) return Theme.Hidden;
            if (it.TaskManagerHidden) return Theme.Accent2;
            return it.Enabled ? Theme.Ok : Theme.Warn;
        }

        public static void DrawBadge(Graphics g, string text, Color color, float x, float y, float rowHeight, bool alignCenter)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Size sz = TextRenderer.MeasureText(g, text, Theme.FontPill, new Size(400, 40), TextFormatFlags.NoPrefix);
            float w = sz.Width + Theme.SF(16);
            float h = Theme.SF(22);
            float by = y + (rowHeight - h) / 2f;
            RectangleF pill = new RectangleF(x, by, w, h);
            Theme.FillRound(g, pill, h / 2f, Theme.Alpha(color, 34));
            Theme.DrawRound(g, pill, h / 2f, Theme.Alpha(color, 110), 1f);
            Rectangle tr = new Rectangle((int)x, (int)by, (int)Math.Ceiling(w), (int)Math.Ceiling(h));
            Theme.DrawText(g, text, Theme.FontPill, tr, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        private void OnDrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            if (e.ColumnIndex < 0) return;
            StartupItem it = e.Item.Tag as StartupItem;
            if (it == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle b = e.Bounds;
            if (e.ColumnIndex == 0)
            {
                int iconSize = Theme.S(22);
                Rectangle ir = new Rectangle(b.X + Theme.S(10), b.Y + (b.Height - iconSize) / 2, iconSize, iconSize);
                Bitmap bmp = IconFactory.GetBitmap(it.Executable);
                if (bmp != null) g.DrawImage(bmp, ir);
                else IconFactory.DrawFallbackTile(g, ir, it.Name);
                Rectangle tr = new Rectangle(ir.Right + Theme.S(10), b.Y, b.Right - ir.Right - Theme.S(14), b.Height);
                Theme.DrawText(g, it.Name, Theme.FontBold, tr, Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
            else if (e.ColumnIndex == 1)
            {
                DrawBadge(g, it.StateLabel, StateColor(it), b.X + Theme.S(8), b.Y, b.Height, false);
            }
            else if (e.ColumnIndex == 2)
            {
                Rectangle tr = new Rectangle(b.X + Theme.S(8), b.Y, b.Width - Theme.S(12), b.Height);
                Theme.DrawText(g, it.KindShortLabel, Theme.FontBase, tr, Theme.Accent2, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
            else if (e.ColumnIndex == 3)
            {
                string loc = it.Location ?? "";
                Rectangle tr = new Rectangle(b.X + Theme.S(8), b.Y, b.Width - Theme.S(12), b.Height);
                Theme.DrawText(g, loc, Theme.FontSmall, tr, Theme.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.PathEllipsis);
            }
            else
            {
                string cmd = string.IsNullOrEmpty(it.CommandLine) ? "\u2014" : it.CommandLine;
                Rectangle tr = new Rectangle(b.X + Theme.S(8), b.Y, b.Width - Theme.S(10), b.Height);
                Theme.DrawText(g, cmd, Theme.FontSmall, tr, Theme.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.PathEllipsis);
            }
        }
    }
}
