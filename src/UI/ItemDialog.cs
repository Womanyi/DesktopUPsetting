using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using DesktopUPsetting.Core;

namespace DesktopUPsetting.UI
{
    public class ItemDialog : DarkDialog
    {
        private bool _edit;
        private StartupItem _item;

        private TextBox _txtName;
        private TextBox _txtExe;
        private TextBox _txtArgs;
        private TextBox _txtWorkDir;
        private TextBox _txtDesc;
        private ComboBox _cboMode;
        private NumericUpDown _numDelay;
        private Label _lblHint;
        private Label _lblDelay;
        private readonly List<int> _modeMap = new List<int>();
        private TextBox _firstField;

        public NewItemSpec ResultSpec;

        private static readonly string[] ModeNames = new string[]
        {
            "当前用户 Run（注册表 HKCU）",
            "所有用户 Run（注册表 HKLM）",
            "所有用户 Run 32 位（WOW6432Node）",
            "当前用户启动文件夹",
            "公共启动文件夹",
            "计划任务 · 登录时（普通权限）",
            "计划任务 · 登录时（管理员提权）",
            "计划任务 · 开机时（SYSTEM 静默）",
            "Windows 服务（LocalSystem）"
        };

        private static readonly string[] ModeHints = new string[]
        {
            "写入 HKCU\\...\\Run，当前用户登录后以普通权限启动。",
            "写入 HKLM\\...\\Run，所有用户登录后启动（需管理员权限，已具备）。",
            "写入 HKLM\\...\\WOW6432Node\\Run，供 32 位程序登录后启动。",
            "在当前用户启动文件夹创建 .lnk 快捷方式，登录后由资源管理器启动。",
            "在公共启动文件夹创建 .lnk 快捷方式，所有用户登录后都会启动。",
            "通过任务计划程序在登录时以当前用户、普通权限运行。",
            "计划任务在登录时以最高权限运行（HighestAvailable），适合需要管理员权限的程序。",
            "计划任务在系统开机时以 SYSTEM 账户运行，无需登录、无 UAC 提示；下次开机生效。",
            "通过 sc.exe 创建 Windows 服务并以 LocalSystem 账户运行。仅建议用于真正的服务程序；隐藏会停止并禁用，删除会注销服务。"
        };

        public ItemDialog(StartupItem editItem)
        {
            _edit = editItem != null;
            _item = editItem;
            this.Text = _edit ? "编辑启动项" : "添加开机启动项";
            this.BackColor = Theme.Bg;
            this.ForeColor = Theme.Text;
            this.Font = Theme.FontBase;
            this.Icon = AppIcon.Get();
            this.ClientSize = new Size(Theme.S(640), Theme.S(690));

            int W = this.ClientSize.Width;
            int left = Theme.S(28);
            int fullW = W - Theme.S(56);

            int y = Theme.S(18);
            _txtName = Field("名称", left, y, fullW, 36, ref y);
            int exeLabelY = y;
            _txtExe = Field("目标程序（可执行文件路径）", left, y, fullW - Theme.S(102), 36, ref y);
            StarButton browse = new StarButton();
            browse.Text = "浏览…";
            browse.Style = ButtonStyle.Secondary;
            browse.HostBack = Theme.Bg;
            browse.Bounds = new Rectangle(left + fullW - Theme.S(92), exeLabelY + Theme.S(22), Theme.S(92), Theme.S(36));
            browse.Click += OnBrowse;
            this.Controls.Add(browse);

            _txtArgs = Field("启动参数", left, y, fullW, 36, ref y);
            _txtWorkDir = Field("工作目录（可选）", left, y, fullW, 36, ref y);

            _lblMode = AddLabel("启动方式", left, y);
            y += Theme.S(22);
            _cboMode = new ComboBox();
            _cboMode.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboMode.FlatStyle = FlatStyle.Flat;
            _cboMode.BackColor = Theme.Input;
            _cboMode.ForeColor = Theme.Text;
            _cboMode.Font = Theme.FontBase;
            _cboMode.DrawMode = DrawMode.OwnerDrawFixed;
            _cboMode.ItemHeight = Theme.S(26);
            _cboMode.Bounds = new Rectangle(left, y, fullW, Theme.S(32));
            _cboMode.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool sel = (e.State & DrawItemState.Selected) != 0;
                using (SolidBrush b = new SolidBrush(sel ? Theme.RowSel : Theme.Input)) e.Graphics.FillRectangle(b, e.Bounds);
                TextRenderer.DrawText(e.Graphics, _cboMode.Items[e.Index].ToString(), Theme.FontBase, new Rectangle(e.Bounds.X + Theme.S(6), e.Bounds.Y, e.Bounds.Width - Theme.S(8), e.Bounds.Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            };
            _cboMode.SelectedIndexChanged += OnModeChanged;
            this.Controls.Add(_cboMode);
            y += Theme.S(44);

            _lblDelay = AddLabel("延迟启动（秒，仅计划任务生效）", left, y);
            y += Theme.S(22);
            _numDelay = new NumericUpDown();
            _numDelay.Minimum = 0;
            _numDelay.Maximum = 300;
            _numDelay.Value = 0;
            _numDelay.BackColor = Theme.Input;
            _numDelay.ForeColor = Theme.Text;
            _numDelay.Font = Theme.FontBase;
            _numDelay.BorderStyle = BorderStyle.FixedSingle;
            _numDelay.Bounds = new Rectangle(left, y, Theme.S(96), Theme.S(30));
            this.Controls.Add(_numDelay);
            Label delayTip = new Label();
            delayTip.Text = "0 表示不延迟；登录/开机触发后等待指定秒数再启动目标程序。";
            delayTip.AutoSize = false;
            delayTip.ForeColor = Theme.Sub;
            delayTip.BackColor = Theme.Bg;
            delayTip.Font = Theme.FontSmall;
            delayTip.Bounds = new Rectangle(left + Theme.S(108), y + Theme.S(4), fullW - Theme.S(108), Theme.S(24));
            delayTip.TextAlign = ContentAlignment.MiddleLeft;
            this.Controls.Add(delayTip);
            y += Theme.S(42);

            _txtDesc = Field("备注（可选）", left, y, fullW, 64, ref y);

            _lblHint = new Label();
            _lblHint.AutoSize = false;
            _lblHint.ForeColor = Theme.Sub;
            _lblHint.BackColor = Theme.Bg;
            _lblHint.Font = Theme.FontSmall;
            _lblHint.Bounds = new Rectangle(left, y + Theme.S(4), fullW, Theme.S(40));
            this.Controls.Add(_lblHint);

            int H = this.ClientSize.Height;
            int bw = Theme.S(116), bh = Theme.S(38);
            int by = H - bh - Theme.S(20);
            StarButton ok = new StarButton();
            ok.Text = _edit ? "保存修改" : "添加启动项";
            ok.Style = ButtonStyle.Primary;
            ok.HostBack = Theme.Bg;
            ok.Bounds = new Rectangle(W - bw - Theme.S(26), by, bw, bh);
            ok.Click += OnSave;
            this.Controls.Add(ok);

            StarButton cancel = new StarButton();
            cancel.Text = "取消";
            cancel.Style = ButtonStyle.Secondary;
            cancel.HostBack = Theme.Bg;
            cancel.Bounds = new Rectangle(W - bw * 2 - Theme.S(38), by, bw, bh);
            cancel.DialogResult = DialogResult.Cancel;
            this.Controls.Add(cancel);
            this.CancelButton = cancel;
            this.AcceptButton = null;

            SetupModes();
            LoadValues();
            _firstField = _txtName;
        }

        private Label _lblMode;

        private Label AddLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.ForeColor = Theme.Sub;
            l.BackColor = Theme.Bg;
            l.Font = Theme.FontSmall;
            l.Location = new Point(x, y);
            this.Controls.Add(l);
            return l;
        }

        /// <summary>Adds a label + custom bordered field; y advances to below the field.</summary>
        private TextBox Field(string label, int x, int y, int w, int h, ref int nextY)
        {
            AddLabel(label, x, y);
            y += Theme.S(22);
            Panel box = new Panel();
            box.BackColor = Theme.Input;
            box.Bounds = new Rectangle(x, y, w, Theme.S(h));
            box.Paint += delegate(object s, PaintEventArgs pe)
            {
                pe.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Theme.DrawRound(pe.Graphics, new RectangleF(0.5f, 0.5f, box.Width - 1.5f, box.Height - 1.5f), Theme.SF(6), Theme.Border, 1f);
            };
            TextBox tb = new TextBox();
            tb.BorderStyle = BorderStyle.None;
            tb.BackColor = Theme.Input;
            tb.ForeColor = Theme.Text;
            tb.Font = Theme.FontBase;
            tb.Multiline = h > 44;
            if (tb.Multiline)
            {
                tb.ScrollBars = ScrollBars.Vertical;
                tb.Bounds = new Rectangle(Theme.S(10), Theme.S(8), w - Theme.S(20), Theme.S(h) - Theme.S(16));
                tb.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            }
            else
            {
                tb.Bounds = new Rectangle(Theme.S(10), (Theme.S(h) - tb.PreferredHeight) / 2, w - Theme.S(20), tb.PreferredHeight);
                tb.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            }
            box.Controls.Add(tb);
            box.Click += delegate(object s, EventArgs e) { tb.Focus(); };
            this.Controls.Add(box);
            nextY = y + Theme.S(h) + Theme.S(12);
            return tb;
        }

        private void SetupModes()
        {
            _cboMode.Items.Clear();
            _modeMap.Clear();
            if (!_edit)
            {
                for (int i = 0; i < 9; i++) { _cboMode.Items.Add(ModeNames[i]); _modeMap.Add(i); }
                _cboMode.SelectedIndex = 0;
                return;
            }
            int cur = ModeIndexFor(_item);
            if (_item.Kind == ItemKind.ScheduledTask)
            {
                for (int i = 5; i <= 7; i++) { _cboMode.Items.Add(ModeNames[i]); _modeMap.Add(i); }
            }
            else
            {
                _cboMode.Items.Add(ModeNames[cur]);
                _modeMap.Add(cur);
            }
            _cboMode.SelectedIndex = 0;
            if (_item.Kind != ItemKind.ScheduledTask) _cboMode.Enabled = false;
        }

        private static int ModeIndexFor(StartupItem it)
        {
            switch (it.Kind)
            {
                case ItemKind.UserRun: return 0;
                case ItemKind.MachineRun: return 1;
                case ItemKind.MachineRun32: return 2;
                case ItemKind.UserStartupFolder: return 3;
                case ItemKind.CommonStartupFolder: return 4;
                case ItemKind.ScheduledTask: return 5 + Math.Max(0, Math.Min(2, it.TaskMode));
                case ItemKind.Service: return 8;
            }
            return 0;
        }

        private void LoadValues()
        {
            if (!_edit)
            {
                OnModeChanged(null, EventArgs.Empty);
                return;
            }
            _txtName.Text = _item.Name;
            _txtName.ReadOnly = true;
            _txtName.ForeColor = Theme.Sub;
            _txtExe.Text = _item.Executable ?? "";
            _txtArgs.Text = _item.Arguments ?? "";
            _txtWorkDir.Text = _item.WorkingDirectory ?? "";
            _txtDesc.Text = _item.Description ?? "";
            if (_item.Kind == ItemKind.ScheduledTask)
            {
                int idx = 5 + Math.Max(0, Math.Min(2, _item.TaskMode));
                int ci = _modeMap.IndexOf(idx);
                if (ci >= 0) _cboMode.SelectedIndex = ci;
            }
            OnModeChanged(null, EventArgs.Empty);
        }

        private int CurrentMode
        {
            get
            {
                if (_cboMode.SelectedIndex < 0 || _cboMode.SelectedIndex >= _modeMap.Count) return 0;
                return _modeMap[_cboMode.SelectedIndex];
            }
        }

        private void OnModeChanged(object sender, EventArgs e)
        {
            int m = CurrentMode;
            bool isTask = m >= 5 && m <= 7;
            bool isService = m == 8;
            _lblHint.Text = ModeHints[Math.Max(0, Math.Min(ModeHints.Length - 1, m))];
            _numDelay.Enabled = isTask;
            _lblDelay.Enabled = isTask;
            _txtWorkDir.Enabled = !(m <= 2);
            if (!_edit)
            {
                if (isTask) _txtName.Text = string.IsNullOrEmpty(_txtName.Text) ? "" : _txtName.Text;
            }
        }

        private void OnBrowse(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择要开机启动的程序";
                dlg.Filter = "可执行程序 (*.exe;*.bat;*.cmd;*.com;*.lnk;*.msi;*.ps1)|*.exe;*.bat;*.cmd;*.com;*.lnk;*.msi;*.ps1|所有文件 (*.*)|*.*";
                dlg.CheckFileExists = true;
                try
                {
                    string cur = _txtExe.Text.Trim().Trim('"');
                    if (cur.Length > 0)
                    {
                        string dir = Path.GetDirectoryName(cur);
                        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dlg.InitialDirectory = dir;
                    }
                }
                catch { }
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _txtExe.Text = dlg.FileName;
                    if (!_edit && _txtName.Text.Trim().Length == 0) _txtName.Text = Path.GetFileNameWithoutExtension(dlg.FileName);
                    if (_txtWorkDir.Text.Trim().Length == 0)
                    {
                        string dir = Path.GetDirectoryName(dlg.FileName);
                        if (!string.IsNullOrEmpty(dir)) _txtWorkDir.Text = dir;
                    }
                }
            }
        }

        private void OnSave(object sender, EventArgs e)
        {
            int m = CurrentMode;
            string name = _txtName.Text.Trim();
            string exe = _txtExe.Text.Trim().Trim('"');
            string args = _txtArgs.Text.Trim();
            string workdir = _txtWorkDir.Text.Trim();
            string desc = _txtDesc.Text.Trim();
            if (name.Length == 0)
            {
                MessageBox.Show(this, "请填写启动项名称。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _txtName.Focus();
                return;
            }
            if (exe.Length == 0)
            {
                MessageBox.Show(this, "请填写目标程序路径。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _txtExe.Focus();
                return;
            }
            if (m <= 2 && name.IndexOf('\\') >= 0)
            {
                MessageBox.Show(this, "注册表值名不能包含反斜杠。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!File.Exists(exe))
            {
                using (ConfirmDialog cd = new ConfirmDialog("目标文件不存在", "找不到目标文件：\r\n" + exe + "\r\n\r\n仍要继续保存吗？（例如目标位于可移动磁盘或稍后才安装）", "仍然保存", false))
                {
                    if (cd.ShowDialog(this) != DialogResult.OK) return;
                }
            }
            if (m == 8 && !exe.ToLowerInvariant().EndsWith(".exe"))
            {
                using (ConfirmDialog cd = new ConfirmDialog("服务目标提示", "Windows 服务的 ImagePath 通常必须是 .exe 可执行文件，当前选择的是：\r\n" + Path.GetFileName(exe) + "\r\n\r\n创建后服务可能无法启动，仍要继续吗？", "仍然保存", false))
                {
                    if (cd.ShowDialog(this) != DialogResult.OK) return;
                }
            }

            NewItemSpec spec = new NewItemSpec();
            spec.Name = name;
            spec.Executable = exe;
            spec.Arguments = args;
            spec.WorkingDirectory = workdir;
            spec.Description = desc;
            spec.DelaySeconds = (int)_numDelay.Value;
            if (m <= 4)
            {
                if (m == 0) spec.Kind = ItemKind.UserRun;
                else if (m == 1) spec.Kind = ItemKind.MachineRun;
                else if (m == 2) spec.Kind = ItemKind.MachineRun32;
                else if (m == 3) spec.Kind = ItemKind.UserStartupFolder;
                else spec.Kind = ItemKind.CommonStartupFolder;
                spec.WorkingDirectory = m <= 2 ? "" : workdir;
            }
            else if (m <= 7)
            {
                spec.Kind = ItemKind.ScheduledTask;
                spec.TaskMode = m - 5;
            }
            else
            {
                spec.Kind = ItemKind.Service;
                spec.ServiceStart = 2;
            }
            ResultSpec = spec;
            this.DialogResult = DialogResult.OK;
        }
    }
}
