using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using DesktopUPsetting.Core;

namespace DesktopUPsetting.UI
{
    public class MainForm : Form
    {
        private readonly AppSettings _settings;
        private List<StartupItem> _allItems = new List<StartupItem>();
        private List<StartupItem> _hiddenItems = new List<StartupItem>();
        private List<StartupItem> _visible = new List<StartupItem>();
        private List<LedgerRecord> _ledger = new List<LedgerRecord>();
        private string _view = "all";
        private string _search = "";
        private StartupItem _selected;
        private bool _populating;

        private Panel _root, _header, _sidebar, _content, _toolbar, _filter, _status, _body;
        private SideNav _nav;
        private Panel _searchBox;
        private TextBox _txtSearch;
        private Label _searchPlaceholder;
        private StarButton _btnAdd, _btnHide, _btnTmHide, _btnRestore, _btnDisable, _btnEnable, _btnEdit, _btnDelete, _btnUndo, _btnData, _btnRefresh;
        private StarToggle _tglTouch, _tglAllTasks, _tglServices;
        private Label _lblCount;
        private Panel _itemsPanel, _listCard, _ledgerPanel, _ledgerCard, _logsPanel, _logCard;
        private StarListView _list;
        private DetailPanel _detail;
        private Label _emptyLabel;
        private LedgerList _ledgerList;
        private TextBox _txtLog;
        private AboutPanel _aboutPanel;

        private string _statusText = "";
        private Color _statusColor = Theme.Sub;
        private System.Windows.Forms.Timer _toastTimer;
        private bool _toastActive;

        public MainForm(AppSettings settings)
        {
            _settings = settings ?? new AppSettings();
            this.Text = "DesktopUPsetting · 星启 — 开机自启动管家";
            this.BackColor = Theme.Bg;
            this.ForeColor = Theme.Text;
            this.Font = Theme.FontBase;
            this.AutoScaleMode = AutoScaleMode.None;
            this.DoubleBuffered = true;
            this.Icon = AppIcon.Get();
            this.KeyPreview = true;
            this.StartPosition = FormStartPosition.CenterScreen;

            int w = _settings.WindowW > 0 ? _settings.WindowW : 1360;
            int h = _settings.WindowH > 0 ? _settings.WindowH : 840;
            w = Math.Max(Theme.S(1160), w);
            h = Math.Max(Theme.S(700), h);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (w > wa.Width - 24) w = Math.Max(Theme.S(960), wa.Width - 24);
            if (h > wa.Height - 24) h = Math.Max(Theme.S(620), wa.Height - 24);
            this.ClientSize = new Size(w, h);
            this.MinimumSize = new Size(Math.Min(Theme.S(1140), wa.Width - 24), Math.Min(Theme.S(660), wa.Height - 24));

            BuildUi();

            _view = NormalizeView(_settings.LastView);
            _nav.SetSelected(_view);
            ApplyViewVisibility();

            _toastTimer = new System.Windows.Forms.Timer();
            _toastTimer.Interval = 9000;
            _toastTimer.Tick += delegate(object s, EventArgs e)
            {
                _toastTimer.Stop();
                _toastActive = false;
                UpdateSummaryStatus();
            };

            this.Load += delegate(object s, EventArgs e)
            {
                ApplyLayout();
                if (_settings.WindowMaximized) this.WindowState = FormWindowState.Maximized;
            };
            this.Shown += delegate(object s, EventArgs e)
            {
                Logger.Info("MainForm shown | client=" + this.ClientSize.Width + "x" + this.ClientSize.Height + " | uiScale=" + Theme.Scale.ToString("0.00"));
                SwitchView(_view, true);
                _list.Focus();
            };
            this.Resize += delegate(object s, EventArgs e)
            {
                if (this.IsHandleCreated) ApplyLayout();
            };
        }

        private static string NormalizeView(string v)
        {
            string[] valid = new string[] { "all", "hidden", "disabled", "ledger", "logs", "about" };
            return Array.IndexOf(valid, v) >= 0 ? v : "all";
        }

        // ============================================================ UI construction
        private void BuildUi()
        {
            _root = new Panel();
            _root.Dock = DockStyle.Fill;
            _root.BackColor = Theme.Bg;
            this.Controls.Add(_root);

            // ---- content (Fill) ----
            _content = new Panel();
            _content.Dock = DockStyle.Fill;
            _content.BackColor = Theme.Bg;

            _body = new Panel();
            _body.Dock = DockStyle.Fill;
            _body.BackColor = Theme.Bg;

            _itemsPanel = new Panel();
            _itemsPanel.Dock = DockStyle.Fill;
            _itemsPanel.BackColor = Theme.Bg;
            _itemsPanel.Resize += delegate(object s, EventArgs e) { LayoutItems(); };
            _body.Controls.Add(_itemsPanel);
            BuildItemsView();

            BuildLedgerView();
            BuildLogsView();
            BuildAboutView();

            _toolbar = new Panel();
            _toolbar.Dock = DockStyle.Top;
            _toolbar.Height = Theme.S(56);
            _toolbar.BackColor = Theme.Bg;
            BuildToolbar();

            _filter = new Panel();
            _filter.Dock = DockStyle.Top;
            _filter.Height = Theme.S(42);
            _filter.BackColor = Theme.Bg;
            BuildFilter();

            _status = new Panel();
            _status.Dock = DockStyle.Bottom;
            _status.Height = Theme.S(32);
            _status.BackColor = Theme.Bg;
            _status.Paint += PaintStatus;

            _content.Controls.Add(_body);
            _content.Controls.Add(_status);
            _content.Controls.Add(_filter);
            _content.Controls.Add(_toolbar);

            // ---- sidebar (Left) ----
            _sidebar = new Panel();
            _sidebar.Dock = DockStyle.Left;
            _sidebar.Width = Theme.S(212);
            _sidebar.BackColor = Theme.Sidebar;
            _sidebar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.Alpha(Theme.Border, 160))) e.Graphics.DrawLine(pen, _sidebar.Width - 1, 0, _sidebar.Width - 1, _sidebar.Height);
            };

            _nav = new SideNav();
            _nav.Dock = DockStyle.Fill;
            _nav.RowHeight = 46;
            _nav.AddItem("all", "全部启动项");
            _nav.AddItem("hidden", "已隐藏");
            _nav.AddItem("disabled", "已禁用");
            _nav.AddItem("ledger", "操作记录");
            _nav.AddItem("logs", "运行日志");
            _nav.AddItem("about", "关于");
            _nav.SelectedChanged += delegate(object s, EventArgs e) { SwitchView(_nav.SelectedKey, false); };
            _sidebar.Controls.Add(_nav);

            // ---- header (Top) ----
            _header = new Panel();
            _header.Dock = DockStyle.Top;
            _header.Height = Theme.S(86);
            _header.BackColor = Theme.Bg;
            _header.Paint += PaintHeader;

            _searchBox = new Panel();
            _searchBox.BackColor = Theme.Input;
            _searchBox.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _searchBox.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Theme.Input);
                RectangleF r = new RectangleF(0.5f, 0.5f, _searchBox.Width - 1.5f, _searchBox.Height - 1.5f);
                Theme.FillRound(g, r, Theme.SF(10), Theme.Input);
                Theme.DrawRound(g, r, Theme.SF(10), _txtSearch.Focused ? Theme.Alpha(Theme.Accent, 200) : Theme.Border, 1f);
                // magnifier
                using (Pen pen = new Pen(Theme.Sub, Math.Max(1.4f, Theme.SF(1.4f))))
                {
                    float cx = Theme.SF(17), cy = _searchBox.Height / 2f - Theme.SF(1f);
                    g.DrawEllipse(pen, cx - Theme.SF(5), cy - Theme.SF(5), Theme.SF(10), Theme.SF(10));
                    g.DrawLine(pen, cx + Theme.SF(3.6f), cy + Theme.SF(3.6f), cx + Theme.SF(7.6f), cy + Theme.SF(7.6f));
                }
            };

            _txtSearch = new TextBox();
            _txtSearch.BorderStyle = BorderStyle.None;
            _txtSearch.BackColor = Theme.Input;
            _txtSearch.ForeColor = Theme.Text;
            _txtSearch.Font = Theme.FontBase;
            _txtSearch.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _txtSearch.TextChanged += delegate(object s, EventArgs e)
            {
                _search = _txtSearch.Text ?? "";
                _searchPlaceholder.Visible = _search.Length == 0;
                if (_itemsPanel != null && _itemsPanel.Visible) ApplyFilter();
            };
            _txtSearch.Enter += delegate { _searchBox.Invalidate(); };
            _txtSearch.Leave += delegate { _searchBox.Invalidate(); };
            _txtSearch.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    if (_txtSearch.Text.Length > 0) _txtSearch.Text = "";
                    else if (_list != null) _list.Focus();
                    e.SuppressKeyPress = true;
                }
            };
            _searchBox.Controls.Add(_txtSearch);

            _searchPlaceholder = new Label();
            _searchPlaceholder.AutoSize = false;
            _searchPlaceholder.BackColor = Theme.Input;
            _searchPlaceholder.ForeColor = Theme.Muted;
            _searchPlaceholder.Font = Theme.FontSmall;
            _searchPlaceholder.Text = "搜索名称、命令、发布者…    Ctrl+F";
            _searchPlaceholder.TextAlign = ContentAlignment.MiddleLeft;
            _searchPlaceholder.Cursor = Cursors.IBeam;
            _searchPlaceholder.BackColor = Theme.Input;
            _searchPlaceholder.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _searchPlaceholder.Click += delegate { _txtSearch.Focus(); };
            _searchBox.Controls.Add(_searchPlaceholder);
            _searchPlaceholder.BringToFront();

            _header.Controls.Add(_searchBox);

            // ---- assemble root: add Fill first, then Left, then Top ----
            _root.Controls.Add(_content);
            _root.Controls.Add(_sidebar);
            _root.Controls.Add(_header);
        }

        private void BuildItemsView()
        {
            _listCard = new Panel();
            _listCard.BackColor = Theme.Card;
            _listCard.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Theme.DrawRound(e.Graphics, new RectangleF(0.5f, 0.5f, _listCard.Width - 1.5f, _listCard.Height - 1.5f), Theme.SF(12), Theme.Border, 1f);
            };

            _list = new StarListView();
            _list.RowHeight = Theme.S(_settings.TouchMode ? 60 : 44);
            _list.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _list.Columns.Add("名称", 240);
            _list.Columns.Add("状态", 86);
            _list.Columns.Add("类型", 116);
            _list.Columns.Add("位置", 150);
            _list.Columns.Add("命令 / 目标", 220);
            _list.SelectedIndexChanged += OnListSelectionChanged;
            _listCard.Controls.Add(_list);

            _emptyLabel = new Label();
            _emptyLabel.AutoSize = false;
            _emptyLabel.BackColor = Theme.Card;
            _emptyLabel.ForeColor = Theme.Muted;
            _emptyLabel.Font = Theme.FontBase;
            _emptyLabel.TextAlign = ContentAlignment.MiddleCenter;
            _emptyLabel.Visible = false;
            _emptyLabel.UseMnemonic = false;
            _listCard.Controls.Add(_emptyLabel);
            _emptyLabel.BringToFront();

            _detail = new DetailPanel();
            _itemsPanel.Controls.Add(_listCard);
            _itemsPanel.Controls.Add(_detail);
        }

        private void BuildToolbar()
        {
            _btnAdd = MakeButton("+ 添加启动项", ButtonStyle.Primary, BtnAdd_Click);
            _btnHide = MakeButton("隐藏", ButtonStyle.Secondary, BtnHide_Click);
            _btnTmHide = MakeButton("任务管理器隐藏", ButtonStyle.Secondary, BtnTmHide_Click);
            _btnRestore = MakeButton("恢复", ButtonStyle.Primary, BtnRestore_Click);
            _btnDisable = MakeButton("禁用", ButtonStyle.Secondary, BtnDisable_Click);
            _btnEnable = MakeButton("启用", ButtonStyle.Secondary, BtnEnable_Click);
            _btnEdit = MakeButton("编辑", ButtonStyle.Secondary, BtnEdit_Click);
            _btnDelete = MakeButton("删除", ButtonStyle.Danger, BtnDelete_Click);
            _btnUndo = MakeButton("撤销上一步", ButtonStyle.Secondary, BtnUndo_Click);
            _btnData = MakeButton("打开数据目录", ButtonStyle.Ghost, BtnData_Click);
            _btnRefresh = MakeButton("刷新", ButtonStyle.Ghost, BtnRefresh_Click);
        }

        private StarButton MakeButton(string text, ButtonStyle style, EventHandler onClick)
        {
            StarButton b = new StarButton();
            b.Text = text;
            b.Style = style;
            b.HostBack = Theme.Bg;
            b.Click += onClick;
            _toolbar.Controls.Add(b);
            return b;
        }

        private void BuildFilter()
        {
            _tglTouch = new StarToggle();
            _tglTouch.Text = "触屏模式";
            _tglTouch.BackColor = Theme.Bg;
            _tglTouch.ForeColor = Theme.Text;
            _tglTouch.Checked = _settings.TouchMode;
            _filter.Controls.Add(_tglTouch);

            _tglAllTasks = new StarToggle();
            _tglAllTasks.Text = "显示全部任务";
            _tglAllTasks.BackColor = Theme.Bg;
            _tglAllTasks.ForeColor = Theme.Text;
            _tglAllTasks.Checked = _settings.ShowAllTasks;
            _filter.Controls.Add(_tglAllTasks);

            _tglServices = new StarToggle();
            _tglServices.Text = "包含服务";
            _tglServices.BackColor = Theme.Bg;
            _tglServices.ForeColor = Theme.Text;
            _tglServices.Checked = _settings.IncludeServices;
            _filter.Controls.Add(_tglServices);

            _lblCount = new Label();
            _lblCount.AutoSize = false;
            _lblCount.BackColor = Theme.Bg;
            _lblCount.ForeColor = Theme.Sub;
            _lblCount.Font = Theme.FontSmall;
            _lblCount.TextAlign = ContentAlignment.MiddleRight;
            _filter.Controls.Add(_lblCount);

            _tglTouch.CheckedChanged += delegate(object s, EventArgs e)
            {
                _settings.TouchMode = _tglTouch.Checked;
                _list.RowHeight = Theme.S(_settings.TouchMode ? 60 : 44);
                LayoutToolbar();
                LayoutFilter();
                LayoutItems();
                Store.SaveSettings(_settings);
            };
            _tglAllTasks.CheckedChanged += delegate(object s, EventArgs e)
            {
                _settings.ShowAllTasks = _tglAllTasks.Checked;
                Store.SaveSettings(_settings);
                if (_view == "all" || _view == "disabled") RefreshData();
            };
            _tglServices.CheckedChanged += delegate(object s, EventArgs e)
            {
                _settings.IncludeServices = _tglServices.Checked;
                Store.SaveSettings(_settings);
                if (_view == "all" || _view == "disabled") RefreshData();
            };
        }

        private void BuildLedgerView()
        {
            _ledgerPanel = new Panel();
            _ledgerPanel.Dock = DockStyle.Fill;
            _ledgerPanel.BackColor = Theme.Bg;
            _ledgerPanel.Padding = new Padding(Theme.S(20), Theme.S(14), Theme.S(20), Theme.S(14));
            _ledgerPanel.Visible = false;
            _body.Controls.Add(_ledgerPanel);

            _ledgerCard = new Panel();
            _ledgerCard.Dock = DockStyle.Fill;
            _ledgerCard.BackColor = Theme.Card;
            _ledgerCard.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Theme.DrawRound(e.Graphics, new RectangleF(0.5f, 0.5f, _ledgerCard.Width - 1.5f, _ledgerCard.Height - 1.5f), Theme.SF(12), Theme.Border, 1f);
            };
            _ledgerPanel.Controls.Add(_ledgerCard);

            _ledgerList = new LedgerList();
            _ledgerList.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _ledgerList.Columns.Add("时间", 150);
            _ledgerList.Columns.Add("动作", 84);
            _ledgerList.Columns.Add("对象", 170);
            _ledgerList.Columns.Add("类型", 140);
            _ledgerList.Columns.Add("详情", 400);
            _ledgerList.Columns.Add("状态", 76);
            _ledgerList.SelectedIndexChanged += delegate { if (_view == "ledger") UpdateToolbarState(); };
            _ledgerList.DoubleClick += delegate(object s, EventArgs e) { if (_view == "ledger") TryUndo(); };
            _ledgerCard.Controls.Add(_ledgerList);
            _ledgerCard.Resize += delegate { LayoutLedgerColumns(); };

            Label tip = new Label();
            tip.Name = "ledgerTip";
            tip.AutoSize = false;
            tip.BackColor = Theme.Bg;
            tip.ForeColor = Theme.Muted;
            tip.Font = Theme.FontTiny;
            tip.Text = "提示：选中一条可撤销的记录后点击「撤销所选」或双击该行；每次隐藏、删除、禁用、启用、编辑、添加操作前都会自动备份。";
            tip.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            tip.Height = Theme.S(22);
            tip.TextAlign = ContentAlignment.MiddleLeft;
            _ledgerPanel.Controls.Add(tip);
            _ledgerPanel.Resize += delegate
            {
                tip.Bounds = new Rectangle(Theme.S(24), _ledgerPanel.Height - Theme.S(34), _ledgerPanel.Width - Theme.S(48), Theme.S(22));
            };
        }

        private void BuildLogsView()
        {
            _logsPanel = new Panel();
            _logsPanel.Dock = DockStyle.Fill;
            _logsPanel.BackColor = Theme.Bg;
            _logsPanel.Padding = new Padding(Theme.S(20), Theme.S(14), Theme.S(20), Theme.S(14));
            _logsPanel.Visible = false;
            _body.Controls.Add(_logsPanel);

            _logCard = new Panel();
            _logCard.Dock = DockStyle.Fill;
            _logCard.BackColor = Theme.Input;
            _logCard.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Theme.DrawRound(e.Graphics, new RectangleF(0.5f, 0.5f, _logCard.Width - 1.5f, _logCard.Height - 1.5f), Theme.SF(12), Theme.Border, 1f);
            };
            _logsPanel.Controls.Add(_logCard);

            _txtLog = new TextBox();
            _txtLog.Multiline = true;
            _txtLog.ReadOnly = true;
            _txtLog.ScrollBars = ScrollBars.Vertical;
            _txtLog.WordWrap = false;
            _txtLog.BorderStyle = BorderStyle.None;
            _txtLog.BackColor = Theme.Input;
            _txtLog.ForeColor = Theme.Sub;
            _txtLog.Font = Theme.FontMono;
            _txtLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _logCard.Controls.Add(_txtLog);
            _logCard.Resize += delegate
            {
                _txtLog.Bounds = new Rectangle(Theme.S(16), Theme.S(14), _logCard.Width - Theme.S(32), _logCard.Height - Theme.S(28));
                _txtLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            };
        }

        private void BuildAboutView()
        {
            _aboutPanel = new AboutPanel();
            _aboutPanel.Dock = DockStyle.Fill;
            _aboutPanel.Visible = false;
            _aboutPanel.Action += OnAboutAction;
            _body.Controls.Add(_aboutPanel);
        }

        private void OnAboutAction(string key)
        {
            try
            {
                if (key == "agreement")
                {
                    using (AgreementDialog d = new AgreementDialog(false)) d.ShowDialog(this);
                }
                else if (key == "disclaimer")
                {
                    using (TextDialog d = new TextDialog("免责声明", LegalText.Disclaimer)) d.ShowDialog(this);
                }
                else if (key == "changelog")
                {
                    using (TextDialog d = new TextDialog("更新日志", LegalText.Changelog)) d.ShowDialog(this);
                }
                else if (key == "github")
                {
                    Process.Start(AppInfo.GitHubUrl);
                }
            }
            catch (Exception ex)
            {
                ShowToast("无法完成操作：" + ex.Message, Theme.Danger);
            }
        }

        // ============================================================ painting
        private void PaintHeader(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, 0, Math.Max(_header.Width, 2), Math.Max(_header.Height, 2)), Color.FromArgb(0x1C, 0x17, 0x3A), Color.FromArgb(0x14, 0x11, 0x29), 0f))
            {
                g.FillRectangle(b, _header.ClientRectangle);
            }
            int logo = Theme.S(48);
            IconFactory.DrawLogo(g, new RectangleF(Theme.S(26), (_header.Height - logo) / 2f, logo, logo));
            int tx = Theme.S(26) + logo + Theme.S(14);
            Theme.DrawText(g, "DesktopUPsetting", Theme.FontTitle, new Rectangle(tx, Theme.S(15), _header.Width - tx - Theme.S(420), Theme.S(32)), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            Theme.DrawText(g, "星启 · 开机自启动管家   ·   开机启动项一站式管理", Theme.FontSmall, new Rectangle(tx, Theme.S(48), _header.Width - tx - Theme.S(420), Theme.S(22)), Theme.Sub, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            using (Pen pen = new Pen(Theme.Alpha(Theme.Border, 180))) g.DrawLine(pen, 0, _header.Height - 1, _header.Width, _header.Height - 1);
        }

        private void PaintStatus(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            using (Pen pen = new Pen(Theme.Alpha(Theme.Border, 150))) g.DrawLine(pen, 0, 0, _status.Width, 0);
            Theme.DrawText(g, _statusText, Theme.FontSmall, new Rectangle(Theme.S(22), 0, Math.Max(Theme.S(100), _status.Width - Theme.S(380)), _status.Height), _statusColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            Theme.DrawText(g, "数据目录：" + AppPaths.DataDir, Theme.FontTiny, new Rectangle(_status.Width - Theme.S(380), 0, Theme.S(360), _status.Height), Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.PathEllipsis);
        }

        // ============================================================ layout
        private void ApplyLayout()
        {
            if (_header == null) return;
            int hh = Theme.S(86);
            _header.Height = hh;
            _sidebar.Width = Theme.S(212);
            _toolbar.Height = Theme.S(56);
            _filter.Height = Theme.S(42);
            _status.Height = Theme.S(32);
            int sw = Theme.S(360), sh = Theme.S(38);
            _searchBox.Bounds = new Rectangle(_header.Width - sw - Theme.S(26), (hh - sh) / 2, sw, sh);
            _txtSearch.Bounds = new Rectangle(Theme.S(36), (sh - _txtSearch.PreferredHeight) / 2, sw - Theme.S(50), _txtSearch.PreferredHeight);
            _searchPlaceholder.Bounds = new Rectangle(Theme.S(37), 0, sw - Theme.S(48), sh);
            _nav.RowHeight = _settings.TouchMode ? 54 : 46;
            LayoutToolbar();
            LayoutFilter();
            LayoutItems();
            LayoutLedgerColumns();
            _nav.Invalidate();
            _status.Invalidate();
            _header.Invalidate();
        }

        private void LayoutToolbar()
        {
            if (_toolbar == null) return;
            int x = Theme.S(22);
            int h = Theme.S(_settings.TouchMode ? 42 : 36);
            int y = (_toolbar.Height - h) / 2;
            int gap = Theme.S(8);
            StarButton[] order = new StarButton[] { _btnAdd, _btnHide, _btnTmHide, _btnRestore, _btnDisable, _btnEnable, _btnEdit, _btnDelete, _btnUndo, _btnData, _btnRefresh };
            foreach (StarButton b in order)
            {
                if (b == null || !b.Visible) continue;
                int tw = TextRenderer.MeasureText(b.Text, b.Font).Width;
                int bw = Math.Max(Theme.S(64), tw + Theme.S(_settings.TouchMode ? 30 : 26));
                if (b == _btnAdd) bw += Theme.S(4);
                b.Bounds = new Rectangle(x, y, bw, h);
                x += bw + gap;
            }
        }

        private void LayoutFilter()
        {
            if (_filter == null || _tglTouch == null) return;
            int x = Theme.S(22);
            int y = (_filter.Height - _tglTouch.Height) / 2;
            _tglTouch.Location = new Point(x, y);
            if (_tglTouch.Visible) x += _tglTouch.Width + Theme.S(22);
            _tglAllTasks.Location = new Point(x, y);
            if (_tglAllTasks.Visible) x += _tglAllTasks.Width + Theme.S(22);
            _tglServices.Location = new Point(x, y);
            _lblCount.Bounds = new Rectangle(Math.Max(x + Theme.S(240), _filter.Width - Theme.S(340)), 0, Theme.S(318), _filter.Height);
        }

        private void LayoutItems()
        {
            if (_itemsPanel == null || _listCard == null) return;
            int W = _itemsPanel.ClientSize.Width, H = _itemsPanel.ClientSize.Height;
            if (W <= 0 || H <= 0) return;
            int pad = Theme.S(20), top = Theme.S(14), gap = Theme.S(14);
            int detailW = Theme.S(330);
            int listW = Math.Max(Theme.S(240), W - pad * 2 - gap - detailW);
            int bodyH = Math.Max(Theme.S(140), H - top * 2);
            _listCard.Bounds = new Rectangle(pad, top, listW, bodyH);
            _detail.Bounds = new Rectangle(pad + listW + gap, top, detailW, bodyH);

            int rowH = Theme.S(_settings.TouchMode ? 60 : 44);
            if (_list.RowHeight != rowH) _list.RowHeight = rowH;
            _list.Bounds = new Rectangle(1, Theme.S(2), listW - 2, bodyH - Theme.S(4));
            _emptyLabel.Bounds = new Rectangle(Theme.S(24), Theme.S(64), listW - Theme.S(48), Theme.S(70));

            int avail = Math.Max(Theme.S(200), listW - 4);
            int wState = Theme.S(112), wKind = Theme.S(116);
            int wName = (int)(avail * 0.31), wLoc = (int)(avail * 0.19);
            int wCmd = avail - wName - wState - wKind - wLoc - Theme.S(4);
            if (wCmd < Theme.S(110))
            {
                wCmd = Theme.S(110);
                wName = Math.Max(Theme.S(90), avail - wState - wKind - wLoc - wCmd - Theme.S(4));
            }
            if (_list.Columns.Count >= 5)
            {
                _list.Columns[0].Width = wName;
                _list.Columns[1].Width = wState;
                _list.Columns[2].Width = wKind;
                _list.Columns[3].Width = wLoc;
                _list.Columns[4].Width = wCmd;
            }
        }

        private void LayoutLedgerColumns()
        {
            if (_ledgerList == null || _ledgerCard == null) return;
            int avail = Math.Max(Theme.S(300), _ledgerCard.Width - 4);
            int wTime = Theme.S(148), wAct = Theme.S(124), wItem = Theme.S(176), wKind = Theme.S(136), wStatus = Theme.S(72);
            int wDetail = avail - wTime - wAct - wItem - wKind - wStatus;
            if (wDetail < Theme.S(100)) { wItem = Theme.S(110); wKind = Theme.S(100); wDetail = Math.Max(Theme.S(40), avail - wTime - wAct - wItem - wKind - wStatus); }
            if (_ledgerList.Columns.Count >= 6)
            {
                _ledgerList.Columns[0].Width = wTime;
                _ledgerList.Columns[1].Width = wAct;
                _ledgerList.Columns[2].Width = wItem;
                _ledgerList.Columns[3].Width = wKind;
                _ledgerList.Columns[4].Width = wDetail;
                _ledgerList.Columns[5].Width = wStatus;
            }
            _ledgerList.Bounds = new Rectangle(1, Theme.S(2), _ledgerCard.Width - 2, _ledgerCard.Height - Theme.S(6));
        }

        // ============================================================ views
        private void ApplyViewVisibility()
        {
            bool items = _view == "all" || _view == "hidden" || _view == "disabled";
            _itemsPanel.Visible = items;
            _ledgerPanel.Visible = _view == "ledger";
            _logsPanel.Visible = _view == "logs";
            _aboutPanel.Visible = _view == "about";

            _tglTouch.Visible = items;
            _tglAllTasks.Visible = _view == "all" || _view == "disabled";
            _tglServices.Visible = _view == "all" || _view == "disabled";
            _lblCount.Visible = items;
            LayoutFilter();
        }

        private void SwitchView(string view, bool force)
        {
            view = NormalizeView(view);
            bool changed = view != _view || force;
            _view = view;
            _settings.LastView = view;
            _nav.SetSelected(view);
            ApplyViewVisibility();
            if (_itemsPanel.Visible)
            {
                RefreshData();
            }
            else if (_ledgerPanel.Visible)
            {
                RefreshLedger();
            }
            else if (_logsPanel.Visible)
            {
                RefreshLog();
            }
            else
            {
                UpdateToolbarState();
                UpdateSummaryStatus();
            }
            if (changed) Store.SaveSettings(_settings);
        }

        // ============================================================ data / filtering
        private void RefreshData()
        {
            Cursor prev = this.Cursor;
            this.Cursor = Cursors.WaitCursor;
            SetStatus("正在扫描启动项，请稍候…", Theme.Sub);
            Application.DoEvents();
            try
            {
                List<string> errors;
                _allItems = Store.GetActiveItems(_settings, out errors);
                _hiddenItems = Store.GetHiddenItems();
                _ledger = Store.LoadLedger();
                ApplyFilter();
                if (errors != null && errors.Count > 0)
                {
                    Logger.Error("SCAN partial errors: " + string.Join(" | ", errors.ToArray()));
                    ShowToast("部分来源扫描失败：" + string.Join("；", errors.ToArray()), Theme.Warn);
                }
            }
            catch (Exception ex)
            {
                Logger.Error("RefreshData failed: " + ex);
                ShowToast("扫描失败：" + ex.Message, Theme.Danger);
            }
            finally
            {
                this.Cursor = prev;
            }
        }

        private static bool Matches(StartupItem it, string[] tokens)
        {
            string hay = ((it.Name ?? "") + " " + (it.CommandLine ?? "") + " " + (it.Description ?? "") + " " + (it.Publisher ?? "") + " " + (it.Location ?? "") + " " + it.KindLabel + " " + (it.ExtraInfo ?? "") + " " + (it.User ?? "") + " " + (it.Executable ?? "")).ToLowerInvariant();
            foreach (string t in tokens) if (hay.IndexOf(t, StringComparison.Ordinal) < 0) return false;
            return true;
        }

        private void ApplyFilter()
        {
            if (_list == null) return;
            IEnumerable<StartupItem> src;
            if (_view == "hidden") src = _hiddenItems;
            else if (_view == "disabled") src = _allItems.Where(delegate(StartupItem i) { return !i.Enabled; });
            else src = _allItems;

            string[] tokens = (_search ?? "").Trim().ToLowerInvariant().Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            List<StartupItem> res = new List<StartupItem>();
            foreach (StartupItem it in src)
            {
                if (tokens.Length == 0 || Matches(it, tokens)) res.Add(it);
            }
            _visible = res;

            _populating = true;
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (StartupItem it in _visible)
            {
                string cmd = string.IsNullOrEmpty(it.CommandLine) ? "—" : it.CommandLine;
                _list.AddRow(it, new string[] { it.Name, it.StateLabel, it.KindShortLabel, it.Location ?? "", cmd });
            }
            _list.EndUpdate();

            ListViewItem selItem = null;
            if (_selected != null)
            {
                foreach (ListViewItem lvi in _list.Items)
                {
                    StartupItem it = lvi.Tag as StartupItem;
                    if (it != null && it.Id == _selected.Id) { selItem = lvi; break; }
                }
            }
            if (selItem == null && _list.Items.Count > 0) selItem = _list.Items[0];
            if (selItem != null)
            {
                selItem.Selected = true;
                selItem.EnsureVisible();
                _selected = selItem.Tag as StartupItem;
            }
            else _selected = null;
            _populating = false;

            _detail.Item = _selected;
            _emptyLabel.Visible = _list.Items.Count == 0;
            if (_view == "hidden") _emptyLabel.Text = "还没有隐藏任何启动项。\r\n\r\n在「全部启动项」选中一项后点击「隐藏」，它会从系统启动入口移出并完整备份，可随时在此恢复。";
            else if (_search.Trim().Length > 0) _emptyLabel.Text = "没有找到匹配的启动项。\r\n\r\n试试更换关键字或按 Esc 清空搜索。";
            else _emptyLabel.Text = "没有可显示的启动项。";

            UpdateToolbarState();
            UpdateSummaryStatus();
        }

        private void RefreshLedger()
        {
            _ledger = Store.LoadLedger();
            _populating = true;
            _ledgerList.BeginUpdate();
            _ledgerList.Items.Clear();
            for (int i = _ledger.Count - 1; i >= 0; i--) _ledgerList.AddRow(_ledger[i]);
            _ledgerList.EndUpdate();
            _populating = false;
            LayoutLedgerColumns();
            UpdateToolbarState();
            UpdateSummaryStatus();
        }

        private void RefreshLog()
        {
            _txtLog.Text = Logger.ReadRecentLog(3000);
            _txtLog.SelectionStart = _txtLog.TextLength;
            _txtLog.ScrollToCaret();
            UpdateToolbarState();
            UpdateSummaryStatus();
        }

        private void OnListSelectionChanged(object sender, EventArgs e)
        {
            if (_populating) return;
            _selected = _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as StartupItem : null;
            _detail.Item = _selected;
            UpdateToolbarState();
        }

        private LedgerRecord LastUndoable()
        {
            for (int i = _ledger.Count - 1; i >= 0; i--)
            {
                LedgerRecord r = _ledger[i];
                if (r.CanUndo && !r.Undone) return r;
            }
            return null;
        }

        private LedgerRecord SelectedLedgerRecord()
        {
            if (_ledgerList == null || _ledgerList.SelectedItems.Count == 0) return null;
            return _ledgerList.SelectedItems[0].Tag as LedgerRecord;
        }

        private void UpdateToolbarState()
        {
            if (_btnAdd == null) return;
            bool itemsView = _view == "all" || _view == "hidden" || _view == "disabled";
            bool hiddenView = _view == "hidden";
            bool activeView = itemsView && !hiddenView;
            bool ledgerView = _view == "ledger";
            bool hasSel = _selected != null;
            bool stealthSel = hasSel && _selected.TaskManagerHidden;
            bool tmKind = hasSel && (_selected.Kind == ItemKind.UserRun || _selected.Kind == ItemKind.MachineRun || _selected.Kind == ItemKind.MachineRun32 || _selected.Kind == ItemKind.UserStartupFolder || _selected.Kind == ItemKind.CommonStartupFolder);

            _btnAdd.Visible = activeView;
            _btnHide.Visible = activeView;
            _btnTmHide.Visible = activeView;
            _btnRestore.Visible = hiddenView;
            _btnDisable.Visible = activeView;
            _btnEnable.Visible = activeView;
            _btnEdit.Visible = activeView;
            _btnDelete.Visible = activeView;
            _btnUndo.Visible = itemsView || ledgerView;
            _btnData.Visible = true;
            _btnRefresh.Visible = true;

            _btnAdd.Enabled = activeView;
            _btnHide.Enabled = activeView && hasSel && !stealthSel;
            _btnTmHide.Text = stealthSel ? "取消任务管理器隐藏" : "任务管理器隐藏";
            _btnTmHide.Enabled = activeView && hasSel && (stealthSel || (tmKind && _selected.Enabled));
            _btnRestore.Enabled = hiddenView && hasSel;
            _btnDisable.Enabled = activeView && hasSel && !stealthSel && _selected.Enabled;
            _btnEnable.Enabled = activeView && hasSel && !stealthSel && !_selected.Enabled;
            _btnEdit.Enabled = activeView && hasSel && !stealthSel;
            _btnDelete.Enabled = activeView && hasSel && !stealthSel;

            if (ledgerView)
            {
                _btnUndo.Text = "撤销所选";
                LedgerRecord rec = SelectedLedgerRecord();
                _btnUndo.Enabled = rec != null && rec.CanUndo && !rec.Undone;
            }
            else
            {
                _btnUndo.Text = "撤销上一步";
                _btnUndo.Enabled = itemsView && LastUndoable() != null;
            }
            LayoutToolbar();
        }

        // ============================================================ status
        private void SetStatus(string text, Color color)
        {
            _statusText = text ?? "";
            _statusColor = color;
            if (_status != null) _status.Invalidate();
        }

        private void ShowToast(string text, Color color)
        {
            _toastActive = true;
            SetStatus(text, color);
            if (_toastTimer != null)
            {
                _toastTimer.Stop();
                _toastTimer.Start();
            }
            _lblCount.Text = "";
            Logger.Info("UI: " + text);
        }

        private void UpdateSummaryStatus()
        {
            if (_toastActive) return;
            if (_view == "all" || _view == "disabled" || _view == "hidden")
            {
                int enabled = 0, disabled = 0, tmHidden = 0;
                foreach (StartupItem it in _allItems)
                {
                    if (it.Enabled) enabled++; else disabled++;
                    if (it.TaskManagerHidden) tmHidden++;
                }
                string txt = "共 " + _allItems.Count + " 个启动项（启用 " + enabled + " · 禁用 " + disabled + "）  ·  已隐藏 " + _hiddenItems.Count + " 项  ·  任务管理器隐藏 " + tmHidden + " 项";
                if (_view == "disabled") txt = "已禁用 " + disabled + " 项";
                else if (_view == "hidden") txt = "已隐藏 " + _hiddenItems.Count + " 项（备份完整保留，可随时恢复）";
                SetStatus(txt, Theme.Sub);
                if (_lblCount != null)
                {
                    _lblCount.Text = _search.Trim().Length > 0 ? "匹配 " + _visible.Count + " / " + (_view == "hidden" ? _hiddenItems.Count : (_view == "disabled" ? disabled : _allItems.Count)) + " 项" : "共 " + (_view == "hidden" ? _hiddenItems.Count : (_view == "disabled" ? disabled : _allItems.Count)) + " 项";
                }
            }
            else if (_view == "ledger")
            {
                int undoable = 0;
                foreach (LedgerRecord r in _ledger) if (r.CanUndo && !r.Undone) undoable++;
                SetStatus("操作记录 " + _ledger.Count + " 条  ·  可撤销 " + undoable + " 条", Theme.Sub);
            }
            else if (_view == "logs")
            {
                SetStatus("今日运行日志（最多显示最近 3000 行）  ·  日志目录：" + AppPaths.LogsDir, Theme.Sub);
            }
            else
            {
                SetStatus("DesktopUPsetting v" + AppInfo.Version + "  ·  作者 ManYi（LuLu）  ·  GPL-3.0", Theme.Sub);
            }
        }

        // ============================================================ action handlers
        private void AfterOperation(OpResult r)
        {
            if (r == null) return;
            if (!r.Success) Logger.Error("UI operation failed: " + r.Message);
            if (_view == "all" || _view == "hidden" || _view == "disabled") RefreshData();
            else if (_view == "ledger") RefreshLedger();
            ShowToast(r.Message, r.Success ? Theme.Ok : Theme.Danger);
            if (!r.Success)
            {
                using (MessageDialog d = new MessageDialog("操作未完成", r.Message, "知道了")) d.ShowDialog(this);
            }
        }

        private void BtnAdd_Click(object sender, EventArgs e)
        {
            if (_view != "all" && _view != "disabled") return;
            using (ItemDialog dlg = new ItemDialog(null))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK || dlg.ResultSpec == null) return;
                this.Cursor = Cursors.WaitCursor;
                OpResult r;
                try { r = Store.Add(dlg.ResultSpec); }
                finally { this.Cursor = Cursors.Default; }
                AfterOperation(r);
            }
        }

        private void BtnHide_Click(object sender, EventArgs e)
        {
            StartupItem it = _selected;
            if (it == null || it.Hidden) return;
            string msg = "将从系统启动入口移出并完整备份：\r\n\r\n名称：" + it.Name + "\r\n类型：" + it.KindLabel + "\r\n位置：" + it.Location + "\r\n\r\n隐藏后它不会随系统启动，任务管理器 / msconfig 中也看不到；可随时在「已隐藏」页一键原样恢复。";
            if (it.Kind == ItemKind.Service) msg += "\r\n\r\n说明：服务隐藏采用「停止并设为禁用」，注册表键仍保留，恢复时按备份的启动类型还原。";
            if (it.IsSystem) msg += "\r\n\r\n注意：该项属于系统组件，隐藏可能影响系统功能，请确认后再操作。";
            using (ConfirmDialog cd = new ConfirmDialog("隐藏启动项", msg, "隐藏", it.IsSystem))
            {
                if (cd.ShowDialog(this) != DialogResult.OK) return;
            }
            this.Cursor = Cursors.WaitCursor;
            OpResult r;
            try { r = Store.Hide(it); }
            finally { this.Cursor = Cursors.Default; }
            AfterOperation(r);
        }

        private void BtnTmHide_Click(object sender, EventArgs e)
        {
            StartupItem it = _selected;
            if (it == null || it.Hidden) return;
            if (it.TaskManagerHidden)
            {
                string msg = "将取消任务管理器隐藏并恢复原启动项：\r\n\r\n名称：" + it.Name + "\r\n原类型：" + it.KindLabel + "\r\n原位置：" + (string.IsNullOrEmpty(it.ExtraInfo) ? it.Location : it.ExtraInfo) + "\r\n\r\n将删除用于隐藏的登录计划任务，并把原始注册表值 / 快捷方式写回原位置。恢复后它会重新出现在任务管理器的启动页中，并保持原有的启用状态。";
                using (ConfirmDialog cd = new ConfirmDialog("取消任务管理器隐藏", msg, "恢复显示", false))
                {
                    if (cd.ShowDialog(this) != DialogResult.OK) return;
                }
                this.Cursor = Cursors.WaitCursor;
                OpResult r;
                try { r = Store.RestoreFromStealth(it); }
                finally { this.Cursor = Cursors.Default; }
                AfterOperation(r);
                return;
            }
            if (!it.Enabled)
            {
                using (MessageDialog d = new MessageDialog("提示", "该项当前处于禁用状态。任务管理器隐藏不会把它变成不启动——转换后会以登录计划任务的方式在登录时运行，因此请先启用该项再转换。", "知道了")) d.ShowDialog(this);
                return;
            }
            bool canConvert = it.Kind == ItemKind.UserRun || it.Kind == ItemKind.MachineRun || it.Kind == ItemKind.MachineRun32 || it.Kind == ItemKind.UserStartupFolder || it.Kind == ItemKind.CommonStartupFolder;
            if (!canConvert)
            {
                using (MessageDialog d = new MessageDialog("提示", "计划任务与 Windows 服务本身就不会出现在任务管理器的启动页中，无需转换。\r\n\r\n「任务管理器隐藏」适用于注册表 Run 项与启动文件夹快捷方式。", "知道了")) d.ShowDialog(this);
                return;
            }
            string m2 = "将把该项转换为「任务管理器隐藏」：\r\n\r\n名称：" + it.Name + "\r\n类型：" + it.KindLabel + "\r\n位置：" + it.Location + "\r\n\r\n转换后会创建一个当前用户的登录计划任务来启动同一程序：它仍会在登录后自动启动，但不再出现在任务管理器 / 设置的「启动应用」列表中（任务计划程序中可见）。\r\n\r\n原始启动项会先完整备份；之后选中带「任务管理器隐藏」标记的项点击「取消任务管理器隐藏」即可原样恢复，也可以在「操作记录」撤销。";
            using (ConfirmDialog cd = new ConfirmDialog("任务管理器隐藏", m2, "转换隐藏", false))
            {
                if (cd.ShowDialog(this) != DialogResult.OK) return;
            }
            this.Cursor = Cursors.WaitCursor;
            OpResult res;
            try { res = Store.HideFromTaskManager(it); }
            finally { this.Cursor = Cursors.Default; }
            AfterOperation(res);
        }

        private void BtnRestore_Click(object sender, EventArgs e)
        {
            StartupItem it = _selected;
            if (it == null || !it.Hidden) return;
            string msg = "将把该项原样恢复到原来的启动位置：\r\n\r\n名称：" + it.Name + "\r\n类型：" + it.KindLabel + "\r\n原位置：" + it.Location + "\r\n\r\n注册表值 / 快捷方式 / 计划任务 / 服务配置会从备份还原，并恢复原有的启用或禁用状态。";
            using (ConfirmDialog cd = new ConfirmDialog("恢复隐藏项", msg, "恢复", false))
            {
                if (cd.ShowDialog(this) != DialogResult.OK) return;
            }
            this.Cursor = Cursors.WaitCursor;
            OpResult r;
            try { r = Store.RestoreHidden(it); }
            finally { this.Cursor = Cursors.Default; }
            AfterOperation(r);
        }

        private void BtnDisable_Click(object sender, EventArgs e)
        {
            StartupItem it = _selected;
            if (it == null || it.Hidden || !it.Enabled) return;
            if (it.Kind == ItemKind.UserStartupFolder || it.Kind == ItemKind.CommonStartupFolder)
            {
                using (MessageDialog d = new MessageDialog("提示", "启动文件夹项没有系统原生的「禁用」开关。\r\n\r\n请使用「隐藏」把它移出启动文件夹并备份——效果相同且可以随时在「已隐藏」页恢复。", "知道了")) d.ShowDialog(this);
                return;
            }
            string msg;
            if (it.Kind == ItemKind.Service) msg = "将停止该服务，并把启动类型设为「禁用」：\r\n\r\n" + it.Name + "\r\n\r\n服务仍保留在系统中，之后可点击「启用」恢复为自动启动。若服务未能在超时内停止，将在下次重启后生效。";
            else if (it.Kind == ItemKind.ScheduledTask) msg = "将禁用该计划任务：\r\n\r\n" + it.Name + "\r\n\r\n任务仍保留在任务计划程序中，但不会自动执行；之后可点击「启用」恢复。";
            else msg = "将写入 Windows 原生 StartupApproved 禁用标记：\r\n\r\n" + it.Name + "\r\n\r\n效果与任务管理器「启动」页中的「禁用」相同——系统仍能看到该项，但登录时不会启动。之后可点击「启用」恢复。";
            if (it.IsSystem) msg += "\r\n\r\n注意：该项属于系统组件，禁用可能影响系统功能。";
            using (ConfirmDialog cd = new ConfirmDialog("禁用启动项", msg, "禁用", it.IsSystem))
            {
                if (cd.ShowDialog(this) != DialogResult.OK) return;
            }
            this.Cursor = Cursors.WaitCursor;
            OpResult r;
            try { r = Store.Disable(it); }
            finally { this.Cursor = Cursors.Default; }
            AfterOperation(r);
        }

        private void BtnEnable_Click(object sender, EventArgs e)
        {
            StartupItem it = _selected;
            if (it == null || it.Hidden || it.Enabled) return;
            string msg;
            if (it.Kind == ItemKind.Service) msg = "将把服务启动类型设为「自动」：\r\n\r\n" + it.Name + "\r\n\r\n服务不会立即启动，将在下次开机时自动运行。";
            else if (it.Kind == ItemKind.ScheduledTask) msg = "将重新启用该计划任务：\r\n\r\n" + it.Name + "\r\n\r\n启用后它会在下次登录 / 开机触发时运行。";
            else msg = "将把 StartupApproved 标记恢复为启用：\r\n\r\n" + it.Name + "\r\n\r\n下次登录时系统会重新启动该项。";
            using (ConfirmDialog cd = new ConfirmDialog("启用启动项", msg, "启用", false))
            {
                if (cd.ShowDialog(this) != DialogResult.OK) return;
            }
            this.Cursor = Cursors.WaitCursor;
            OpResult r;
            try { r = Store.Enable(it); }
            finally { this.Cursor = Cursors.Default; }
            AfterOperation(r);
        }

        private void BtnEdit_Click(object sender, EventArgs e)
        {
            StartupItem it = _selected;
            if (it == null || it.Hidden) return;
            using (ItemDialog dlg = new ItemDialog(it))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK || dlg.ResultSpec == null) return;
                this.Cursor = Cursors.WaitCursor;
                OpResult r;
                try { r = Store.Edit(it, dlg.ResultSpec); }
                finally { this.Cursor = Cursors.Default; }
                AfterOperation(r);
            }
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            StartupItem it = _selected;
            if (it == null || it.Hidden) return;
            string msg = "将删除以下启动项：\r\n\r\n名称：" + it.Name + "\r\n类型：" + it.KindLabel + "\r\n位置：" + it.Location + "\r\n\r\n删除前会自动备份，可在「操作记录」页撤销。";
            if (it.Kind == ItemKind.Service) msg += "\r\n\r\n注意：将停止并注销该 Windows 服务；撤销时会依据备份重新创建，若原服务使用带密码的账户可能需要手动重新配置密码。";
            if (it.IsSystem) msg += "\r\n\r\n注意：该项属于系统组件，删除可能导致系统功能异常，请确认你了解它的用途。";
            using (ConfirmDialog cd = new ConfirmDialog("删除启动项", msg, "确认删除", true))
            {
                if (cd.ShowDialog(this) != DialogResult.OK) return;
            }
            this.Cursor = Cursors.WaitCursor;
            OpResult r;
            try { r = Store.Delete(it); }
            finally { this.Cursor = Cursors.Default; }
            AfterOperation(r);
        }

        private void BtnUndo_Click(object sender, EventArgs e)
        {
            TryUndo();
        }

        private void TryUndo()
        {
            LedgerRecord rec = _view == "ledger" ? SelectedLedgerRecord() : LastUndoable();
            if (rec == null)
            {
                ShowToast("没有可撤销的操作（每次会话中，添加、隐藏、禁用、启用、编辑、删除均可撤销）", Theme.Warn);
                return;
            }
            if (!rec.CanUndo || rec.Undone)
            {
                ShowToast("该记录不可撤销或已经撤销", Theme.Warn);
                return;
            }
            string msg = "将撤销以下操作：\r\n\r\n时间：" + rec.Time + "\r\n动作：" + rec.Action + "\r\n对象：" + rec.ItemName + "\r\n类型：" + rec.KindLabel + "\r\n\r\n" + rec.Detail;
            using (ConfirmDialog cd = new ConfirmDialog("撤销操作", msg, "撤销", false))
            {
                if (cd.ShowDialog(this) != DialogResult.OK) return;
            }
            this.Cursor = Cursors.WaitCursor;
            OpResult r;
            try { r = Store.Undo(rec.Id); }
            finally { this.Cursor = Cursors.Default; }
            if (r.Success)
            {
                if (_view == "ledger") RefreshLedger(); else RefreshData();
                ShowToast(r.Message, Theme.Ok);
            }
            else
            {
                AfterOperation(r);
            }
        }

        private void BtnData_Click(object sender, EventArgs e)
        {
            try
            {
                AppPaths.EnsureDirs();
                Process.Start("explorer.exe", "\"" + AppPaths.DataDir + "\"");
            }
            catch (Exception ex)
            {
                ShowToast("无法打开数据目录：" + ex.Message, Theme.Danger);
            }
        }

        private void BtnRefresh_Click(object sender, EventArgs e)
        {
            if (_itemsPanel.Visible) RefreshData();
            else if (_ledgerPanel.Visible) RefreshLedger();
            else if (_logsPanel.Visible) RefreshLog();
            else UpdateSummaryStatus();
        }

        // ============================================================ keyboard / closing
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData & Keys.Control) == Keys.Control && (keyData & Keys.Alt) == Keys.None)
            {
                Keys code = keyData & Keys.KeyCode;
                string v = null;
                if (code == Keys.D1 || code == Keys.NumPad1) v = "all";
                else if (code == Keys.D2 || code == Keys.NumPad2) v = "hidden";
                else if (code == Keys.D3 || code == Keys.NumPad3) v = "disabled";
                else if (code == Keys.D4 || code == Keys.NumPad4) v = "ledger";
                else if (code == Keys.D5 || code == Keys.NumPad5) v = "logs";
                else if (code == Keys.D6 || code == Keys.NumPad6) v = "about";
                if (v != null)
                {
                    SwitchView(v, false);
                    return true;
                }
            }
            if (keyData == (Keys.Control | Keys.F))
            {
                if (_txtSearch != null && _txtSearch.CanFocus) { _txtSearch.Focus(); _txtSearch.SelectAll(); }
                return true;
            }
            if (keyData == Keys.F5)
            {
                BtnRefresh_Click(null, EventArgs.Empty);
                return true;
            }
            if (keyData == Keys.Escape && _txtSearch != null && _txtSearch.Focused)
            {
                if (_txtSearch.Text.Length > 0) _txtSearch.Text = "";
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                _settings.LastView = _view;
                _settings.TouchMode = _tglTouch.Checked;
                _settings.ShowAllTasks = _tglAllTasks.Checked;
                _settings.IncludeServices = _tglServices.Checked;
                _settings.WindowMaximized = this.WindowState == FormWindowState.Maximized;
                if (this.WindowState == FormWindowState.Normal)
                {
                    _settings.WindowX = this.Left;
                    _settings.WindowY = this.Top;
                    _settings.WindowW = this.ClientSize.Width;
                    _settings.WindowH = this.ClientSize.Height;
                }
                Store.SaveSettings(_settings);
                Logger.Info("App exit");
            }
            catch { }
            base.OnFormClosing(e);
        }
    }
}
