using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;
using DesktopUPsetting.Core;

namespace DesktopUPsetting.UI
{
    public class SideNav : Control
    {
        private class NavItem
        {
            public string Key;
            public string Label;
        }

        private readonly List<NavItem> _items = new List<NavItem>();
        private string _selected = "all";
        private int _hover = -1;
        public event EventHandler SelectedChanged;
        public int RowHeight = 46;

        public SideNav()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Sidebar;
            Font = Theme.FontBase;
        }

        public void AddItem(string key, string label)
        {
            NavItem it = new NavItem();
            it.Key = key;
            it.Label = label;
            _items.Add(it);
        }

        public string SelectedKey { get { return _selected; } }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new SideNavAccessibleObject(this);
        }

        public int ItemCount { get { return _items.Count; } }
        public string ItemLabel(int i) { return _items[i].Label; }
        public bool IsSelectedIndex(int i) { return _items[i].Key == _selected; }
        public Rectangle ItemBoundsForAccessibility(int i) { return this.RectangleToScreen(ItemRect(i)); }

        public void SelectByIndex(int i)
        {
            if (i < 0 || i >= _items.Count) return;
            if (_selected != _items[i].Key)
            {
                _selected = _items[i].Key;
                Invalidate();
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            }
        }

        public void SetSelected(string key)
        {
            if (_selected != key)
            {
                _selected = key;
                Invalidate();
            }
        }

        private Rectangle ItemRect(int i)
        {
            return new Rectangle(Theme.S(12), Theme.S(14) + i * Theme.S(RowHeight), Width - Theme.S(24), Theme.S(RowHeight) - Theme.S(4));
        }

        private int HitIndex(Point p)
        {
            for (int i = 0; i < _items.Count; i++) if (ItemRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitIndex(e.Location);
            if (h != _hover)
            {
                _hover = h;
                Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int h = HitIndex(e.Location);
            if (h >= 0 && e.Button == MouseButtons.Left)
            {
                if (_selected != _items[h].Key)
                {
                    _selected = _items[h].Key;
                    Invalidate();
                    if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Sidebar);
            for (int i = 0; i < _items.Count; i++)
            {
                Rectangle r = ItemRect(i);
                bool sel = _items[i].Key == _selected;
                bool hov = i == _hover;
                if (sel)
                {
                    Theme.FillRoundGradient(g, r, Theme.SF(10), Color.FromArgb(0x42, 0x36, 0x78), Color.FromArgb(0x23, 0x3C, 0x56), 0f);
                    Theme.DrawRound(g, r, Theme.SF(10), Theme.Alpha(Theme.Accent, 100), 1f);
                    using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, r.X, r.Y + Theme.S(11), Theme.S(3), r.Height - Theme.S(22));
                }
                else if (hov)
                {
                    Theme.FillRound(g, r, Theme.SF(10), Theme.CardHover);
                }
                Color c = sel ? Theme.Text : (hov ? Theme.Text : Theme.Sub);
                RectangleF ir = new RectangleF(r.X + Theme.S(16), r.Y + (r.Height - Theme.S(20)) / 2f, Theme.S(20), Theme.S(20));
                DrawIcon(g, i, ir, sel ? Theme.Accent : c);
                Rectangle tr = new Rectangle(r.X + Theme.S(48), r.Y, r.Width - Theme.S(52), r.Height);
                Theme.DrawText(g, _items[i].Label, sel ? Theme.FontBold : Theme.FontBase, tr, c, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
            // footer
            int fy = Height - Theme.S(58);
            if (fy > Theme.S(60))
            {
                using (Pen pen = new Pen(Theme.Alpha(Theme.Border, 150))) g.DrawLine(pen, Theme.S(18), fy - Theme.S(10), Width - Theme.S(18), fy - Theme.S(10));
                Theme.DrawText(g, "v" + AppInfo.Version + "  ·  " + AppInfo.AuthorShort, Theme.FontSmall, new Rectangle(Theme.S(18), fy, Width - Theme.S(36), Theme.S(20)), Theme.Sub, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                Theme.DrawText(g, AppInfo.License + "  ·  Copyright © 2026", Theme.FontTiny, new Rectangle(Theme.S(18), fy + Theme.S(22), Width - Theme.S(36), Theme.S(18)), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }

        private void DrawIcon(Graphics g, int idx, RectangleF r, Color c)
        {
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            float w = r.Width, h = r.Height;
            using (Pen pen = new Pen(c, Math.Max(1.6f, Theme.SF(1.6f))))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                switch (idx)
                {
                    case 0:
                        IconFactory.DrawStar(g, cx, cy, w * 0.48f, c);
                        break;
                    case 1:
                        g.DrawEllipse(pen, r.X + w * 0.02f, cy - h * 0.28f, w * 0.96f, h * 0.56f);
                        using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, cx - w * 0.14f, cy - w * 0.14f, w * 0.28f, w * 0.28f);
                        g.DrawLine(pen, r.X + w * 0.08f, r.Y + h * 0.88f, r.X + w * 0.92f, r.Y + h * 0.12f);
                        break;
                    case 2:
                        g.DrawEllipse(pen, r.X + w * 0.06f, r.Y + h * 0.06f, w * 0.88f, h * 0.88f);
                        g.DrawLine(pen, r.X + w * 0.24f, cy, r.X + w * 0.76f, cy);
                        break;
                    case 3:
                        g.DrawEllipse(pen, r.X + w * 0.06f, r.Y + h * 0.06f, w * 0.88f, h * 0.88f);
                        g.DrawLine(pen, cx, cy, cx, cy - h * 0.28f);
                        g.DrawLine(pen, cx, cy, cx + w * 0.24f, cy + h * 0.12f);
                        break;
                    case 4:
                        using (GraphicsPath p = Theme.Round(new RectangleF(r.X + w * 0.18f, r.Y + h * 0.04f, w * 0.64f, h * 0.92f), w * 0.12f)) g.DrawPath(pen, p);
                        g.DrawLine(pen, r.X + w * 0.33f, cy - h * 0.14f, r.X + w * 0.67f, cy - h * 0.14f);
                        g.DrawLine(pen, r.X + w * 0.33f, cy + h * 0.04f, r.X + w * 0.67f, cy + h * 0.04f);
                        g.DrawLine(pen, r.X + w * 0.33f, cy + h * 0.22f, r.X + w * 0.58f, cy + h * 0.22f);
                        break;
                    default:
                        g.DrawEllipse(pen, r.X + w * 0.06f, r.Y + h * 0.06f, w * 0.88f, h * 0.88f);
                        using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, cx - w * 0.08f, cy - h * 0.30f, w * 0.16f, h * 0.16f);
                        g.DrawLine(pen, cx, cy - h * 0.04f, cx, cy + h * 0.32f);
                        break;
                }
            }
        }
    }

    public class SideNavAccessibleObject : Control.ControlAccessibleObject
    {
        private readonly SideNav _owner;
        public SideNavAccessibleObject(SideNav owner) : base(owner) { _owner = owner; }
        public override AccessibleRole Role { get { return AccessibleRole.Grouping; } }
        public override int GetChildCount() { return _owner.ItemCount; }
        public override AccessibleObject GetChild(int index) { return new SideNavItemAccessibleObject(_owner, index); }
    }

    public class SideNavItemAccessibleObject : AccessibleObject
    {
        private readonly SideNav _owner;
        private readonly int _index;
        public SideNavItemAccessibleObject(SideNav owner, int index) { _owner = owner; _index = index; }
        public override string Name { get { return _owner.ItemLabel(_index); } }
        public override AccessibleRole Role { get { return AccessibleRole.PageTab; } }
        public override string DefaultAction { get { return "切换"; } }
        public override void DoDefaultAction() { _owner.SelectByIndex(_index); }
        public override AccessibleStates State
        {
            get
            {
                AccessibleStates s = AccessibleStates.Focusable | AccessibleStates.Selectable;
                if (_owner.IsSelectedIndex(_index)) s |= AccessibleStates.Selected;
                return s;
            }
        }
        public override Rectangle Bounds { get { return _owner.ItemBoundsForAccessibility(_index); } }
        public override AccessibleObject Parent { get { return _owner.AccessibilityObject; } }
    }

    public class LedgerList : ListView
    {
        private int _rowHeight = 40;
        private ImageList _spacer;

        public LedgerList()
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
            try { typeof(Control).GetProperty("DoubleBuffered", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(this, true, null); }
            catch { }
            DrawColumnHeader += OnDrawHeader;
            DrawItem += OnDrawItem;
            DrawSubItem += OnDrawSubItem;
            RowHeight = _rowHeight;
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

        public void AddRow(LedgerRecord rec)
        {
            string status = rec.CanUndo ? (rec.Undone ? "已撤销" : "可撤销") : "—";
            ListViewItem lvi = new ListViewItem(new string[] { rec.Time, rec.Action, rec.ItemName, rec.KindLabel, rec.Detail, status });
            lvi.Tag = rec;
            lvi.ImageIndex = 0;
            Items.Add(lvi);
        }

        public static Color ActionColor(string action)
        {
            if (action == "添加") return Theme.Ok;
            if (action == "隐藏") return Theme.Hidden;
            if (action == "删除") return Theme.Danger;
            if (action == "禁用") return Theme.Warn;
            if (action == "启用") return Theme.Ok;
            if (action == "编辑") return Theme.Accent2;
            if (action == "恢复隐藏项") return Theme.Accent2;
            if (action == "任务管理器隐藏") return Theme.Accent2;
            if (action == "取消任务管理器隐藏") return Theme.Ok;
            return Theme.Sub;
        }

        private void OnDrawHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush b = new SolidBrush(Theme.HeaderBg)) g.FillRectangle(b, e.Bounds);
            Rectangle tr = new Rectangle(e.Bounds.X + Theme.S(10), e.Bounds.Y, e.Bounds.Width - Theme.S(10), e.Bounds.Height - 2);
            Theme.DrawText(g, e.Header.Text, Theme.FontSmallBold, tr, Theme.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            using (Pen pen = new Pen(Theme.Border)) g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }

        private void OnDrawItem(object sender, DrawListViewItemEventArgs e)
        {
            bool sel = (e.State & ListViewItemStates.Selected) != 0;
            using (SolidBrush b = new SolidBrush(sel ? Theme.RowSel : Theme.Card)) e.Graphics.FillRectangle(b, e.Bounds);
            if (sel) using (SolidBrush b2 = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(b2, e.Bounds.X, e.Bounds.Y + Theme.S(7), Theme.S(3), e.Bounds.Height - Theme.S(14));
            using (Pen pen = new Pen(Theme.Alpha(Theme.Border, 110))) e.Graphics.DrawLine(pen, e.Bounds.Left + Theme.S(6), e.Bounds.Bottom - 1, e.Bounds.Right - Theme.S(6), e.Bounds.Bottom - 1);
        }

        private void OnDrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            if (e.ColumnIndex < 0) return;
            LedgerRecord rec = e.Item.Tag as LedgerRecord;
            if (rec == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle b = e.Bounds;
            switch (e.ColumnIndex)
            {
                case 0:
                    Theme.DrawText(g, rec.Time, Theme.FontSmall, new Rectangle(b.X + Theme.S(10), b.Y, b.Width - Theme.S(12), b.Height), Theme.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    break;
                case 1:
                    StarListView.DrawBadge(g, rec.Action, ActionColor(rec.Action), b.X + Theme.S(8), b.Y, b.Height, true);
                    break;
                case 2:
                    Theme.DrawText(g, rec.ItemName, Theme.FontBold, new Rectangle(b.X + Theme.S(8), b.Y, b.Width - Theme.S(12), b.Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    break;
                case 3:
                    Theme.DrawText(g, rec.KindLabel, Theme.FontSmall, new Rectangle(b.X + Theme.S(8), b.Y, b.Width - Theme.S(12), b.Height), Theme.Accent2, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    break;
                case 4:
                    Theme.DrawText(g, rec.Detail, Theme.FontSmall, new Rectangle(b.X + Theme.S(8), b.Y, b.Width - Theme.S(12), b.Height), Theme.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.PathEllipsis);
                    break;
                default:
                    Color sc = !rec.CanUndo ? Theme.Muted : (rec.Undone ? Theme.Muted : Theme.Ok);
                    Theme.DrawText(g, rec.CanUndo ? (rec.Undone ? "已撤销" : "可撤销") : "—", Theme.FontSmall, new Rectangle(b.X + Theme.S(8), b.Y, b.Width - Theme.S(10), b.Height), sc, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    break;
            }
        }
    }
}
