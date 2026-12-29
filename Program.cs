using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace MemEditor
{
    /// <summary>地址表里的一行</summary>
    internal sealed class TableEntry
    {
        public long Address;
        public string Name;
        public ValueKind Kind;
        public ulong Bits;
        public bool Frozen;
        public bool Stale;            // 旧方案恢复进来但读不到（或写入失败）的地址：当前值显示为 ?
        public string Note = "";      // 自定义备注（鼠标悬停提示）
        public int BuiltinKey = -1;   // 来源是内置标签时记下它的下标，切语言时跟着翻译
    }

    /// <summary>进程下拉框的选项</summary>
    internal sealed class ProcItem
    {
        public int Pid;
        public string Display;
        public Icon Icon;
        public bool IsRecent;          // 顶部「★ 最近玩过」的快捷项
        public bool IsCandidate;       // 拖入文件夹后识别出的候选游戏主程序（尚未启动）
        public string ExePath;
        public override string ToString() { return Display; }
    }

    /// <summary>左侧“数值扫描”里的一个独立标签（金币 / 血量 / 攻击力 / 其他 / 自定义）</summary>
    internal sealed class ScanSlot
    {
        public string Name;
        public bool Builtin;
        public int BuiltinKey = -1;   // 内置标签在 BuiltinSlotKeys 里的下标（自定义标签为 -1）
        public string ValueText = "100";
        public string Value2Text = "200";   // 「在输入范围内」时的第二个值
        public int TypeIndex = 2;      // 默认 4 字节整数
        public int ModeIndex = 0;      // 再次扫描模式
        public ValueKind ScanKind = ValueKind.Int32;
        public bool HasScan;
        public long[] Addrs;
        public ulong[] Vals;
        public long LastScanMs;
        public bool Truncated;
        public string InfoText = "输入数值后点击「首次扫描」。";
        public int ProgressValue;
    }

    internal sealed class BufferedListView : ListView
    {
        public BufferedListView()
        {
            this.DoubleBuffered = true;
        }
    }

    internal static class ProcessIconHelper
    {
        public static void DrawRow(Graphics g, Rectangle bounds, Icon icon, string text, Font font, Color fore, Color back)
        {
            using (SolidBrush b = new SolidBrush(back)) g.FillRectangle(b, bounds);
            int x = bounds.X + 4;
            if (icon != null)
            {
                try { g.DrawIconUnstretched(icon, new Rectangle(x, bounds.Y + (bounds.Height - 16) / 2, 16, 16)); }
                catch { }
            }
            x += 22;
            Rectangle tr = new Rectangle(x, bounds.Y, bounds.Right - x - 4, bounds.Height);
            TextRenderer.DrawText(g, text ?? "", font, tr, fore, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public sealed partial class MainForm : Form
    {
        // ---------- 配色与字体（浅蓝软萌 / 深灰黑，具体色值见 UiKit.cs 的 Ui.*） ----------
        private static Color BgColor { get { return Ui.PageBottom; } }
        private static Color PanelColor { get { return Ui.Card; } }
        private static Color Accent { get { return Ui.Accent; } }
        private static Color AccentDark { get { return Ui.AccentDark; } }
        private static Color DarkBtn { get { return Ui.Pick(Color.FromArgb(0x33, 0x41, 0x55), Color.FromArgb(0x3A, 0x45, 0x5C)); } }
        private static Color TextColor { get { return Ui.Text; } }
        private static Color SubText { get { return Ui.Sub; } }
        private static Color SoftBtn { get { return Ui.Soft; } }
        private static Color LineColor { get { return Ui.CardBorder; } }

        private Font fBase = new Font("Microsoft YaHei UI", 9F);
        private Font fSmall = new Font("Microsoft YaHei UI", 8.25F);
        private Font fTitle = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);

        // ---------- 顶栏 / 左侧导航 ----------
        private SoftButton btnSaveFinder;
        private SoftButton btnTopMost;
        private CheckBox chkWindowed;

        // ---------- 左侧：数值扫描 ----------
        private FlowLayoutPanel slotTabs;
        private readonly List<Button> slotButtons = new List<Button>();
        private ToolTip tipSlot;
        private TextBox txtValue;
        private Label lblValueTo;
        private TextBox txtValue2;
        private ComboBox cboType;
        private Button btnFirst;
        private ComboBox cboMode;
        private Button btnReset;
        private SoftProgress progressBar;
        private Label lblScanInfo;

        // ---------- 中间：扫描结果 ----------
        private ListView lvResults;
        private Label lblResultsTitle;
        private Label lblResultSummary;
        private Button btnAddSelected;

        // ---------- 右侧：地址表 ----------
        private ListView lvTable;
        private Control inlineHost;
        private TextBox inlineEdit;
        private int inlineRow = -1;
        private int inlineCol = 3;         // 3=当前值，1=名称
        private int pendingValueRow = -1;
        private int pendingNameRow = -1;
        private bool inlineCommitting;
        private ContextMenuStrip tableMenu;
        private ToolStripMenuItem miUndo;
        private ToolStripMenuItem miFreezeSel;
        private ToolStripMenuItem miUnfreezeSel;

        // ---------- 底部状态栏 ----------
        private Label lblStatus;

        // ---------- 底部：游戏变速 ----------
        private SliderBar trkSpeed;
        private Label lblSpeedValue;
        private Panel speedCardHost;
        private Button btnSpeedApply;
        private Button btnSpeedReset;
        private Label lblSpeedStatus;
        private bool syncingSpeed;
        private bool speedActive;
        private double lastSpeedFactor = 1.0;

        // ---------- 迷你悬浮小条 ----------
        private MiniBarForm miniBar;
        private bool appClosing;

        // ---------- 本地化登记（切换语言时统一刷新） ----------
        private readonly List<KeyValuePair<Control, string>> locCtrls = new List<KeyValuePair<Control, string>>();
        private readonly List<KeyValuePair<ColumnHeader, string>> locCols = new List<KeyValuePair<ColumnHeader, string>>();
        private readonly List<KeyValuePair<ToolStripItem, string>> locMenus = new List<KeyValuePair<ToolStripItem, string>>();
        private readonly string[] BuiltinSlotKeys = new string[] { "金币", "血量", "攻击力", "其他" };

        /// <summary>命令行/拖到 exe 图标上时传入的路径（exe 或文件夹）</summary>
        public string PendingPath;

        // ---------- 运行时状态 ----------
        private ProcessMemory pm;
        private readonly List<TableEntry> entries = new List<TableEntry>();
        private readonly List<ScanSlot> slots = new List<ScanSlot>();
        private ScanSlot current;
        private readonly Dictionary<string, Icon> iconCache = new Dictionary<string, Icon>(StringComparer.OrdinalIgnoreCase);
        private const int MAX_SLOTS = 12;

        private ScanProgress scanProgress;
        private volatile bool scanRunning;
        private bool scanningFirst;

        private volatile bool pendingDone;
        private long[] pendingAddrs;
        private ulong[] pendingVals;
        private long pendingMs;
        private bool pendingTruncated;
        private string pendingError;
        private bool pendingIsFirst;
        private bool scanAbortedByExit;
        private string currentExePath = "";   // 当前附加游戏的 exe 全路径（方案 / 最近游戏用）

        private System.Windows.Forms.Timer uiTimer;
        private System.Threading.Timer lockTimer;
        private bool suppressProcEvent;
        private const int MAX_SHOW = 3000;
        private const int LOCK_COL = 4;
        // Segoe MDL2 Assets 图标字体里的锁字形（闭锁 / 开锁）
        private const string LockGlyph = "  \uE72E";
        private const string UnlockGlyph = "  \uE785";
        private static Color LockIdleColor { get { return Ui.IconIdle; } }
        private Font fLock = new Font("Segoe MDL2 Assets", 11F);

        public MainForm()
        {
            AppSettings.Load();
            AppInfo.LoadCachedLinks();
            Lang.Set(AppSettings.Language);
            Ui.SetTheme(AppSettings.Theme);
            this.Text = Lang.T("简易内存修改器 · MemEditor");
            try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            this.FormBorderStyle = FormBorderStyle.None;
            this.ClientSize = new Size(1040, 730);
            this.MinimumSize = new Size(940, 680);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Font = fBase;
            this.BackColor = Ui.PageBottom;
            this.DoubleBuffered = true;
            this.AllowDrop = true;
            this.DragEnter += MainForm_DragEnter;
            this.DragDrop += MainForm_DragDrop;

            InitSlots();
            showAllView = true;   // 默认一开始选中的是「全部」
            BuildShell();
            AssignControlNames();
            LoadSlotToUi();
            UpdateTopMostStyle();
            this.Resize += delegate { LayoutShell(); };

            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 120;
            uiTimer.Tick += UiTimer_Tick;
            uiTimer.Start();

            lockTimer = new System.Threading.Timer(LockTimer_Callback, null, 100, 100);

            RefreshProcesses();
            Ui.ApplyThemeToForm(this);
            this.FormClosing += delegate
            {
                appClosing = true;
                uiTimer.Stop();
                if (shareToastTimer != null) shareToastTimer.Stop();
                if (lockTimer != null) lockTimer.Dispose();
                try { SaveCurrentProfile(); } catch { }
                SpeedHack.Detach();
                CloseTarget();
                if (miniBar != null && !miniBar.IsDisposed) miniBar.Close();
            };
        }

        /// <summary>正在关闭主窗口（迷你小条据此放行关闭）</summary>
        internal bool IsAppClosing { get { return appClosing; } }

        private void InitSlots()
        {
            for (int i = 0; i < BuiltinSlotKeys.Length; i++)
            {
                ScanSlot s = new ScanSlot();
                s.BuiltinKey = i;
                s.Name = Lang.T(BuiltinSlotKeys[i]);
                s.Builtin = true;
                s.InfoText = Lang.T("输入数值后点击「首次扫描」。");
                slots.Add(s);
            }
            current = slots[0];
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            MarkSlot1.Touch();
            if (!string.IsNullOrEmpty(PendingPath))
            {
                string p = PendingPath;
                PendingPath = null;
                this.BeginInvoke((MethodInvoker)delegate { HandleDroppedPath(p); });
            }
            UpdateChecker.CheckOnStartup(this);
        }

        /// <summary>给控件命名：方便无障碍/自动化测试按名称定位控件</summary>
        private void AssignControlNames()
        {
            cboProc.Name = "cboProc";
            btnRefresh.Name = "btnRefresh";
            chkWindowed.Name = "chkWindowed";
            txtValue.Name = "txtValue";
            if (lblValueTo != null) lblValueTo.Name = "lblValueTo";
            if (txtValue2 != null) txtValue2.Name = "txtValue2";
            cboType.Name = "cboType";
            btnFirst.Name = "btnFirst";
            cboMode.Name = "cboMode";
            btnReset.Name = "btnReset";
            progressBar.Name = "progressBar";
            lblScanInfo.Name = "lblScanInfo";
            lvResults.Name = "lvResults";
            lblResultsTitle.Name = "lblResultsTitle";
            lblResultSummary.Name = "lblResultSummary";
            btnAddSelected.Name = "btnAddSelected";
            lvTable.Name = "lvTable";
            lblStatus.Name = "lblStatus";
            btnPickExe.Name = "btnPickExe";
            btnSaveFinder.Name = "btnSaveFinder";
            btnTopMost.Name = "btnTopMost";
            btnRefresh.Name = "btnRefresh";
            btnPickExe.Name = "btnPickExe";
            trkSpeed.Name = "trkSpeed";
            lblSpeedValue.Name = "lblSpeedValue";
            btnSpeedApply.Name = "btnSpeedApply";
            btnSpeedReset.Name = "btnSpeedReset";
            lblSpeedStatus.Name = "lblSpeedStatus";
        }

        private T Reg<T>(T c, string zh) where T : Control
        {
            locCtrls.Add(new KeyValuePair<Control, string>(c, zh));
            return c;
        }

        private ColumnHeader AddCol(ListView lv, string zh, int w)
        {
            ColumnHeader h = lv.Columns.Add(Lang.T(zh), w);
            locCols.Add(new KeyValuePair<ColumnHeader, string>(h, zh));
            return h;
        }

        private ToolStripMenuItem MakeMenuItem(string zh, EventHandler onClick)
        {
            ToolStripMenuItem mi = new ToolStripMenuItem(Lang.T(zh));
            locMenus.Add(new KeyValuePair<ToolStripItem, string>(mi, zh));
            if (onClick != null) mi.Click += onClick;
            return mi;
        }

        // （新版界面构建代码见 UiShell.cs / UiKit.cs）

        // =====================================================================
        // 左侧标签（金币 / 血量 / 攻击力 / 其他 / 自定义）
        // =====================================================================

        // （标签按钮的构建 / 高亮在 UiShell.cs 中，跟着 v7 新界面走）

        private void SlotButton_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;
            Button btn = (Button)sender;
            ScanSlot s = btn.Tag as ScanSlot;
            if (s == null || scanRunning) return;
            ContextMenuStrip menu = new RoundedMenuStrip();
            menu.Font = fBase;
            ToolStripMenuItem miRename = new ToolStripMenuItem(Lang.T("重命名…"));
            miRename.Click += delegate { RenameSlot(s); };
            menu.Items.Add(miRename);
            if (!s.Builtin && slots.Count > 1)
            {
                ToolStripMenuItem miDel = new ToolStripMenuItem(Lang.T("删除此标签"));
                miDel.Click += delegate { DeleteSlot(s); };
                menu.Items.Add(miDel);
            }
            menu.Show(btn, new Point(0, btn.Height));
        }

        private void BtnAddSlot_Click(object sender, EventArgs e)
        {
            if (scanRunning) return;
            if (slots.Count >= MAX_SLOTS)
            {
                UiMessageBox.Show(this, Lang.F("标签最多 {0} 个，先把不用的自定义标签删掉再添加吧。", MAX_SLOTS), Lang.T("提示"));
                return;
            }
            string name = InputDialog.Show(this, Lang.T("添加自定义标签"), Lang.T("给新标签起个名字（例如：经验、蓝量、能量、金币2，最多 8 个字）："), "");
            if (name == null) return;
            for (int i = 0; i < slots.Count; i++)
            {
                if (string.Equals(slots[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    UiMessageBox.Show(this, Lang.F("已经有叫「{0}」的标签了，换个名字吧。", name), Lang.T("提示"));
                    return;
                }
            }
            ScanSlot s = new ScanSlot();
            s.Name = name;
            s.Builtin = false;
            s.ValueText = txtValue.Text;
            s.TypeIndex = cboType.SelectedIndex;
            s.ModeIndex = 0;
            s.InfoText = Lang.T("输入数值后点击「首次扫描」。");
            slots.Add(s);
            RebuildSlotTabs();
            SelectSlot(s);
            lblStatus.Text = Lang.F("已添加自定义标签「{0}」，它会独立保存自己的搜索结果。", name);
        }

        private void RenameSlot(ScanSlot s)
        {
            if (s == null || scanRunning) return;
            string name = InputDialog.Show(this, Lang.T("重命名标签"), Lang.T("标签名称（最多 8 个字）："), s.Name);
            if (name == null || name == s.Name) return;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] != s && string.Equals(slots[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    UiMessageBox.Show(this, Lang.F("已经有叫「{0}」的标签了，换个名字吧。", name), Lang.T("提示"));
                    return;
                }
            }
            s.Name = name;
            RebuildSlotTabs();
            RebuildResultsView();
        }

        private void DeleteSlot(ScanSlot s)
        {
            if (s == null || s.Builtin || slots.Count <= 1 || scanRunning) return;
            bool wasCur = (s == current);
            slots.Remove(s);
            if (wasCur) { current = slots[0]; showAllView = false; }
            RebuildSlotTabs();
            if (wasCur) LoadSlotToUi();
            else UpdateSlotTabStyles();
        }

        private void SlotButton_Click(object sender, EventArgs e)
        {
            ScanSlot s = ((Button)sender).Tag as ScanSlot;
            if (s != null) SelectSlot(s);
        }

        private void SelectSlot(ScanSlot s)
        {
            if (s == null || scanRunning) return;
            HideModifiedPanel();
            if (!showAllView && s == current) return;
            if (!showAllView) SaveUiToSlot();
            showAllView = false;
            current = s;
            LoadSlotToUi();
        }

        /// <summary>按当前语言重建「再次扫描方式」下拉项（顺序必须和 NextScanMode 枚举一致）</summary>
        private void RebuildModeItems(int keepIndex)
        {
            cboMode.BeginUpdate();
            cboMode.Items.Clear();
            cboMode.Items.Add(Lang.T("等于输入的值"));
            cboMode.Items.Add(Lang.T("数值变化了"));
            cboMode.Items.Add(Lang.T("数值没变化"));
            cboMode.Items.Add(Lang.T("数值增加了"));
            cboMode.Items.Add(Lang.T("数值减少了"));
            cboMode.Items.Add(Lang.T("大于输入的值"));
            cboMode.Items.Add(Lang.T("小于输入的值"));
            cboMode.Items.Add(Lang.T("在输入范围内"));
            cboMode.EndUpdate();
            if (keepIndex < 0 || keepIndex >= cboMode.Items.Count) keepIndex = 0;
            cboMode.SelectedIndex = keepIndex;
        }

        /// <summary>选了「在输入范围内」时把数值框拆成一排两格（最小值 至 最大值），其它方式恢复单格</summary>
        private void ToggleBetweenInputs()
        {
            if (txtValue == null || txtValue2 == null || lblValueTo == null) return;
            bool between = cboMode != null && cboMode.SelectedIndex == (int)NextScanMode.Between;
            if (hostValue2 != null) hostValue2.Visible = between;
            lblValueTo.Visible = between;
            LayoutScanCard();
        }

        private void SaveUiToSlot()
        {
            if (current == null) return;
            current.ValueText = txtValue.Text;
            if (txtValue2 != null) current.Value2Text = txtValue2.Text;
            current.TypeIndex = cboType.SelectedIndex;
            current.ModeIndex = cboMode.SelectedIndex;
            current.InfoText = lblScanInfo.Text;
            current.ProgressValue = progressBar.Value;
        }

        private void LoadSlotToUi()
        {
            if (current == null) return;
            txtValue.Text = current.ValueText;
            if (txtValue2 != null) txtValue2.Text = current.Value2Text;
            int ti = current.TypeIndex;
            if (ti < 0 || ti >= cboType.Items.Count) ti = 2;
            cboType.SelectedIndex = ti;
            int mi = current.ModeIndex;
            if (mi < 0 || mi >= cboMode.Items.Count) mi = 0;
            cboMode.SelectedIndex = mi;
            ToggleBetweenInputs();
            int pv = current.ProgressValue;
            if (pv < progressBar.Minimum) pv = progressBar.Minimum;
            if (pv > progressBar.Maximum) pv = progressBar.Maximum;
            progressBar.Value = pv;
            lblScanInfo.Text = current.InfoText ?? "";
            RebuildResultsView();
            UpdateSlotTabStyles();
            UpdateScanButtonState();
        }

        private bool AnySlotHasScan()
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].HasScan) return true;
            return false;
        }

        /// <summary>中间表格直接显示当前标签（或「全部」）的扫描结果；没有扫描结果时保留已恢复的方案地址表</summary>
        private void RebuildResultsView()
        {
            if (!AnySlotHasScan()) return;
            PopulateResultsTable();
        }

        /// <summary>把当前视图的扫描结果直接灌进中间可编辑表格（不再有「加入地址表」这一步）</summary>
        private void PopulateResultsTable()
        {
            CancelInlineEdit();
            lvTable.BeginUpdate();
            suppressCheckEvents = true;
            try
            {
                lock (entries) entries.Clear();
                lvTable.Items.Clear();
                int budget = MAX_SHOW;
                if (showAllView)
                {
                    for (int si = 0; si < slots.Count && budget > 0; si++)
                    {
                        ScanSlot s = slots[si];
                        if (!s.HasScan || s.Addrs == null || s.Vals == null) continue;
                        int show = Math.Min(s.Addrs.Length, budget);
                        for (int i = 0; i < show; i++)
                            AddScanResultRow(s.Addrs[i], s.Vals[i], "", s.ScanKind, -1);
                        budget -= show;
                    }
                }
                else if (current != null && current.HasScan && current.Addrs != null && current.Vals != null)
                {
                    ScanSlot s = current;
                    int show = Math.Min(s.Addrs.Length, MAX_SHOW);
                    for (int i = 0; i < show; i++)
                        AddScanResultRow(s.Addrs[i], s.Vals[i], s.Name, s.ScanKind, s.Builtin ? s.BuiltinKey : -1);
                }
            }
            finally
            {
                suppressCheckEvents = false;
                lvTable.EndUpdate();
                lvTable.Invalidate();
                HideTableHScroll();
            }
        }

        private void AddScanResultRow(long addr, ulong bits, string name, ValueKind kind, int builtinKey)
        {
            TableEntry en = new TableEntry();
            en.Address = addr;
            en.Name = name ?? "";
            en.Kind = kind;
            en.Bits = bits;
            en.Frozen = false;
            en.Stale = false;
            en.BuiltinKey = builtinKey;
            lock (entries) entries.Add(en);
            AddEntryRowCore(en, false);
        }

        private void ClearResultsTable()
        {
            CancelInlineEdit();
            suppressCheckEvents = true;
            lvTable.BeginUpdate();
            try
            {
                lock (entries) entries.Clear();
                lvTable.Items.Clear();
            }
            finally
            {
                suppressCheckEvents = false;
                lvTable.EndUpdate();
                lvTable.Invalidate();
                HideTableHScroll();
            }
        }

        private static void ResetSlotForNewTarget(ScanSlot s)
        {
            s.HasScan = false;
            s.Addrs = null;
            s.Vals = null;
            s.Truncated = false;
            s.LastScanMs = 0;
            s.ProgressValue = 0;
            s.InfoText = Lang.T("已附加，输入数值后点击「首次扫描」。");
        }

        // =====================================================================
        // 进程列表（带图标） / 附加
        // =====================================================================

        private void BtnRefresh_Click(object sender, EventArgs e)
        {
            RefreshProcesses();
        }

        private Icon GetIconForExe(string exePath)
        {
            if (string.IsNullOrEmpty(exePath)) return null;
            Icon ic;
            if (iconCache.TryGetValue(exePath, out ic)) return ic;
            try { ic = Icon.ExtractAssociatedIcon(exePath); }
            catch { ic = null; }
            if (ic != null) iconCache[exePath] = ic;
            return ic;
        }

        private void FillProcIcon(ProcItem it)
        {
            try
            {
                string path = ProcessMemory.GetProcessPath(it.Pid);
                if (!string.IsNullOrEmpty(path)) it.Icon = GetIconForExe(path);
            }
            catch { }
        }

        private void RefreshProcesses()
        {
            suppressProcEvent = true;
            try
            {
                cboProc.BeginUpdate();
                cboProc.Items.Clear();
                List<ProcItem> items = new List<ProcItem>();

                Process[] procs;
                try { procs = Process.GetProcesses(); }
                catch { procs = new Process[0]; }
                string selfName = "";
                try { selfName = Process.GetCurrentProcess().ProcessName; } catch { }

                for (int i = 0; i < procs.Length; i++)
                {
                    Process p = procs[i];
                    try
                    {
                        if (p.Id == 0 || p.Id == 4) continue;
                        string pname = p.ProcessName;
                        // 自己永远不出现在下拉框里；开启「隐藏明显不是游戏的程序」时再把微信 / QQ / N 卡 / 浏览器等过滤掉
                        if (!string.IsNullOrEmpty(selfName) && string.Equals(pname, selfName, StringComparison.OrdinalIgnoreCase)) continue;
                        if (AppSettings.HideNonGames && NonGameFilter.IsNonGame(pname)) continue;
                        IntPtr hwnd = IntPtr.Zero;
                        string title = "";
                        try { hwnd = p.MainWindowHandle; title = p.MainWindowTitle; } catch { }
                        if (chkWindowed.Checked && hwnd == IntPtr.Zero) continue;
                        ProcItem it = new ProcItem();
                        it.Pid = p.Id;
                        it.Display = string.Format("{0}   ·  PID {1}{2}", p.ProcessName, p.Id, string.IsNullOrEmpty(title) ? "" : "   ·  " + title);
                        FillProcIcon(it);
                        items.Add(it);
                    }
                    catch { }
                    p.Dispose();
                }

                items.Sort(delegate(ProcItem a, ProcItem b)
                {
                    int c = string.Compare(a.Display, b.Display, StringComparison.OrdinalIgnoreCase);
                    return c;
                });

                // 顶部先放「★ 最近玩过」的快捷入口（最多 6 个，最新的在最前），选中后自动启动 / 附加
                List<RecentGame> recent = ProfileStore.GetRecent();
                for (int i = 0; i < recent.Count; i++)
                {
                    RecentGame rg = recent[i];
                    if (string.IsNullOrEmpty(rg.ExePath)) continue;
                    ProcItem ri = new ProcItem();
                    ri.Pid = 0;
                    ri.IsRecent = true;
                    ri.ExePath = rg.ExePath;
                    ri.Display = Lang.F("★ 最近：{0}", rg.ExeName);
                    if (File.Exists(rg.ExePath)) ri.Icon = GetIconForExe(rg.ExePath);
                    cboProc.Items.Add(ri);
                }
                for (int i = 0; i < items.Count; i++) cboProc.Items.Add(items[i]);
                SyncProcList();
            }
            finally
            {
                cboProc.EndUpdate();
                suppressProcEvent = false;
            }
        }

        private void CboProc_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= cboProc.Items.Count)
            {
                using (SolidBrush b = new SolidBrush(Ui.Card)) e.Graphics.FillRectangle(b, e.Bounds);
                return;
            }
            ProcItem it = cboProc.Items[e.Index] as ProcItem;
            bool inEdit = (e.State & DrawItemState.ComboBoxEdit) != 0;
            bool selected = ((e.State & DrawItemState.Selected) != 0) && !inEdit;
            Color back = selected ? Ui.Accent : Ui.Card;
            Color fore = selected ? Color.White : TextColor;
            string text = it != null ? it.Display : cboProc.Items[e.Index].ToString();
            ProcessIconHelper.DrawRow(e.Graphics, e.Bounds, it != null ? it.Icon : null, text, cboProc.Font, fore, back);
        }

        private void CboProc_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (suppressProcEvent) return;
            ProcItem item = cboProc.SelectedItem as ProcItem;
            if (item == null) return;
            if (item.IsRecent)
            {
                // 选中「★ 最近玩过」：不当成进程直接附加，而是走「按 exe 路径 启动/查找并附加」流程
                string exe = item.ExePath;
                suppressProcEvent = true;
                cboProc.SelectedIndex = -1;
                suppressProcEvent = false;
                this.BeginInvoke((MethodInvoker)delegate { HandleExePath(exe); });
                return;
            }
            AttachTo(item);
        }

        private void AttachTo(ProcItem item)
        {
            if (scanRunning)
            {
                UiMessageBox.Show(this, Lang.T("正在扫描，请等扫描结束或点击「重置扫描」后再切换进程。"), Lang.T("提示"));
                return;
            }
            try { SaveCurrentProfile(); } catch { }
            CloseTarget();

            ProcessMemory np = ProcessMemory.Open(item.Pid);
            if (np == null)
            {
                int err = ProcessMemory.LastOpenError;
                lblStatus.Text = Lang.F("附加失败：无法打开 {0} (PID {1})，错误码 {2}", item.Display, item.Pid, err);
                UiMessageBox.Show(this,
                    Lang.F("无法附加到「{0}」(PID {1})。\r\n\r\n可能原因：\r\n· 目标进程以更高权限运行（本程序已请求管理员权限，仍失败则说明该进程受保护）\r\n· 目标进程已退出\r\n· 目标为受保护/反作弊进程\r\n\r\nWindows 错误码：{2}", item.Display, item.Pid, err),
                    Lang.T("附加失败"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            pm = np;
            currentExePath = "";
            try { currentExePath = ProcessMemory.GetProcessPath(np.Pid) ?? ""; } catch { currentExePath = ""; }
            scanAbortedByExit = false;
            ResetAllView();
            for (int i = 0; i < slots.Count; i++) ResetSlotForNewTarget(slots[i]);
            current.ProgressValue = 0;
            progressBar.Value = 0;
            lblScanInfo.Text = current.InfoText;
            RebuildResultsView();
            UpdateSlotTabStyles();
            UpdateScanButtonState();
            lblStatus.Text = Lang.F("已附加：{0}   PID {1}   目标位数：{2} 位   模式：读写内存", np.ProcessName, np.Pid, np.IsTarget64Bit ? "64" : "32");
            RefreshHero();
            SetToast(Lang.T("已连接游戏！"), np.ProcessName + "  ·  PID " + np.Pid);

            // 同一个游戏上次保存过的方案（标签设置 + 地址表）自动恢复，并记入「最近玩过」
            if (currentExePath.Length > 0)
            {
                ProfileStore.AddRecent(currentExePath);
                try { RestoreProfileFor(currentExePath); } catch { }
            }
        }

        private void CloseTarget()
        {
            CancelInlineEdit();
            SpeedHack.Detach();
            ResetSpeedStatus();
            lock (entries)
            {
                entries.Clear();
            }
            if (lvTable != null) lvTable.Items.Clear();
            if (pm != null)
            {
                try { pm.Dispose(); } catch { }
                pm = null;
            }
            currentExePath = "";
            UndoHistory.Clear();
            lock (modifiedData) { modifiedData.Clear(); }
            UpdateModifiedBadge();
            RefreshHero();
        }

        // =====================================================================
        // 扫描方案：按游戏自动保存 / 恢复 + 目标退出保护
        // =====================================================================

        /// <summary>把当前标签设置和地址表保存为这个游戏的方案（不保存海量扫描结果）</summary>
        private void SaveCurrentProfile()
        {
            if (pm == null || currentExePath.Length == 0) return;
            SaveUiToSlot();
            ProfileData pd = new ProfileData();
            pd.ExePath = currentExePath;
            for (int i = 0; i < slots.Count; i++)
            {
                ScanSlot s = slots[i];
                ProfileSlot ps = new ProfileSlot();
                ps.BuiltinKey = s.Builtin ? s.BuiltinKey : -1;
                ps.Name = s.Name ?? "";
                ps.Value = s.ValueText ?? "";
                ps.Value2 = s.Value2Text ?? "";
                ps.TypeIndex = s.TypeIndex;
                ps.ModeIndex = s.ModeIndex;
                pd.Slots.Add(ps);
            }
            lock (entries)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    TableEntry en = entries[i];
                    ProfileEntry pe = new ProfileEntry();
                    pe.Address = en.Address;
                    pe.Name = en.Name ?? "";
                    pe.BuiltinKey = en.BuiltinKey;
                    pe.Kind = en.Kind;
                    pe.Note = en.Note ?? "";
                    pd.Entries.Add(pe);
                }
            }
            ProfileStore.SaveProfile(pd);
        }

        /// <summary>附加成功后自动恢复这个游戏上次的方案：旧地址读得到就直接可用，读不到标成 ? 等玩家重新扫描</summary>
        private void RestoreProfileFor(string exePath)
        {
            ProfileData pd = ProfileStore.LoadProfile(exePath);
            if (pd == null) return;

            // 1) 标签：内置标签按位置对上；自定义标签按名字对上（没有就补一个）
            for (int i = 0; i < pd.Slots.Count; i++)
            {
                ProfileSlot ps = pd.Slots[i];
                ScanSlot target = null;
                if (ps.BuiltinKey >= 0 && ps.BuiltinKey < BuiltinSlotKeys.Length)
                {
                    for (int k = 0; k < slots.Count; k++)
                    {
                        if (slots[k].Builtin && slots[k].BuiltinKey == ps.BuiltinKey) { target = slots[k]; break; }
                    }
                }
                else if (!string.IsNullOrEmpty(ps.Name))
                {
                    for (int k = 0; k < slots.Count; k++)
                    {
                        if (!slots[k].Builtin && string.Equals(slots[k].Name, ps.Name, StringComparison.Ordinal)) { target = slots[k]; break; }
                    }
                    if (target == null && slots.Count < MAX_SLOTS)
                    {
                        target = new ScanSlot();
                        target.Builtin = false;
                        target.BuiltinKey = -1;
                        target.Name = ps.Name;
                        target.InfoText = Lang.T("已附加，输入数值后点击「首次扫描」。");
                        slots.Add(target);
                    }
                }
                if (target == null) continue;
                if (!string.IsNullOrEmpty(ps.Value)) target.ValueText = ps.Value;
                if (!string.IsNullOrEmpty(ps.Value2)) target.Value2Text = ps.Value2;
                if (ps.TypeIndex >= 0 && ps.TypeIndex < ValueUtil.AllKinds.Length) target.TypeIndex = ps.TypeIndex;
                if (ps.ModeIndex >= 0 && ps.ModeIndex <= (int)NextScanMode.Between) target.ModeIndex = ps.ModeIndex;
            }
            RebuildSlotTabs();
            LoadSlotToUi();

            // 2) 地址表：逐条试着读一次；读不到的先标为 ?（Stale），不删、不冻结
            int restored = 0, stale = 0;
            for (int i = 0; i < pd.Entries.Count; i++)
            {
                ProfileEntry pe = pd.Entries[i];
                bool dup = false;
                for (int k = 0; k < entries.Count; k++) { if (entries[k].Address == pe.Address) { dup = true; break; } }
                if (dup) continue;
                TableEntry en = new TableEntry();
                en.Address = pe.Address;
                en.BuiltinKey = (pe.BuiltinKey >= 0 && pe.BuiltinKey < BuiltinSlotKeys.Length) ? pe.BuiltinKey : -1;
                en.Name = en.BuiltinKey >= 0 ? Lang.T(BuiltinSlotKeys[en.BuiltinKey]) : (pe.Name ?? "");
                en.Kind = pe.Kind;
                en.Note = pe.Note ?? "";
                en.Frozen = false;
                ulong bits = 0;
                bool ok = false;
                if (pm != null) ok = pm.ReadValue(en.Address, en.Kind, out bits);
                if (ok) { en.Bits = bits; en.Stale = false; restored++; }
                else { en.Bits = 0; en.Stale = true; stale++; }
                lock (entries) { entries.Add(en); }
                AddEntryRowCore(en, false);
                lvTable.Items[lvTable.Items.Count - 1].Selected = false;
            }

            if (pd.Slots.Count > 0 || pd.Entries.Count > 0)
            {
                if (stale > 0)
                    lblStatus.Text = Lang.F("已恢复上次的方案：{0} 条地址可用，{1} 条旧地址可能已失效（显示为 ?，重新扫描一次即可）。", restored, stale);
                else if (pd.Entries.Count > 0)
                    lblStatus.Text = Lang.F("已恢复上次的方案：{0} 条地址。", restored);
            }
        }

        /// <summary>目标进程退出：停止变速 / 冻结，保存方案并提示玩家重新打开后继续</summary>
        private void HandleTargetExited()
        {
            if (pm == null) return;
            string gameName = "";
            try { gameName = pm.ProcessName; } catch { }
            if (scanRunning)
            {
                scanAbortedByExit = true;
                if (scanProgress != null) scanProgress.Cancel = true;
            }
            try { SaveCurrentProfile(); } catch { }
            CloseTarget();
            for (int i = 0; i < slots.Count; i++)
            {
                slots[i].HasScan = false;
                slots[i].Addrs = null;
                slots[i].Vals = null;
                slots[i].Truncated = false;
                slots[i].ProgressValue = 0;
                slots[i].InfoText = Lang.T("输入数值后点击「首次扫描」。");
            }
            progressBar.Value = 0;
            lblScanInfo.Text = current != null ? current.InfoText : "";
            RebuildResultsView();
            UpdateSlotTabStyles();
            UpdateScanButtonState();
            RefreshSpeedStatusText();
            RefreshHero();
            ResetToastDefault();
            lblStatus.Text = Lang.F("游戏「{0}」已退出：已自动停止变速和冻结，并保存了方案。重新打开后重新选择它即可恢复。", gameName);
            UiMessageBox.Show(this,
                Lang.F("检测到游戏「{0}」已经退出：\r\n\r\n· 已自动停止变速和数值冻结\r\n· 刚才的标签设置和地址表已经保存好\r\n\r\n重新打开游戏后，在顶部下拉框里选择它（或选「★ 最近」），就会自动恢复上次的方案。", gameName),
                Lang.T("游戏已退出"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ResetSpeedStatus()
        {
            speedActive = false;
            if (lblSpeedStatus == null) return;
            lblSpeedStatus.ForeColor = SubText;
            lblSpeedStatus.Text = Lang.T("未开启（附加进程后可用）");
        }

        // =====================================================================
        // 拖入 exe / 文件夹 自动识别进程
        // =====================================================================

        private void MainForm_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            else e.Effect = DragDropEffects.None;
        }

        private void MainForm_DragDrop(object sender, DragEventArgs e)
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            HandleDroppedPath(files[0]);
        }

        private void BtnPickExe_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = Lang.T("选择游戏程序");
                dlg.Filter = Lang.T("可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*");
                dlg.CheckFileExists = true;
                if (dlg.ShowDialog(this) == DialogResult.OK) HandleExePath(dlg.FileName);
            }
        }

        /// <summary>统一入口：拖入 / 选择 / 命令行传入的路径（exe 或文件夹）</summary>
        private void HandleDroppedPath(string path)
        {
            try
            {
                CloseProcPanel();
                if (Directory.Exists(path)) { HandleFolderPath(path); return; }
                if (File.Exists(path))
                {
                    string ext = Path.GetExtension(path);
                    if (string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase)) { HandleExePath(path); return; }
                    UiMessageBox.Show(this, Lang.T("请拖入游戏 exe 文件，或游戏所在的文件夹。"), Lang.T("提示"));
                    return;
                }
                UiMessageBox.Show(this, Lang.F("找不到这个路径：\r\n{0}", path), Lang.T("提示"));
            }
            catch (Exception ex)
            {
                UiMessageBox.Show(this, Lang.F("处理路径时出错：{0}", ex.Message), Lang.T("提示"));
            }
        }

        private static bool SamePath(string a, string b)
        {
            if (a == null || b == null) return false;
            return string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }

        private List<ProcItem> FindProcessesByImage(Func<string, bool> matcher)
        {
            List<ProcItem> list = new List<ProcItem>();
            Process[] procs;
            try { procs = Process.GetProcesses(); }
            catch { return list; }
            int selfPid = Process.GetCurrentProcess().Id;
            for (int i = 0; i < procs.Length; i++)
            {
                Process p = procs[i];
                try
                {
                    if (p.Id == 0 || p.Id == 4 || p.Id == selfPid) continue;
                    string img = ProcessMemory.GetProcessPath(p.Id);
                    if (img == null || !matcher(img)) continue;
                    string title = "";
                    try { title = p.MainWindowTitle; } catch { }
                    ProcItem it = new ProcItem();
                    it.Pid = p.Id;
                    it.Display = string.Format("{0}   ·  PID {1}{2}", p.ProcessName, p.Id, string.IsNullOrEmpty(title) ? "" : "   ·  " + title);
                    it.Icon = GetIconForExe(img);
                    list.Add(it);
                }
                catch { }
                p.Dispose();
            }
            return list;
        }

        private void HandleExePath(string exePath)
        {
            HandleExePath(exePath, false);
        }

        private void HandleExePath(string exePath, bool autoDetected)
        {
            if (!File.Exists(exePath))
            {
                UiMessageBox.Show(this, Lang.F("找不到这个游戏文件（可能被移动或删除了）：\r\n{0}\r\n\r\n请重新点「选择游戏 exe…」或把新的 exe 拖进来。", exePath), Lang.T("提示"));
                return;
            }
            string full = Path.GetFullPath(exePath);
            List<ProcItem> matches = FindProcessesByImage(delegate(string img) { return SamePath(img, full); });

            if (matches.Count == 0)
            {
                string prompt = autoDetected
                    ? Lang.F("已自动识别到游戏主程序：\r\n{0}\r\n\r\n现在启动它并自动附加吗？", full)
                    : Lang.F("没有发现正在运行的进程：\r\n{0}\r\n\r\n现在启动它并自动附加吗？", full);
                DialogResult r = UiMessageBox.Show(this, prompt,
                    Lang.T("启动并附加"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return;

                // 记录启动前这个文件夹里已经在跑的进程，启动后只认新冒出来的进程
                string folderPrefix = "";
                try { folderPrefix = Path.GetDirectoryName(full).TrimEnd('\\') + "\\"; } catch { }
                List<int> oldFolderPids = new List<int>();
                if (folderPrefix.Length > 1)
                {
                    try
                    {
                        List<ProcItem> olds = FindProcessesByImage(delegate(string img)
                        {
                            return img.StartsWith(folderPrefix, StringComparison.OrdinalIgnoreCase);
                        });
                        for (int oi = 0; oi < olds.Count; oi++) oldFolderPids.Add(olds[oi].Pid);
                    }
                    catch { }
                }

                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(full);
                    psi.WorkingDirectory = Path.GetDirectoryName(full);
                    Process.Start(psi);
                }
                catch (Exception ex)
                {
                    UiMessageBox.Show(this, Lang.F("启动失败：{0}", ex.Message), Lang.T("提示"));
                    return;
                }

                // 有些游戏由启动器再拉起同目录/子目录里的真正主程序，所以除了精确匹配 exe 路径，
                // 也接受启动后在同一游戏文件夹里新出现的进程。
                Func<List<ProcItem>> poll = delegate
                {
                    List<ProcItem> m = FindProcessesByImage(delegate(string img) { return SamePath(img, full); });
                    if (m.Count > 0) return m;
                    if (folderPrefix.Length <= 1) return m;
                    List<ProcItem> inside = FindProcessesByImage(delegate(string img)
                    {
                        return img.StartsWith(folderPrefix, StringComparison.OrdinalIgnoreCase);
                    });
                    List<ProcItem> fresh = new List<ProcItem>();
                    for (int k = 0; k < inside.Count; k++)
                    {
                        bool wasOld = false;
                        for (int oi = 0; oi < oldFolderPids.Count; oi++)
                            if (oldFolderPids[oi] == inside[k].Pid) { wasOld = true; break; }
                        if (!wasOld) fresh.Add(inside[k]);
                    }
                    return fresh;
                };

                UseWaitCursor = true;
                DateTime deadline = DateTime.Now.AddSeconds(12);
                while (DateTime.Now < deadline)
                {
                    Application.DoEvents();
                    Thread.Sleep(150);
                    matches = poll();
                    if (matches.Count > 0) break;
                }
                UseWaitCursor = false;

                if (matches.Count == 0)
                {
                    UiMessageBox.Show(this, Lang.T("已尝试启动，但 12 秒内没等到对应进程。\r\n请等游戏完全启动后在顶部下拉框里选择它。"), Lang.T("提示"));
                    return;
                }
                // 给游戏一点初始化时间再附加
                DateTime settle = DateTime.Now.AddMilliseconds(800);
                while (DateTime.Now < settle) { Application.DoEvents(); Thread.Sleep(60); }
            }

            AttachToPid(matches[0].Pid, matches[0].Display);
        }

        private void HandleFolderPath(string folder)
        {
            string fullDir = Path.GetFullPath(folder).TrimEnd('\\');
            string rootDrive = "";
            try { rootDrive = Path.GetPathRoot(fullDir); } catch { }
            if (!string.IsNullOrEmpty(rootDrive) && string.Equals(fullDir, rootDrive.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                UiMessageBox.Show(this, Lang.T("请拖入游戏所在的文件夹，不要拖入整个磁盘。"), Lang.T("提示"));
                return;
            }
            string prefix = fullDir + "\\";
            List<ProcItem> matches = FindProcessesByImage(delegate(string img)
            {
                return img.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
            });

            if (matches.Count == 0)
            {
                // 没有正在运行的进程：在文件夹里自动识别可能的主程序
                List<ProcItem> candidates;
                UseWaitCursor = true;
                try
                {
                    Application.DoEvents();
                    candidates = GameExeLocator.FindCandidates(fullDir);
                }
                finally { UseWaitCursor = false; }

                if (candidates == null || candidates.Count == 0)
                {
                    UiMessageBox.Show(this,
                        Lang.F("这个文件夹里没有发现正在运行的进程，也没有找到可以启动的游戏程序：\r\n{0}\r\n\r\n请先启动游戏再拖文件夹，或者直接把游戏的 exe 文件拖进来。", fullDir),
                        Lang.T("提示"));
                    return;
                }
                if (candidates.Count == 1)
                {
                    HandleExePath(candidates[0].ExePath, true);
                    return;
                }
                ProcItem pick = PickProcessDialog.Show(this, candidates, Lang.T("选择游戏主程序"), Lang.T("启动并附加"));
                if (pick != null) HandleExePath(pick.ExePath, true);
                return;
            }
            if (matches.Count == 1)
            {
                AttachToPid(matches[0].Pid, matches[0].Display);
                return;
            }
            ProcItem one = PickProcessDialog.Show(this, matches);
            if (one != null) AttachToPid(one.Pid, one.Display);
        }

        /// <summary>让某个容器（比如进程选择弹层）及其所有子控件都能接收拖入的 exe / 文件夹</summary>
        private void EnableFileDrop(Control root)
        {
            if (root == null) return;
            root.AllowDrop = true;
            root.DragEnter -= MainForm_DragEnter;
            root.DragEnter += MainForm_DragEnter;
            root.DragDrop -= MainForm_DragDrop;
            root.DragDrop += MainForm_DragDrop;
            for (int i = 0; i < root.Controls.Count; i++) EnableFileDrop(root.Controls[i]);
        }

        /// <summary>按 PID 附加：同步下拉框选中项后再走正常附加流程</summary>
        private void AttachToPid(int pid, string display)
        {
            if (scanRunning)
            {
                UiMessageBox.Show(this, Lang.T("正在扫描，请等扫描结束或点击「重置扫描」后再切换进程。"), Lang.T("提示"));
                return;
            }
            suppressProcEvent = true;
            try
            {
                int idx = -1;
                for (int i = 0; i < cboProc.Items.Count; i++)
                {
                    ProcItem pi = (ProcItem)cboProc.Items[i];
                    if (pi.Pid == pid) { idx = i; break; }
                }
                if (idx < 0)
                {
                    ProcItem ni = new ProcItem();
                    ni.Pid = pid;
                    ni.Display = display;
                    FillProcIcon(ni);
                    cboProc.Items.Add(ni);
                    idx = cboProc.Items.Count - 1;
                }
                cboProc.SelectedIndex = idx;
            }
            finally
            {
                suppressProcEvent = false;
            }
            ProcItem item = cboProc.SelectedItem as ProcItem;
            if (item != null) AttachTo(item);
        }

        // =====================================================================
        // 游戏变速（Speedhack）
        // =====================================================================

        private void TrkSpeed_ValueChanged(object sender, EventArgs e)
        {
            double f = SpeedUtil.FactorFromSlider(trkSpeed.Value);
            if (lblSpeedValue != null) lblSpeedValue.Text = SpeedUtil.Format(f);
            if (!syncingSpeed && miniBar != null && !miniBar.IsDisposed) miniBar.SyncFromMain(trkSpeed.Value);
        }

        internal int SpeedSliderValue
        {
            get { return trkSpeed != null ? trkSpeed.Value : SpeedUtil.SliderFromFactor(2.0); }
        }

        private double CurrentSpeedFactor()
        {
            return SpeedUtil.FactorFromSlider(trkSpeed != null ? trkSpeed.Value : SpeedUtil.SliderFromFactor(2.0));
        }

        private void BtnSpeedApply_Click(object sender, EventArgs e)
        {
            ApplySpeedFactor(CurrentSpeedFactor());
        }

        private void ApplySpeedFactor(double factor)
        {
            if (pm == null)
            {
                IWin32Window owner = (miniBar != null && miniBar.Visible) ? (IWin32Window)miniBar : (IWin32Window)this;
                UiMessageBox.Show(owner, Lang.T("请先附加目标进程（拖入游戏 exe / 文件夹，或在上方下拉框选择）。"), Lang.T("提示"));
                return;
            }

            btnSpeedApply.Enabled = false;
            try
            {
                string err = SpeedHack.Apply(pm, SpeedHack.DefaultDllPath(), factor);
                if (err != null)
                {
                    lblSpeedStatus.ForeColor = Color.FromArgb(0xC0, 0x39, 0x2B);
                    lblSpeedStatus.Text = Lang.T("开启失败");
                    UiMessageBox.Show(this, Lang.T(err), Lang.T("变速失败"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                speedActive = true;
                lastSpeedFactor = factor;
                lblSpeedStatus.ForeColor = Accent;
                lblSpeedStatus.Text = Lang.F("已开启：{0:0.##}x（PID {1}）", factor, pm.Pid);
            }
            finally
            {
                btnSpeedApply.Enabled = true;
            }
        }

        private void BtnSpeedReset_Click(object sender, EventArgs e)
        {
            ResetSpeedFactor();
        }

        private void ResetSpeedFactor()
        {
            if (!SpeedHack.IsInjected)
            {
                speedActive = false;
                lblSpeedStatus.ForeColor = SubText;
                lblSpeedStatus.Text = Lang.T("尚未开启变速");
                return;
            }
            SpeedHack.Disable();
            speedActive = false;
            lblSpeedStatus.ForeColor = SubText;
            lblSpeedStatus.Text = Lang.T("已恢复正常速度（1.0x）");
        }

        // =====================================================================
        // 扫描
        // =====================================================================

        private ValueKind CurrentKind()
        {
            int idx = cboType.SelectedIndex;
            if (idx < 0 || idx >= ValueUtil.AllKinds.Length) idx = 2;
            return ValueUtil.AllKinds[idx];
        }

        private void SetBusy(bool busy)
        {
            btnFirst.Enabled = !busy;
            btnReset.Enabled = !busy;
            cboType.Enabled = !busy;
            cboProc.Enabled = !busy;
            btnRefresh.Enabled = !busy;
            btnPickExe.Enabled = !busy;
            btnSaveFinder.Enabled = !busy;
            for (int i = 0; i < slotButtons.Count; i++) slotButtons[i].Enabled = !busy;
            UpdateScanButtonState();
        }

        /// <summary>合并后的扫描按钮：还没扫描结果时显示「首次扫描」，扫过一次后变成「再次扫描」，重置后回到「首次扫描」</summary>
        private void UpdateScanButtonState()
        {
            bool has = current != null && current.HasScan;
            if (btnFirst != null)
            {
                string want = has ? Lang.T("再次扫描") : Lang.T("首次扫描");
                if (btnFirst.Text != want) btnFirst.Text = want;
                bool canScan = !scanRunning;
                if (btnFirst.Enabled != canScan) btnFirst.Enabled = canScan;
            }
            if (cboMode != null) cboMode.Enabled = !scanRunning && has;
            if (btnReset != null && btnReset.Enabled != !scanRunning) btnReset.Enabled = !scanRunning;
            if (cboType != null && cboType.Enabled != !scanRunning) cboType.Enabled = !scanRunning;
            SyncModeButtonText();
        }

        /// <summary>合并后的扫描按钮点击：没扫过就做首次扫描，扫过了就是再次扫描（重置后自动回到首次）</summary>
        private void BtnScan_Click(object sender, EventArgs e)
        {
            if (scanRunning) return;
            bool has = current != null && current.HasScan && current.Addrs != null;
            if (has) StartNextScan();
            else StartFirstScan();
        }

        private void StartFirstScan()
        {
            if (scanRunning) return;
            if (pm == null)
            {
                UiMessageBox.Show(this, Lang.T("请先在上方选择目标进程并完成附加。"), Lang.T("提示"));
                return;
            }
            ValueKind kind = CurrentKind();
            ulong bits;
            if (!ValueUtil.TryParse(kind, txtValue.Text, out bits))
            {
                UiMessageBox.Show(this, Lang.F("数值格式不正确，请检查输入（当前类型：{0}）。", Lang.T(ValueUtil.DisplayName(kind))), Lang.T("提示"));
                return;
            }

            current.ScanKind = kind;
            current.ValueText = txtValue.Text;
            byte[] pattern = ValueUtil.BitsToBytes(kind, bits);
            scanProgress = new ScanProgress();
            scanningFirst = true;
            pendingDone = false;
            pendingError = null;
            pendingIsFirst = true;
            pendingTruncated = false;
            pendingMs = 0;
            scanRunning = true;
            current.LastScanMs = 0;
            SetBusy(true);
            progressBar.Value = 0;
            lblScanInfo.Text = Lang.T("正在扫描…");

            ProcessMemory target = pm;
            Thread t = new Thread(delegate()
            {
                try
                {
                    Stopwatch sw = Stopwatch.StartNew();
                    bool trunc;
                    long[] res = MemoryScanner.FirstScan(target, pattern, pattern.Length, scanProgress, out trunc);
                    ulong[] vals = new ulong[res.Length];
                    for (int i = 0; i < vals.Length; i++) vals[i] = bits;
                    sw.Stop();
                    pendingAddrs = res;
                    pendingVals = vals;
                    pendingTruncated = trunc;
                    pendingMs = sw.ElapsedMilliseconds;
                }
                catch (Exception ex)
                {
                    pendingError = ex.Message;
                }
                pendingDone = true;
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.AboveNormal;
            t.Start();
        }

        private void StartNextScan()
        {
            if (scanRunning) return;
            if (pm == null)
            {
                UiMessageBox.Show(this, Lang.T("请先附加目标进程。"), Lang.T("提示"));
                return;
            }
            ScanSlot cur = current;
            if (!cur.HasScan || cur.Addrs == null)
            {
                UiMessageBox.Show(this, Lang.F("「{0}」还没有扫描结果，请先执行一次「首次扫描」。", cur.Name), Lang.T("提示"));
                return;
            }

            ValueKind kind = cur.ScanKind;
            int modeIdx = cboMode.SelectedIndex;
            if (modeIdx < 0) modeIdx = 0;
            NextScanMode mode = (NextScanMode)modeIdx;
            ulong targetBits = 0;
            ulong targetBits2 = 0;
            bool needOne = (mode == NextScanMode.Equal || mode == NextScanMode.Greater || mode == NextScanMode.Less);
            if (needOne)
            {
                if (!ValueUtil.TryParse(kind, txtValue.Text, out targetBits))
                {
                    UiMessageBox.Show(this, Lang.T("请输入要比较的数值（当前值或筛选条件）。"), Lang.T("提示"));
                    return;
                }
            }
            else if (mode == NextScanMode.Between)
            {
                ulong lo, hi;
                if (!ValueUtil.TryParse(kind, txtValue.Text, out lo) || !ValueUtil.TryParse(kind, txtValue2.Text, out hi))
                {
                    UiMessageBox.Show(this, Lang.T("「在输入范围内」需要两个数值：左边填最小值，右边填最大值。"), Lang.T("提示"));
                    return;
                }
                // 如果用户把大小写反了，自动对调，避免白扫一次
                if (ValueUtil.Compare(kind, lo, hi) > 0) { ulong swapTmp = lo; lo = hi; hi = swapTmp; }
                targetBits = lo;
                targetBits2 = hi;
            }
            cur.ModeIndex = modeIdx;
            cur.ValueText = txtValue.Text;
            if (txtValue2 != null) cur.Value2Text = txtValue2.Text;

            scanProgress = new ScanProgress();
            scanningFirst = false;
            pendingDone = false;
            pendingError = null;
            pendingIsFirst = false;
            pendingMs = 0;
            scanRunning = true;
            SetBusy(true);
            progressBar.Value = 0;
            lblScanInfo.Text = Lang.T("正在筛选…");

            ProcessMemory target = pm;
            long[] addrs = cur.Addrs;
            ulong[] prev = cur.Vals;
            Thread t = new Thread(delegate()
            {
                try
                {
                    Stopwatch sw = Stopwatch.StartNew();
                    long[] na;
                    ulong[] nv;
                    MemoryScanner.NextScan(target, addrs, prev, kind, mode, targetBits, targetBits2, scanProgress, out na, out nv);
                    sw.Stop();
                    pendingAddrs = na;
                    pendingVals = nv;
                    pendingMs = sw.ElapsedMilliseconds;
                }
                catch (Exception ex)
                {
                    pendingError = ex.Message;
                }
                pendingDone = true;
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.AboveNormal;
            t.Start();
        }

        private void BtnReset_Click(object sender, EventArgs e)
        {
            if (scanRunning || current == null) return;
            string resetInfo = Lang.T("已重置扫描结果，点「首次扫描」重新开始。");
            if (showAllView)
            {
                // 「全部」视图下重置，清空所有分类的扫描结果
                for (int i = 0; i < slots.Count; i++)
                {
                    ScanSlot s = slots[i];
                    s.HasScan = false;
                    s.Addrs = null;
                    s.Vals = null;
                    s.Truncated = false;
                    s.ProgressValue = 0;
                    s.InfoText = resetInfo;
                }
            }
            else
            {
                current.HasScan = false;
                current.Addrs = null;
                current.Vals = null;
                current.Truncated = false;
                current.ProgressValue = 0;
                current.InfoText = resetInfo;
            }
            progressBar.Value = 0;
            PopulateResultsTable();
            lblScanInfo.Text = resetInfo;
            UpdateScanButtonState();
        }

        private void UiTimer_Tick(object sender, EventArgs e)
        {
            // 目标进程退出检测：停止变速 / 冻结、保存方案、提示重新附加
            ProcessMemory alive = pm;
            if (alive != null && !alive.IsAlive)
            {
                HandleTargetExited();
                return;
            }

            if (scanRunning && scanProgress != null)
            {
                long total = scanProgress.BytesTotal;
                long done = scanProgress.BytesDone;
                if (total > 0)
                {
                    int v = (int)(done * 1000L / total);
                    if (v < 0) v = 0;
                    if (v > 1000) v = 1000;
                    progressBar.Value = v;
                    if (scanningFirst)
                        lblScanInfo.Text = Lang.F("正在扫描内存…  {0:0.0} / {1:0.0} MB", done / 1048576.0, total / 1048576.0);
                    else
                        lblScanInfo.Text = Lang.F("正在筛选地址…  {0:N0} / {1:N0}", done, total);
                }
            }

            if (pendingDone)
            {
                pendingDone = false;
                scanRunning = false;
                SetBusy(false);
                FinishScan();
            }

            RefreshTableValues();

            if (btnUndo != null)
            {
                bool canUndo = UndoHistory.Count > 0 && pm != null;
                if (btnUndo.Enabled != canUndo) btnUndo.Enabled = canUndo;
            }
        }

        private void FinishScan()
        {
            ScanSlot cur = current;
            if (scanAbortedByExit)
            {
                // 扫描途中游戏退出了：不覆盖当前标签里原有的结果
                scanAbortedByExit = false;
                pendingError = null;
                if (lblScanInfo != null) lblScanInfo.Text = cur != null ? (cur.InfoText ?? "") : "";
                UpdateScanButtonState();
                return;
            }
            if (pendingError != null)
            {
                string msg = Lang.F("扫描出错：{0}", pendingError);
                lblScanInfo.Text = cur != null && cur.HasScan ? msg + Lang.T("\n（已保留上一次的扫描结果）") : msg;
                if (cur != null && !cur.HasScan) cur.InfoText = msg;
                UpdateScanButtonState();
                return;
            }
            long[] addrs = pendingAddrs;
            ulong[] vals = pendingVals;
            if (addrs == null) { addrs = new long[0]; vals = new ulong[0]; }
            cur.Addrs = addrs;
            cur.Vals = vals;
            if (pendingIsFirst) cur.HasScan = true;
            cur.Truncated = pendingTruncated;
            cur.LastScanMs = pendingMs;

            PopulateResultsTable();
            int show = Math.Min(addrs.Length, MAX_SHOW);
            string info = ComposeScanInfo(cur, addrs.Length, show);
            lblScanInfo.Text = info;
            cur.InfoText = info;
            UpdateScanButtonState();
        }

        private static string ComposeScanInfo(ScanSlot cur, long count, int show)
        {
            string info = Lang.F("找到 {0:N0} 个地址（用时 {1:0.00} 秒）", count, cur.LastScanMs / 1000.0);
            if (count == 0) info += Lang.T("\n没有匹配的结果，可以重置后换一个数值或类型再试。");
            if (count > show) info += Lang.F("\n结果太多，列表只显示前 {0:N0} 条；请继续「再次扫描」缩小范围。", show);
            if (cur.Truncated) info += Lang.T("\n结果数量达到上限已截断，请换更有特征的数值。");
            return info;
        }

        private static string FormatAddress(long addr)
        {
            return "0x" + addr.ToString("X");
        }

        private static string ShortTypeName(ValueKind k)
        {
            switch (k)
            {
                case ValueKind.Byte: return Lang.T("字节");
                case ValueKind.Int16: return Lang.T("2字节");
                case ValueKind.Int32: return Lang.T("4字节");
                case ValueKind.Int64: return Lang.T("8字节");
                case ValueKind.Float: return "float";
                default: return "double";
            }
        }

        // =====================================================================
        // 扫描结果 -> 地址表
        // =====================================================================

        private void LvResults_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            AddSelectedResults();
        }

        private void BtnAddSelected_Click(object sender, EventArgs e)
        {
            AddSelectedResults();
        }

        private void AddSelectedResults()
        {
            if (pm == null || current == null) return;
            if (!showAllView && !current.HasScan) return;
            if (lvResults.SelectedItems.Count == 0) return;
            for (int i = 0; i < lvResults.SelectedItems.Count; i++)
            {
                long addr = (long)lvResults.SelectedItems[i].Tag;
                ScanSlot src = showAllView ? FindSlotForAddress(addr) : current;
                if (src == null) continue;
                AddAddressToTable(addr, src);
            }
        }

        private void AddAddressToTable(long addr)
        {
            AddAddressToTable(addr, current);
        }

        private void AddAddressToTable(long addr, ScanSlot src)
        {
            if (src == null) return;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Address == addr)
                {
                    if (i < lvTable.Items.Count) lvTable.Items[i].Selected = true;
                    return;
                }
            }
            ulong bits = 0;
            if (pm != null) pm.ReadValue(addr, src.ScanKind, out bits);

            TableEntry en = new TableEntry();
            en.Address = addr;
            en.Name = src.Name;
            en.Kind = src.ScanKind;
            en.Bits = bits;
            en.Frozen = false;
            en.BuiltinKey = src.Builtin ? src.BuiltinKey : -1;

            lock (entries)
            {
                entries.Add(en);
            }
            AddEntryRow(en);
        }

        private void AddEntryRow(TableEntry en)
        {
            AddEntryRowCore(en, true);
        }

        private void AddEntryRowCore(TableEntry en, bool select)
        {
            ListViewItem it = new ListViewItem(FormatAddress(en.Address));
            it.SubItems.Add(en.Name ?? "");
            it.SubItems.Add(ShortTypeName(en.Kind));
            it.SubItems.Add(en.Stale ? "?" : ValueUtil.BitsToString(en.Kind, en.Bits));
            it.SubItems.Add(en.Frozen ? LockGlyph : UnlockGlyph);
            it.UseItemStyleForSubItems = false;
            it.SubItems[0].ForeColor = TextColor;
            it.SubItems[1].ForeColor = Accent;
            it.SubItems[2].ForeColor = SubText;
            it.SubItems[3].ForeColor = en.Stale ? LockIdleColor : TextColor;
            it.SubItems[4].ForeColor = en.Frozen ? Accent : LockIdleColor;
            for (int i = 0; i < it.SubItems.Count; i++) it.SubItems[i].Font = fBase;
            it.SubItems[4].Font = fLock;
            it.ToolTipText = string.IsNullOrEmpty(en.Note) ? "" : en.Note;
            it.Tag = en;
            if (select) lvTable.SelectedItems.Clear();
            bool oldSuppress = suppressCheckEvents;
            suppressCheckEvents = true;
            try
            {
                lvTable.Items.Add(it);
                it.Checked = false;
            }
            finally { suppressCheckEvents = oldSuppress; }
            if (select)
            {
                it.Selected = true;
                it.EnsureVisible();
            }
        }

        // =====================================================================
        // 地址表操作：改写 / 小锁冻结 / 双击原地改值 / 移除 / 定时刷新
        // =====================================================================

        private void RefreshTableValues()
        {
            ProcessMemory target = pm;
            int n = lvTable.Items.Count;
            if (n == 0) return;
            lock (entries)
            {
                if (entries.Count != n) return;
                for (int i = 0; i < n; i++)
                {
                    TableEntry en = entries[i];
                    if (!en.Frozen && target != null)
                    {
                        ulong b;
                        if (target.ReadValue(en.Address, en.Kind, out b))
                        {
                            en.Bits = b;
                            en.Stale = false;
                        }
                    }
                    ListViewItem it = lvTable.Items[i];
                    if (!(i == inlineRow && inlineCol == 3))
                    {
                        string vs = en.Stale ? "?" : ValueUtil.BitsToString(en.Kind, en.Bits);
                        if (it.SubItems[3].Text != vs)
                        {
                            it.SubItems[3].Text = vs;
                            it.SubItems[3].ForeColor = en.Stale ? LockIdleColor : TextColor;
                        }
                    }
                    string st = en.Frozen ? LockGlyph : UnlockGlyph;
                    if (it.SubItems[4].Text != st)
                    {
                        it.SubItems[4].Text = st;
                        it.SubItems[4].ForeColor = en.Frozen ? Accent : LockIdleColor;
                    }
                }
            }
        }

        private bool IsLockCell(ListViewHitTestInfo hi, int clientX)
        {
            if (hi.SubItem == hi.Item.SubItems[LOCK_COL]) return true;
            Rectangle rb = hi.Item.Bounds;
            int lx = rb.Left;
            for (int c = 0; c < LOCK_COL; c++) lx += lvTable.Columns[c].Width;
            return clientX >= lx;
        }

        private bool IsValueCell(ListViewHitTestInfo hi, int clientX)
        {
            if (hi.Item == null || hi.Item.SubItems.Count <= 3) return false;
            if (hi.SubItem == hi.Item.SubItems[3]) return true;
            Rectangle rb = hi.Item.Bounds;
            int x = rb.Left;
            for (int c = 0; c < 3; c++) x += lvTable.Columns[c].Width;
            return clientX >= x && clientX < x + lvTable.Columns[3].Width;
        }

        private bool IsNameCell(ListViewHitTestInfo hi, int clientX)
        {
            if (hi.Item == null || hi.Item.SubItems.Count <= 1) return false;
            if (hi.SubItem == hi.Item.SubItems[1]) return true;
            Rectangle rb = hi.Item.Bounds;
            int x = rb.Left + lvTable.Columns[0].Width;
            return clientX >= x && clientX < x + lvTable.Columns[1].Width;
        }

        private bool IsCheckCell(ListViewHitTestInfo hi, int clientX)
        {
            if (hi.Item == null || hi.Item.SubItems.Count == 0) return false;
            if (hi.SubItem != hi.Item.SubItems[0]) return false;
            int cx = clientX - hi.Item.Bounds.Left;
            return cx >= 0 && cx <= 36;
        }

        /// <summary>双击结果行（非数值格）：只把这一条记进「已改数据」，不跳转、不收起表格</summary>
        private void AddRowToModified(int row)
        {
            if (row < 0 || row >= lvTable.Items.Count) return;
            ListViewItem it = lvTable.Items[row];
            TableEntry en = it.Tag as TableEntry;
            if (en == null) return;
            if (pm != null)
            {
                ulong live;
                if (pm.ReadValue(en.Address, en.Kind, out live))
                {
                    en.Bits = live;
                    en.Stale = false;
                    it.SubItems[3].Text = ValueUtil.BitsToString(en.Kind, live);
                }
            }
            AddToModified(en);
            if (!it.Checked)
            {
                bool old = suppressCheckEvents;
                suppressCheckEvents = true;
                try { it.Checked = true; }
                finally { suppressCheckEvents = old; }
            }
            lvTable.Invalidate(it.Bounds);
            lblStatus.Text = Lang.F("已把「{0}」(@{1}) 记入「已改数据」。", en.Name, FormatAddress(en.Address));
            SetToast(Lang.T("已加入已改数据"), Lang.F("「{0}」的值是 {1}", en.Name, ValueUtil.BitsToString(en.Kind, en.Bits)));
        }

        /// <summary>表格鼠标按下：点小锁 = 冻结/解冻；点当前值 = 原地直接改；双击其他格子 = 记入已改数据</summary>
        private void LvTable_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                pendingValueRow = -1;
                pendingNameRow = -1;
                // 右键：如果点在未选中的行上，先把它选中，再弹出右键菜单（从地址表移除 / 冻结解冻）
                if (inlineRow >= 0) CommitInlineEdit(true);
                ListViewHitTestInfo rh = lvTable.HitTest(e.X, e.Y);
                if (rh.Item != null && !rh.Item.Selected)
                {
                    lvTable.SelectedItems.Clear();
                    rh.Item.Selected = true;
                    rh.Item.Focused = true;
                }
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            ListViewHitTestInfo hi = lvTable.HitTest(e.X, e.Y);
            if (hi.Item == null)
            {
                pendingValueRow = -1;
                pendingNameRow = -1;
                if (inlineRow >= 0) CommitInlineEdit(true);
                return;
            }
            int row = hi.Item.Index;
            if (IsLockCell(hi, e.X))
            {
                pendingValueRow = -1;
                pendingNameRow = -1;
                if (e.Clicks == 1) ToggleFreeze(row);
                return;
            }
            if (IsCheckCell(hi, e.X))
            {
                pendingValueRow = -1;
                pendingNameRow = -1;
                // 交给自带的勾选框状态处理，ItemChecked 会把这一条收进「已改数据」
                return;
            }
            if (IsValueCell(hi, e.X))
            {
                // 先记下格子，等鼠标松开（MouseUp）再打开输入框；否则一松手 ListView 抢回焦点会把输入框立刻提交关掉
                if (inlineRow >= 0 && (inlineRow != row || inlineCol != 3)) CommitInlineEdit(true);
                pendingValueRow = row;
                pendingNameRow = -1;
                return;
            }
            if (IsNameCell(hi, e.X))
            {
                // 单击名称格就能直接输入名字（和改数值一样，等 MouseUp 后再打开输入框）
                if (inlineRow >= 0 && (inlineRow != row || inlineCol != 1)) CommitInlineEdit(true);
                pendingNameRow = row;
                pendingValueRow = -1;
                return;
            }
            pendingValueRow = -1;
            pendingNameRow = -1;
            if (e.Clicks >= 2)
            {
                if (inlineRow >= 0) CommitInlineEdit(true);
                AddRowToModified(row);
                return;
            }
            if (inlineRow >= 0 && inlineRow != row)
            {
                CommitInlineEdit(true);
            }
        }

        private void LvTable_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int row = -1, col = -1;
            if (pendingValueRow >= 0) { row = pendingValueRow; col = 3; }
            else if (pendingNameRow >= 0) { row = pendingNameRow; col = 1; }
            pendingValueRow = -1;
            pendingNameRow = -1;
            if (row < 0 || row >= lvTable.Items.Count) return;
            ListViewHitTestInfo hi = lvTable.HitTest(e.X, e.Y);
            bool onCell = hi.Item != null && hi.Item.Index == row &&
                ((col == 3 && IsValueCell(hi, e.X)) || (col == 1 && IsNameCell(hi, e.X)));
            if (onCell)
            {
                // 等这次鼠标消息完全处理完（ListView 已经拿回焦点）再打开输入框，
                // 否则输入框刚 Focus 就被 ListView 抢走焦点，会立刻触发 Leave 被提交关闭，表现为「要一直按住鼠标」。
                int c = col;
                BeginInvoke((MethodInvoker)delegate
                {
                    if (row >= 0 && row < lvTable.Items.Count) BeginInlineEdit(row, c);
                });
            }
        }

        private void ToggleFreeze(int row)
        {
            if (row < 0 || row >= lvTable.Items.Count) return;
            if (pm == null)
            {
                lblStatus.Text = Lang.T("请先附加目标进程。");
                return;
            }
            lock (entries)
            {
                if (row >= entries.Count) return;
                TableEntry en = entries[row];
                en.Frozen = !en.Frozen;
                if (en.Frozen)
                {
                    try { pm.WriteValue(en.Address, en.Kind, en.Bits); }
                    catch { }
                }
            }
            lvTable.Invalidate(lvTable.Items[row].Bounds);
            RefreshTableValues();
        }

        private void BeginInlineEdit(int row)
        {
            BeginInlineEdit(row, 3);
        }

        private void BeginInlineEdit(int row, int col)
        {
            if (col == 3 && pm == null)
            {
                lblStatus.Text = Lang.T("请先附加目标进程。");
                return;
            }
            if (row < 0 || row >= lvTable.Items.Count || row >= entries.Count || inlineHost == null) return;
            if (inlineRow >= 0)
            {
                if (inlineRow == row && inlineCol == col) return;
                CommitInlineEdit(true);
            }
            ListViewItem it = lvTable.Items[row];
            TableEntry en = it.Tag as TableEntry;
            if (en == null) return;
            Rectangle rb = it.Bounds;
            int eh = Math.Max(18, inlineEdit.PreferredHeight);
            if (col == 1)
            {
                Rectangle nb = it.SubItems[1].Bounds;
                int nx = nb.Left, nw = nb.Width;
                if (nw <= 0)
                {
                    nx = rb.Left + lvTable.Columns[0].Width;
                    nw = lvTable.Columns[1].Width;
                }
                Point ns = lvTable.PointToScreen(new Point(nx + 3, rb.Top));
                Point nh = inlineHost.PointToClient(ns);
                inlineEdit.Bounds = new Rectangle(nh.X, nh.Y + (rb.Height - eh) / 2, Math.Max(30, nw - 6), eh);
                inlineEdit.Text = en.Name ?? "";
            }
            else
            {
                Rectangle sb = it.SubItems[3].Bounds;
                int x = sb.Left, w = sb.Width;
                if (w <= 0)
                {
                    x = rb.Left;
                    for (int c = 0; c < 3; c++) x += lvTable.Columns[c].Width;
                    w = lvTable.Columns[3].Width;
                }
                int pillX = x + 6;
                int pillW = Math.Max(44, w - 12);
                int pillH = 26;
                int pillY = rb.Top + (rb.Height - pillH) / 2;
                Point screen = lvTable.PointToScreen(new Point(pillX, pillY));
                Point hostPt = inlineHost.PointToClient(screen);
                int ew = Math.Max(30, pillW - 9 - 26);
                inlineEdit.Bounds = new Rectangle(hostPt.X + 9, hostPt.Y + (pillH - eh) / 2, ew, eh);
                inlineEdit.Text = ValueUtil.BitsToString(en.Kind, en.Bits);
            }
            inlineRow = row;
            inlineCol = col;
            inlineEdit.Visible = true;
            inlineEdit.BringToFront();
            inlineEdit.Focus();
            inlineEdit.SelectAll();
            lvTable.Invalidate(it.Bounds);
        }

        private void CancelInlineEdit()
        {
            if (inlineRow >= 0)
            {
                int oldRow = inlineRow;
                inlineRow = -1;
                inlineCol = 3;
                if (inlineEdit != null) inlineEdit.Visible = false;
                if (oldRow >= 0 && oldRow < lvTable.Items.Count) lvTable.Invalidate(lvTable.Items[oldRow].Bounds);
            }
        }

        private void InlineEdit_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                CommitInlineEdit(true);
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                CommitInlineEdit(false);
            }
        }

        private void CommitInlineEdit(bool save)
        {
            if (inlineRow < 0 || inlineCommitting) return;
            inlineCommitting = true;
            try
            {
                int row = inlineRow;
                int col = inlineCol;
                string text = inlineEdit.Text;
                inlineRow = -1;
                inlineCol = 3;
                inlineEdit.Visible = false;
                if (row >= 0 && row < lvTable.Items.Count) lvTable.Invalidate(lvTable.Items[row].Bounds);
                if (save && row >= 0 && row < entries.Count && row < lvTable.Items.Count)
                {
                    TableEntry en = lvTable.Items[row].Tag as TableEntry;
                    if (en != null)
                    {
                        if (col == 1)
                        {
                            string nm = (text ?? "").Trim();
                            if (nm.Length > 8) nm = nm.Substring(0, 8);
                            en.Name = nm;
                            en.BuiltinKey = -1;
                            lvTable.Items[row].SubItems[1].Text = nm;
                            lvTable.Invalidate(lvTable.Items[row].Bounds);
                            lock (modifiedData)
                            {
                                for (int i = 0; i < modifiedData.Count; i++)
                                {
                                    ModData md = modifiedData[i];
                                    if (md.Address == en.Address && md.Kind == en.Kind) md.Name = nm;
                                }
                            }
                            if (modifiedPanel != null && modifiedPanel.Visible) ReloadModifiedPanel();
                            lblStatus.Text = nm.Length > 0 ? Lang.F("已把名称改为 {0}。", nm) : Lang.T("已清空名称。");
                            RefreshTableValues();
                            return;
                        }
                        ulong bits;
                        if (!ValueUtil.TryParse(en.Kind, text, out bits))
                        {
                            lblStatus.Text = Lang.F("数值格式不正确（「{0}」的类型是 {1}），未修改。", en.Name, Lang.T(ValueUtil.DisplayName(en.Kind)));
                        }
                        else
                        {
                            ulong oldBits = en.Bits;
                            ulong live;
                            if (pm != null && pm.ReadValue(en.Address, en.Kind, out live)) oldBits = live;
                            en.Bits = bits;
                            bool ok = pm != null && pm.WriteValue(en.Address, en.Kind, bits);
                            if (ok)
                            {
                                en.Stale = false;
                                UndoRecord ur = new UndoRecord();
                                ur.Address = en.Address;
                                ur.Kind = en.Kind;
                                ur.OldBits = oldBits;
                                ur.NewBits = bits;
                                ur.Name = en.Name ?? "";
                                UndoHistory.Push(ur);
                            }
                            lvTable.Items[row].SubItems[3].Text = ValueUtil.BitsToString(en.Kind, bits);
                            lvTable.Items[row].SubItems[3].ForeColor = TextColor;
                            lblStatus.Text = ok
                                ? Lang.F("已把「{0}」(@{1}) 改写为 {2}。", en.Name, FormatAddress(en.Address), ValueUtil.BitsToString(en.Kind, bits))
                                : Lang.T("写入失败（目标进程可能已退出，或目标内存不可写）。");
                            if (ok)
                            {
                                // 修改过的地址自动收进「已改数据」，并勾选该行
                                AddToModified(en);
                                if (!lvTable.Items[row].Checked) lvTable.Items[row].Checked = true;
                                SetToast(Lang.T("修改成功！"), Lang.F("「{0}」已改为 {1}", en.Name, ValueUtil.BitsToString(en.Kind, bits)));
                            }
                            else
                            {
                                SetToast(Lang.T("修改失败"), Lang.T("目标内存不可写或游戏已退出"));
                            }
                        }
                    }
                }
                RefreshTableValues();
            }
            finally
            {
                inlineCommitting = false;
            }
        }

        /// <summary>「已改数据」里改了名称后，同步回中间表格里的同一地址</summary>
        private void SyncNameToTable(long address, ValueKind kind, string name)
        {
            string nm = name ?? "";
            lock (entries)
            {
                for (int i = 0; i < entries.Count && i < lvTable.Items.Count; i++)
                {
                    TableEntry en = entries[i];
                    if (en.Address == address && en.Kind == kind)
                    {
                        en.Name = nm;
                        en.BuiltinKey = -1;
                        lvTable.Items[i].SubItems[1].Text = nm;
                        lvTable.Invalidate(lvTable.Items[i].Bounds);
                    }
                }
            }
        }

        /// <summary>地址表选中行删除（Delete 键 / 右键菜单「从地址表移除」）</summary>
        private void RemoveSelectedRows()
        {
            if (lvTable.SelectedItems.Count == 0) return;
            CancelInlineEdit();
            lock (entries)
            {
                List<int> idxs = new List<int>();
                for (int i = 0; i < lvTable.SelectedItems.Count; i++) idxs.Add(lvTable.SelectedItems[i].Index);
                idxs.Sort();
                for (int i = idxs.Count - 1; i >= 0; i--)
                {
                    int idx = idxs[i];
                    if (idx >= 0 && idx < entries.Count && idx < lvTable.Items.Count)
                    {
                        entries.RemoveAt(idx);
                        lvTable.Items.RemoveAt(idx);
                    }
                }
            }
        }

        /// <summary>批量修改：选中的每一行各自按自己的类型解析输入值并写入，写入前记录旧值供撤销</summary>
        private void BatchEditSelected()
        {
            if (pm == null)
            {
                lblStatus.Text = Lang.T("请先附加目标进程。");
                return;
            }
            if (lvTable.SelectedItems.Count == 0)
            {
                lblStatus.Text = Lang.T("请先在地址表里选中要修改的行（按住 Ctrl 或 Shift 可以多选）。");
                return;
            }
            List<int> rows = new List<int>();
            for (int i = 0; i < lvTable.SelectedItems.Count; i++) rows.Add(lvTable.SelectedItems[i].Index);
            string input = InputDialog.Show(this, Lang.T("修改选中值"), Lang.F("输入新的数值，将写入选中的 {0} 行：", rows.Count), "", 24, false);
            if (input == null) return;

            int ok = 0, fail = 0;
            ProcessMemory target = pm;
            for (int i = 0; i < rows.Count; i++)
            {
                int row = rows[i];
                if (row < 0 || row >= lvTable.Items.Count) continue;
                TableEntry en = lvTable.Items[row].Tag as TableEntry;
                if (en == null) continue;
                ulong bits;
                if (!ValueUtil.TryParse(en.Kind, input, out bits)) { fail++; continue; }
                ulong oldBits = en.Bits;
                ulong live;
                if (target.ReadValue(en.Address, en.Kind, out live)) oldBits = live;
                bool written = target.WriteValue(en.Address, en.Kind, bits);
                if (written)
                {
                    ok++;
                    UndoRecord r = new UndoRecord();
                    r.Address = en.Address;
                    r.Kind = en.Kind;
                    r.OldBits = oldBits;
                    r.NewBits = bits;
                    r.Name = en.Name ?? "";
                    UndoHistory.Push(r);
                    en.Bits = bits;
                    en.Stale = false;
                    lvTable.Items[row].SubItems[3].Text = ValueUtil.BitsToString(en.Kind, bits);
                    lvTable.Items[row].SubItems[3].ForeColor = TextColor;
                    AddToModified(en);
                    if (!lvTable.Items[row].Checked) lvTable.Items[row].Checked = true;
                }
                else fail++;
            }
            lblStatus.Text = Lang.F("批量修改完成：成功 {0} 行，失败 {1} 行（格式不对或内存不可写）。", ok, fail);
            if (ok > 0) SetToast(Lang.T("修改成功！"), Lang.F("已批量修改 {0} 条数据", ok));
            RefreshTableValues();
        }

        /// <summary>批量冻结 / 解冻选中行</summary>
        private void SetFrozenSelected(bool frozen)
        {
            if (pm == null)
            {
                lblStatus.Text = Lang.T("请先附加目标进程。");
                return;
            }
            if (lvTable.SelectedItems.Count == 0)
            {
                lblStatus.Text = Lang.T("请先在地址表里选中要操作的行（按住 Ctrl 或 Shift 可以多选）。");
                return;
            }
            int changed = 0;
            ProcessMemory target = pm;
            lock (entries)
            {
                for (int i = 0; i < lvTable.SelectedItems.Count; i++)
                {
                    TableEntry en = lvTable.SelectedItems[i].Tag as TableEntry;
                    if (en == null || en.Frozen == frozen) continue;
                    en.Frozen = frozen;
                    if (frozen)
                    {
                        ulong live;
                        if (target.ReadValue(en.Address, en.Kind, out live)) { en.Bits = live; en.Stale = false; }
                        try { target.WriteValue(en.Address, en.Kind, en.Bits); } catch { }
                    }
                    changed++;
                }
            }
            lvTable.Invalidate();
            RefreshTableValues();
            lblStatus.Text = frozen ? Lang.F("已冻结 {0} 行。", changed) : Lang.F("已解冻 {0} 行。", changed);
        }

        /// <summary>给选中的那一条地址改个自定义名称（改完就不再跟着语言翻译了）</summary>
        private void RenameSelectedEntry()
        {
            if (lvTable.SelectedItems.Count != 1)
            {
                lblStatus.Text = Lang.T("请只选中一行再设置名称。");
                return;
            }
            ListViewItem it = lvTable.SelectedItems[0];
            TableEntry en = it.Tag as TableEntry;
            if (en == null) return;
            string name = InputDialog.Show(this, Lang.T("设置名称"), Lang.T("给这条地址起个好认的名字（1～8 个字）："), en.Name, 8, false);
            if (name == null) return;
            en.Name = name;
            en.BuiltinKey = -1;
            it.SubItems[1].Text = name;
        }

        /// <summary>给选中的那一条地址写备注（鼠标停在行上会显示）</summary>
        private void EditNoteSelected()
        {
            if (lvTable.SelectedItems.Count != 1)
            {
                lblStatus.Text = Lang.T("请只选中一行再设置备注。");
                return;
            }
            ListViewItem it = lvTable.SelectedItems[0];
            TableEntry en = it.Tag as TableEntry;
            if (en == null) return;
            string note = InputDialog.Show(this, Lang.T("设置备注"), Lang.T("写点备注方便以后认出来（可留空，最多 80 个字）："), en.Note, 80, true);
            if (note == null) return;
            en.Note = note;
            it.ToolTipText = note;
            lblStatus.Text = note.Length == 0 ? Lang.T("已清除备注。") : Lang.F("已保存备注：{0}", note);
        }

        /// <summary>撤销上一次写入：把最后一个 UndoRecord 记录的旧值写回去（可连续按 Ctrl+Z 一步步退回）</summary>
        private void UndoLastWrite()
        {
            if (pm == null)
            {
                lblStatus.Text = Lang.T("请先附加目标进程。");
                return;
            }
            UndoRecord r = UndoHistory.Pop();
            if (r == null)
            {
                lblStatus.Text = Lang.T("没有可以撤销的修改。");
                return;
            }
            bool ok = pm.WriteValue(r.Address, r.Kind, r.OldBits);
            if (ok)
            {
                lock (entries)
                {
                    for (int i = 0; i < entries.Count && i < lvTable.Items.Count; i++)
                    {
                        TableEntry en = entries[i];
                        if (en.Address == r.Address && en.Kind == r.Kind)
                        {
                            en.Bits = r.OldBits;
                            en.Stale = false;
                            string vs = ValueUtil.BitsToString(en.Kind, r.OldBits);
                            lvTable.Items[i].SubItems[3].Text = vs;
                            lvTable.Items[i].SubItems[3].ForeColor = TextColor;
                        }
                    }
                }
                lblStatus.Text = Lang.F("已撤销：@{0}（{1}）恢复为 {2}。", FormatAddress(r.Address), r.Name, ValueUtil.BitsToString(r.Kind, r.OldBits));
                RefreshTableValues();
            }
            else
            {
                lblStatus.Text = Lang.T("撤销失败：目标内存不可写（游戏可能已退出）。");
            }
        }

        private List<ProfileEntry> SnapshotEntriesForExport()
        {
            List<ProfileEntry> list = new List<ProfileEntry>();
            lock (entries)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    TableEntry en = entries[i];
                    ProfileEntry pe = new ProfileEntry();
                    pe.Address = en.Address;
                    pe.Name = en.Name ?? "";
                    pe.BuiltinKey = en.BuiltinKey;
                    pe.Kind = en.Kind;
                    pe.Note = en.Note ?? "";
                    list.Add(pe);
                }
            }
            return list;
        }

        private void ExportTable()
        {
            if (entries.Count == 0)
            {
                lblStatus.Text = Lang.T("地址表是空的，没有可导出的内容。");
                return;
            }
            string suggest = "MemEditor_地址表.txt";
            if (currentExePath.Length > 0)
            {
                try { suggest = Path.GetFileNameWithoutExtension(currentExePath) + "_地址表.txt"; } catch { }
            }
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = Lang.T("导出地址表");
                dlg.Filter = Lang.T("地址表文件 (*.txt)|*.txt|所有文件 (*.*)|*.*");
                dlg.FileName = suggest;
                try { dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } catch { }
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                List<ProfileEntry> snap = SnapshotEntriesForExport();
                if (ProfileStore.SaveTableFile(dlg.FileName, snap))
                    UiMessageBox.Show(this, Lang.F("已导出 {0} 条地址到：\r\n{1}", snap.Count, dlg.FileName), Lang.T("导出地址表"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                else
                    UiMessageBox.Show(this, Lang.T("导出失败：无法写入这个位置，请换一个文件夹再试。"), Lang.T("导出地址表"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ImportTable()
        {
            if (pm == null)
            {
                UiMessageBox.Show(this, Lang.T("请先附加游戏，再导入地址表（需要读取每条地址当前的值）。"), Lang.T("导入地址表"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string path = null;
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = Lang.T("导入地址表");
                dlg.Filter = Lang.T("地址表文件 (*.txt)|*.txt|所有文件 (*.*)|*.*");
                dlg.CheckFileExists = true;
                try { dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } catch { }
                if (dlg.ShowDialog(this) == DialogResult.OK) path = dlg.FileName;
            }
            if (path == null) return;
            List<ProfileEntry> list = null;
            try { list = ProfileStore.ParseTableFile(File.ReadAllText(path, System.Text.Encoding.UTF8)); }
            catch (Exception ex)
            {
                UiMessageBox.Show(this, Lang.F("导入失败：{0}", ex.Message), Lang.T("导入地址表"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (list == null)
            {
                UiMessageBox.Show(this, Lang.T("导入失败：这不是 MemEditor 导出的地址表文件。"), Lang.T("导入地址表"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            int added = 0, skipped = 0, stale = 0;
            for (int i = 0; i < list.Count; i++)
            {
                ProfileEntry pe = list[i];
                bool dup = false;
                lock (entries)
                {
                    for (int k = 0; k < entries.Count; k++) { if (entries[k].Address == pe.Address) { dup = true; break; } }
                }
                if (dup) { skipped++; continue; }
                TableEntry en = new TableEntry();
                en.Address = pe.Address;
                en.BuiltinKey = (pe.BuiltinKey >= 0 && pe.BuiltinKey < BuiltinSlotKeys.Length) ? pe.BuiltinKey : -1;
                en.Name = en.BuiltinKey >= 0 ? Lang.T(BuiltinSlotKeys[en.BuiltinKey]) : (string.IsNullOrEmpty(pe.Name) ? Lang.T("其他") : pe.Name);
                en.Kind = pe.Kind;
                en.Note = pe.Note ?? "";
                ulong bits;
                if (pm.ReadValue(en.Address, en.Kind, out bits)) { en.Bits = bits; en.Stale = false; }
                else { en.Bits = 0; en.Stale = true; stale++; }
                lock (entries) { entries.Add(en); }
                AddEntryRowCore(en, false);
                added++;
            }
            string msg = stale > 0
                ? Lang.F("已导入 {0} 条地址（跳过 {1} 条重复）；其中 {2} 条当前读不到，显示为 ?，重新扫描一次即可。", added, skipped, stale)
                : Lang.F("已导入 {0} 条地址（跳过 {1} 条重复）。", added, skipped);
            lblStatus.Text = msg;
            UiMessageBox.Show(this, msg, Lang.T("导入地址表"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void LvTable_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.Z && inlineRow < 0)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                UndoLastWrite();
            }
            else if (e.KeyCode == Keys.Delete && inlineRow < 0)
            {
                e.Handled = true;
                RemoveSelectedRows();
            }
            else if (e.KeyCode == Keys.F2 && lvTable.SelectedItems.Count == 1 && inlineRow < 0)
            {
                e.Handled = true;
                BeginInlineEdit(lvTable.SelectedItems[0].Index);
            }
        }

        private void BtnSaveFinder_Click(object sender, EventArgs e)
        {
            string exe = "";
            if (pm != null)
            {
                try { exe = ProcessMemory.GetProcessPath(pm.Pid); } catch { }
            }
            if (string.IsNullOrEmpty(exe))
            {
                ProcItem it = cboProc.SelectedItem as ProcItem;
                if (it != null)
                {
                    try { exe = ProcessMemory.GetProcessPath(it.Pid); } catch { }
                }
            }
            SaveFinderDialog.Show(this, exe ?? "");
        }

        private void LockTimer_Callback(object state)
        {
            ProcessMemory target = pm;
            if (target == null) return;
            lock (entries)
            {
                if (entries.Count == 0) return;
                for (int i = 0; i < entries.Count; i++)
                {
                    TableEntry en = entries[i];
                    if (en.Frozen)
                    {
                        try { target.WriteValue(en.Address, en.Kind, en.Bits); }
                        catch { }
                    }
                }
            }
        }

        // =====================================================================
        // 置顶 / 设置 / 语言切换 / 迷你悬浮小条
        // =====================================================================

        private void BtnTopMost_Click(object sender, EventArgs e)
        {
            this.TopMost = !this.TopMost;
            UpdateTopMostStyle();
            if (miniBar != null && !miniBar.IsDisposed) miniBar.SetTopMostState(this.TopMost);
        }

        private void UpdateTopMostStyle()
        {
            if (btnTopMost == null) return;
            bool on = this.TopMost;
            SoftButton sb = btnTopMost as SoftButton;
            btnTopMost.BackColor = on ? Accent : Ui.Card;
            btnTopMost.ForeColor = on ? Color.White : TextColor;
            if (sb != null) { sb.HoverBack = on ? AccentDark : Ui.AccentSoft; sb.BorderCol = on ? Ui.AccentDark : Ui.Pick(Color.FromArgb(0xDD, 0xE7, 0xF8), Color.FromArgb(0x33, 0x3C, 0x50)); sb.Invalidate(); }
        }

        internal void SyncTopMostFromMini(bool top)
        {
            if (this.TopMost != top) this.TopMost = top;
            UpdateTopMostStyle();
        }

        private void BtnSettings_Click(object sender, EventArgs e)
        {
            bool wasMini = miniBar != null && !miniBar.IsDisposed && miniBar.Visible;
            int flags = SettingsDialog.Show(this, wasMini);
            if ((flags & SettingsDialog.FlagLanguage) != 0)
            {
                ApplyLanguage();
                RefreshProcesses();
            }
            if ((flags & SettingsDialog.FlagFilter) != 0) RefreshProcesses();
            if ((flags & SettingsDialog.FlagTheme) != 0) ApplyThemeInPlace();
            if ((flags & SettingsDialog.FlagMiniOff) != 0 && wasMini) ExitMiniMode(false);
            if ((flags & SettingsDialog.FlagMini) != 0 && !wasMini) EnterMiniMode();
        }

        /// <summary>设置里切换浅色 / 深色后，不重启立即刷新整个界面和已打开的弹窗</summary>
        internal void ApplyThemeInPlace()
        {
            Ui.SetTheme(AppSettings.Theme);
            Ui.ApplyThemeToForm(this);
            UpdateNavStyles();
            UpdateSlotTabStyles();
            UpdateTopMostStyle();
            if (tableMenu != null)
            {
                tableMenu.BackColor = Ui.Card;
                tableMenu.ForeColor = Ui.Text;
            }
            if (tableHeaderPatch != null)
            {
                tableHeaderPatch.BackColor = Ui.TableHeaderBg;
                tableHeaderPatch.Invalidate();
            }
            if (miniBar != null && !miniBar.IsDisposed) miniBar.ApplyTheme();
            RefreshHero();
            Invalidate(true);
        }

        private void EnterMiniMode()
        {
            if (miniBar == null || miniBar.IsDisposed) miniBar = new MiniBarForm(this);
            miniBar.SyncFromMain(SpeedSliderValue);
            // 小条默认置顶浮在游戏上面（之后可在小条上关掉）
            miniBar.SetTopMostState(true);
            miniBar.Show();
            this.Hide();
        }

        internal void ExitMiniMode(bool focusSearch)
        {
            if (miniBar != null && !miniBar.IsDisposed) miniBar.Hide();
            this.Show();
            if (this.WindowState == FormWindowState.Minimized) this.WindowState = FormWindowState.Normal;
            this.Activate();
            if (focusSearch)
            {
                this.BringToFront();
                txtValue.Focus();
                txtValue.SelectAll();
            }
        }

        internal void SyncSpeedFromMini(int sliderValue)
        {
            if (trkSpeed == null) return;
            syncingSpeed = true;
            try
            {
                if (sliderValue < trkSpeed.Minimum) sliderValue = trkSpeed.Minimum;
                if (sliderValue > trkSpeed.Maximum) sliderValue = trkSpeed.Maximum;
                if (trkSpeed.Value != sliderValue) trkSpeed.Value = sliderValue;
                if (lblSpeedValue != null) lblSpeedValue.Text = SpeedUtil.Format(SpeedUtil.FactorFromSlider(trkSpeed.Value));
            }
            finally { syncingSpeed = false; }
        }

        internal bool MiniApplySpeed(double factor)
        {
            if (pm == null) return false;
            ApplySpeedFactor(factor);
            return true;
        }

        internal void MiniResetSpeed()
        {
            ResetSpeedFactor();
        }

        /// <summary>切换语言后刷新全界面文字（不重建窗口，保留当前扫描结果与地址表）</summary>
        private void ApplyLanguage()
        {
            for (int i = 0; i < locCtrls.Count; i++) locCtrls[i].Key.Text = Lang.T(locCtrls[i].Value);
            for (int i = 0; i < locCols.Count; i++) locCols[i].Key.Text = Lang.T(locCols[i].Value);
            for (int i = 0; i < locMenus.Count; i++) locMenus[i].Key.Text = Lang.T(locMenus[i].Value);
            this.Text = Lang.T("简易内存修改器 · MemEditor");
            if (btnUndo != null)
            {
                btnUndo.Text = Lang.T("撤销上一次修改");
                btnUndo.Width = Math.Max(120, TextRenderer.MeasureText(btnUndo.Text, fSmall).Width + 22);
            }

            // 内置标签名按语言刷新（自定义名字保持原样）；尚未扫描过的标签提示语也刷新
            for (int i = 0; i < slots.Count; i++)
            {
                ScanSlot s = slots[i];
                if (s.Builtin && s.BuiltinKey >= 0 && s.BuiltinKey < BuiltinSlotKeys.Length)
                    s.Name = Lang.T(BuiltinSlotKeys[s.BuiltinKey]);
                if (s.HasScan && s.Addrs != null)
                    s.InfoText = ComposeScanInfo(s, s.Addrs.Length, Math.Min(s.Addrs.Length, MAX_SHOW));
                else if (s.HasScan)
                    s.InfoText = Lang.T("输入数值后点击「首次扫描」。");
                else if (pm != null)
                    s.InfoText = Lang.T("已附加，输入数值后点击「首次扫描」。");
                else
                    s.InfoText = Lang.T("输入数值后点击「首次扫描」。");
            }
            RebuildSlotTabs();

            // 地址表里已加入的行：内置标签名 / 类型名跟着语言刷新（自定义名字保持原样）
            for (int i = 0; i < lvTable.Items.Count; i++)
            {
                ListViewItem row = lvTable.Items[i];
                TableEntry en = row.Tag as TableEntry;
                if (en == null) continue;
                if (en.BuiltinKey >= 0 && en.BuiltinKey < BuiltinSlotKeys.Length)
                {
                    en.Name = Lang.T(BuiltinSlotKeys[en.BuiltinKey]);
                    row.SubItems[1].Text = en.Name;
                }
                row.SubItems[2].Text = ShortTypeName(en.Kind);
            }

            // 类型 / 再次扫描方式 下拉项
            int ti = cboType.SelectedIndex;
            cboType.BeginUpdate();
            cboType.Items.Clear();
            for (int i = 0; i < ValueUtil.AllKinds.Length; i++) cboType.Items.Add(Lang.T(ValueUtil.DisplayName(ValueUtil.AllKinds[i])));
            cboType.EndUpdate();
            if (ti < 0 || ti >= cboType.Items.Count) ti = 2;
            cboType.SelectedIndex = ti;

            int mi = cboMode.SelectedIndex;
            RebuildModeItems(mi);
            ToggleBetweenInputs();

            UpdateScanButtonState();
            lblScanInfo.Text = current != null ? (current.InfoText ?? "") : "";
            RebuildResultsView();
            UpdateSlotTabStyles();

            if (pm == null)
                lblStatus.Text = Lang.T("未附加进程 —— 点击横幅右侧的「未连接游戏」选择要修改的游戏（也可把游戏拖进窗口）。");
            else
                lblStatus.Text = Lang.F("已附加：{0}   PID {1}   目标位数：{2} 位   模式：读写内存", pm.ProcessName, pm.Pid, pm.IsTarget64Bit ? "64" : "32");
            RefreshSpeedStatusText();
            if (btnSaveCard != null) btnSaveCard.SubText = Lang.T("查找游戏存档");
            if (toastDefault) ResetToastDefault();
            UpdateModifiedBadge();
            RefreshHero();
            LayoutShell();
            UpdateTopMostStyle();
            if (miniBar != null && !miniBar.IsDisposed) miniBar.RefreshLanguage();
            this.Refresh();
        }

        private void RefreshSpeedStatusText()
        {
            if (lblSpeedStatus == null) return;
            if (pm == null)
            {
                lblSpeedStatus.ForeColor = SubText;
                lblSpeedStatus.Text = Lang.T("未开启（附加进程后可用）");
                return;
            }
            if (speedActive && SpeedHack.IsInjected)
            {
                lblSpeedStatus.ForeColor = Accent;
                lblSpeedStatus.Text = Lang.F("已开启：{0:0.##}x（PID {1}）", lastSpeedFactor, pm.Pid);
            }
            else if (SpeedHack.IsInjected)
            {
                lblSpeedStatus.ForeColor = SubText;
                lblSpeedStatus.Text = Lang.T("已恢复正常速度（1.0x）");
            }
            else
            {
                lblSpeedStatus.ForeColor = SubText;
                lblSpeedStatus.Text = Lang.T("尚未开启变速");
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            MainForm form = new MainForm();
            if (args != null && args.Length > 0) form.PendingPath = args[0];
            Application.Run(form);
        }
    }

    /// <summary>拖入游戏文件夹且没有正在运行的进程时，在文件夹里识别可能的游戏主程序</summary>
    internal static class GameExeLocator
    {
        private static readonly string[] BadTokens = new string[] {
            "unins", "uninstall", "updater", "update", "crashhandler", "crashreport", "crashpad",
            "vcredist", "vc_redist", "dxsetup", "dxwebsetup", "dotnet", "oalinst", "ue4prereq", "ueprereq",
            "prereq", "redist", "setup", "installshield", "install", "repair", "easyanticheat", "eac_",
            "battleye", "beservice", "steamworks", "notification", "touchup", "python", "node",
            "electron", "unitycrash", "bugreport", "helper", "register", "patch", "uninstaller",
            "benchmark", "report"
        };
        private static readonly string[] SoftTokens = new string[] {
            "launcher", "launch", "start", "bootstrap", "config", "settings", "server", "dedicated",
            "editor", "crash", "diagnostic", "sample"
        };
        private static readonly string[] SkipDirs = new string[] {
            "redist", "_commonredist", "redistributable", "directx", "vcredist", "dotnet", "support",
            "install", "setup", "tools", "crashreport", "crashhandler", "easyanticheat", "battleye",
            "steamworks", "webcache", "cache"
        };

        private sealed class ScoredProc
        {
            public ProcItem Item;
            public int Score;
        }

        private static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        private static bool ContainsAny(string text, string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
                if (text.Contains(tokens[i])) return true;
            return false;
        }

        private static bool IsBadName(string stem)
        {
            string n = Norm(stem);
            if (n.Length < 2) return true;
            if (n == "game" || n == "launcher" || n == "start") return false;
            return ContainsAny(n, BadTokens);
        }

        private static bool SharesWordWithFolder(string stem, string folderName)
        {
            string ex = Norm(stem);
            string fo = Norm(folderName);
            if (ex.Length < 4 || fo.Length < 4) return false;
            if (ex.Contains(fo) || fo.Contains(ex)) return true;
            string[] parts = folderName.Split(new char[] { ' ', '-', '_', '.', '(', ')', '[', ']' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string p = Norm(parts[i]);
                if (p.Length >= 4 && ex.Contains(p)) return true;
            }
            return false;
        }

        public static List<ProcItem> FindCandidates(string folder)
        {
            List<ScoredProc> found = new List<ScoredProc>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return new List<ProcItem>();
            string root = Path.GetFullPath(folder).TrimEnd('\\');
            string rootName = Path.GetFileName(root);

            Stack<KeyValuePair<string, int>> stack = new Stack<KeyValuePair<string, int>>();
            stack.Push(new KeyValuePair<string, int>(root, 0));
            int visitedDirs = 0;
            int examinedExes = 0;
            while (stack.Count > 0 && visitedDirs < 500 && examinedExes < 200)
            {
                KeyValuePair<string, int> cur = stack.Pop();
                string dir = cur.Key;
                int depth = cur.Value;
                visitedDirs++;

                string[] exes;
                try { exes = Directory.GetFiles(dir, "*.exe"); }
                catch { exes = new string[0]; }
                bool hasData = false;
                try
                {
                    string[] sub = Directory.GetDirectories(dir);
                    for (int i = 0; i < sub.Length; i++)
                    {
                        string sn = Path.GetFileName(sub[i]).ToLowerInvariant();
                        if (sn == "data" || sn == "content") { hasData = true; break; }
                    }
                }
                catch { }

                for (int i = 0; i < exes.Length && examinedExes < 200; i++)
                {
                    examinedExes++;
                    string exe = exes[i];
                    string fileName = "";
                    string stem = "";
                    try { fileName = Path.GetFileName(exe); stem = Path.GetFileNameWithoutExtension(exe); } catch { }
                    if (IsBadName(stem)) continue;

                    int score = 0;
                    string lower = fileName.ToLowerInvariant();
                    string nstem = Norm(stem);
                    if (nstem == "game" || lower == "game.exe") score += 3;
                    if (lower.Contains("shipping")) score += 45;
                    if (dir.ToLowerInvariant().Contains("\\binaries\\win64") || dir.ToLowerInvariant().Contains("\\binaries\\win32")) score += 35;
                    if (depth == 0) score += 15;
                    else if (depth == 1) score += 8;
                    else if (depth >= 3) score -= 12;
                    if (SharesWordWithFolder(stem, rootName)) score += 30;
                    if (hasData) score += 12;
                    if (ContainsAny(nstem, SoftTokens)) score -= 28;
                    try { if (new FileInfo(exe).Length > 200 * 1024) score += 5; } catch { }

                    // 跳过明显是第三方运行库/更新器所在目录的 exe（已在 BadTokens 里拦掉大部分，这里再保底）
                    string rel = exe.Substring(root.Length).TrimStart('\\');
                    if (rel.Length > 86) rel = "…" + rel.Substring(rel.Length - 85);

                    ProcItem it = new ProcItem();
                    it.Pid = 0;
                    it.IsCandidate = true;
                    it.ExePath = exe;
                    it.Display = rel;
                    try { it.Icon = Icon.ExtractAssociatedIcon(exe); } catch { it.Icon = null; }
                    ScoredProc sp = new ScoredProc();
                    sp.Item = it;
                    sp.Score = score;
                    found.Add(sp);
                }

                if (depth < 3)
                {
                    string[] subs;
                    try { subs = Directory.GetDirectories(dir); }
                    catch { subs = new string[0]; }
                    for (int i = 0; i < subs.Length; i++)
                    {
                        string nm = "";
                        try { nm = Path.GetFileName(subs[i]).ToLowerInvariant(); } catch { }
                        if (string.IsNullOrEmpty(nm) || nm.StartsWith(".") || nm.StartsWith("$")) continue;
                        if (ContainsAny(nm, SkipDirs)) continue;
                        stack.Push(new KeyValuePair<string, int>(subs[i], depth + 1));
                    }
                }
            }

            found.Sort(delegate(ScoredProc a, ScoredProc b)
            {
                if (a.Score != b.Score) return b.Score.CompareTo(a.Score);
                return string.Compare(a.Item.Display, b.Item.Display, StringComparison.OrdinalIgnoreCase);
            });
            List<ProcItem> result = new List<ProcItem>();
            for (int i = 0; i < found.Count; i++) result.Add(found[i].Item);
            return result;
        }
    }

    /// <summary>一个文件夹下匹配到多个进程时，让用户挑一个的小对话框（带进程图标）</summary>
    internal static class PickProcessDialog
    {
        public static ProcItem Show(IWin32Window owner, List<ProcItem> items)
        {
            return Show(owner, items, null, null);
        }

        public static ProcItem Show(IWin32Window owner, List<ProcItem> items, string title, string okText)
        {
            Color accent = Ui.Accent;
            Color accentDark = Ui.AccentDark;
            Color soft = Ui.Soft;

            Form f = new Form();
            f.Text = string.IsNullOrEmpty(title) ? Lang.T("选择要附加的进程") : title;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ClientSize = new Size(560, 330);
            f.MinimumSize = new Size(460, 260);
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false;
            f.MinimizeBox = false;
            f.ShowInTaskbar = false;
            f.Font = new Font("Microsoft YaHei UI", 9F);
            f.BackColor = Color.White;
            f.Padding = new Padding(14, 14, 14, 0);

            ListBox lb = new ListBox();
            lb.Dock = DockStyle.Fill;
            lb.BorderStyle = BorderStyle.FixedSingle;
            lb.Font = new Font("Microsoft YaHei UI", 9F);
            lb.IntegralHeight = false;
            lb.DrawMode = DrawMode.OwnerDrawFixed;
            lb.ItemHeight = 28;
            for (int i = 0; i < items.Count; i++) lb.Items.Add(items[i]);
            if (lb.Items.Count > 0) lb.SelectedIndex = 0;
            lb.DrawItem += delegate(object s2, DrawItemEventArgs e2)
            {
                if (e2.Index < 0) return;
                ProcItem pi = lb.Items[e2.Index] as ProcItem;
                bool sel = (e2.State & DrawItemState.Selected) != 0;
                Color back = sel ? Ui.Accent : Ui.Card;
                Color fore = sel ? Color.White : Ui.Text;
                ProcessIconHelper.DrawRow(e2.Graphics, e2.Bounds, pi != null ? pi.Icon : null, pi != null ? pi.Display : "", lb.Font, fore, back);
            };

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 52;
            bottom.BackColor = Color.White;

            Button ok = new Button();
            ok.Text = string.IsNullOrEmpty(okText) ? Lang.T("附加选中") : okText;
            ok.FlatStyle = FlatStyle.Flat;
            ok.FlatAppearance.BorderSize = 0;
            ok.BackColor = accent;
            ok.ForeColor = Color.White;
            ok.Cursor = Cursors.Hand;
            ok.Location = new Point(336, 12);
            ok.Size = new Size(104, 32);
            ok.DialogResult = DialogResult.OK;

            Button cancel = new Button();
            cancel.Text = Lang.T("取消");
            cancel.FlatStyle = FlatStyle.Flat;
            cancel.FlatAppearance.BorderSize = 0;
            cancel.BackColor = soft;
            cancel.ForeColor = Color.FromArgb(0x1F, 0x29, 0x37);
            cancel.Cursor = Cursors.Hand;
            cancel.Location = new Point(448, 12);
            cancel.Size = new Size(78, 32);
            cancel.DialogResult = DialogResult.Cancel;

            ok.Click += delegate
            {
                if (lb.SelectedIndex < 0) f.DialogResult = DialogResult.None;
            };

            bottom.Controls.Add(ok);
            bottom.Controls.Add(cancel);
            f.Controls.Add(lb);
            f.Controls.Add(bottom);
            f.AcceptButton = ok;
            f.CancelButton = cancel;
            Ui.ApplyThemeToForm(f);

            DialogResult r = f.ShowDialog(owner);
            ProcItem picked = (r == DialogResult.OK && lb.SelectedItem != null) ? (ProcItem)lb.SelectedItem : null;
            f.Dispose();
            return picked;
        }
    }

    /// <summary>简单的单行文本输入对话框（添加 / 重命名标签用）</summary>
    internal static class InputDialog
    {
        public static string Show(IWin32Window owner, string title, string prompt, string defaultValue, int maxLength = 8, bool allowEmpty = false)
        {
            Color accent = Ui.Accent;
            Color accentDark = Ui.AccentDark;
            Color soft = Ui.Soft;
            Color textColor = Ui.Text;
            Color subText = Ui.Sub;

            Form f = new Form();
            f.Text = title;
            f.StartPosition = FormStartPosition.CenterParent;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false;
            f.MinimizeBox = false;
            f.ShowInTaskbar = false;
            f.Font = new Font("Microsoft YaHei UI", 9F);
            f.BackColor = Color.White;
            f.ClientSize = new Size(380, 164);

            Label lb = new Label();
            lb.Text = prompt;
            lb.AutoSize = false;
            lb.Location = new Point(18, 16);
            lb.Size = new Size(344, 40);
            lb.ForeColor = subText;
            lb.Font = new Font("Microsoft YaHei UI", 8.25F);
            f.Controls.Add(lb);

            TextBox tb = new TextBox();
            tb.Font = new Font("Microsoft YaHei UI", 9.5F);
            tb.BorderStyle = BorderStyle.FixedSingle;
            tb.BackColor = Ui.InputBg;
            tb.ForeColor = textColor;
            tb.Location = new Point(18, 60);
            tb.Size = new Size(344, 28);
            tb.MaxLength = maxLength > 0 ? maxLength : 8;
            tb.Text = defaultValue ?? "";
            f.Controls.Add(tb);

            Button ok = new Button();
            ok.Text = Lang.T("确定");
            ok.FlatStyle = FlatStyle.Flat;
            ok.FlatAppearance.BorderSize = 0;
            ok.FlatAppearance.MouseOverBackColor = accentDark;
            ok.BackColor = accent;
            ok.ForeColor = Color.White;
            ok.Cursor = Cursors.Hand;
            ok.Location = new Point(190, 110);
            ok.Size = new Size(84, 32);
            ok.DialogResult = DialogResult.OK;
            ok.Click += delegate
            {
                if (!allowEmpty && tb.Text.Trim().Length == 0)
                {
                    UiMessageBox.Show(f, Lang.T("名字不能为空，请输入 1～8 个字。"), Lang.T("提示"));
                    f.DialogResult = DialogResult.None;
                    tb.Focus();
                }
            };
            f.Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = Lang.T("取消");
            cancel.FlatStyle = FlatStyle.Flat;
            cancel.FlatAppearance.BorderSize = 0;
            cancel.BackColor = soft;
            cancel.ForeColor = textColor;
            cancel.Cursor = Cursors.Hand;
            cancel.Location = new Point(284, 110);
            cancel.Size = new Size(78, 32);
            cancel.DialogResult = DialogResult.Cancel;
            f.Controls.Add(cancel);

            f.AcceptButton = ok;
            f.CancelButton = cancel;
            f.Shown += delegate { tb.SelectAll(); tb.Focus(); };
            Ui.ApplyThemeToForm(f);

            DialogResult r = f.ShowDialog(owner);
            string res = (r == DialogResult.OK) ? tb.Text.Trim() : null;
            f.Dispose();
            return res;
        }
    }
}



