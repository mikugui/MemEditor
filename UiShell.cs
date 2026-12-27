using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MemEditor
{
    /// <summary>v7 新界面：左侧导航 + 顶部目标进程栏 + 浅蓝大横幅 + 三栏主体（扫描 / 结果+地址表 / 操作列）+ 底部变速和存档卡</summary>
    public sealed partial class MainForm
    {
        // ---------- 顶栏 / 左侧导航 ----------
        private Panel sidebar;
        private SoftButton navHome, navSettings, navAbout, navShare;
        private CardPanel shareToast;
        private Label shareToastText;
        private System.Windows.Forms.Timer shareToastTimer;
        private Panel headerPanel;
        private SoftButton btnWinMin, btnWinMax, btnWinClose;
        private ComboBox cboProc;
        private ListBox lstProc;
        private bool suppressProcList;
        private Button btnRefresh;
        private Button btnPickExe;
        private CardPanel procPanel;
        private SoftButton btnProcPill;
        private ToolTip tipProc;

        // ---------- 横幅 ----------
        private CardPanel heroCard;
        private bool heroConnected;
        private string heroProcName = "";

        // ---------- 主区域 ----------
        private TableLayoutPanel rootLayout, bodyLayout, mainCol;
        private Panel contentHost, actionPanel, tabsRow, inputRow, infoRow;
        private Panel scanCard;                    // 数值输入行
        private CardPanel tableCard, resultsCard, toastCard;
        private SoftButton btnTabAll, btnFindResults, btnClearAll, btnModified, btnUndo, btnCloseResults, btnModeSelect, btnAddFunction;
        private Panel modifiedPanel;
        private ListView lvModified;
        private Label lblModifiedTitle;
        private TextBox modNameEdit;
        private int modNameRow = -1;
        private bool modNameCommitting;
        private SoftButton[] actionBtns;
        private SoftButton draggingActionBtn;
        private Point actionDragStart;
        private bool actionDragMoved;
        private bool suppressActionClick;
        private SoftButton btnSpeedMinus, btnSpeedPlus, btnSaveCard;
        private CardPanel hostValue1, hostValue2;
        private Rectangle searchCapsule;
        private int searchModeDividerX;
        private bool resultsDismissed;
        private bool resultsOpen;

        // ---------- 状态 ----------
        private bool showAllView;                      // 顶部「全部」标签：汇总查看所有分类的扫描结果
        private string toastTitle = "";
        private string toastSub = "";
        private bool toastDefault = true;
        private bool suppressCheckEvents;
        private Image mascotImg;
        private Image mascotDarkImg;
        private bool mascotTried;
        private Image appIconImg;
        private bool appIconTried;

        // ---------- 已改数据（选中 + 修改过的地址，方便再次修改） ----------
        internal class ModData
        {
            public long Address;
            public string Name = "";
            public ValueKind Kind;
            public ulong Bits;
            public bool Stale;
        }
        private readonly List<ModData> modifiedData = new List<ModData>();
        private ModifiedDataDialog modifiedDlg;
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        private const int EM_SETCUEBANNER = 0x1501;

        private void SetCue(TextBox tb, string text)
        {
            try { SendMessage(tb.Handle, EM_SETCUEBANNER, (IntPtr)1, text); } catch { }
        }

        private SoftButton MakeButton(string text, Color back, Color hoverBack, Color fore, int x, int y, int w, int h, EventHandler onClick)
        {
            SoftButton b = new SoftButton();
            b.Text = Lang.T(text);
            Reg(b, text);
            b.BackColor = back;
            b.HoverBack = hoverBack;
            b.ForeColor = fore;
            b.Bounds = new Rectangle(x, y, w, h);
            b.Font = fBase;
            if (onClick != null) b.Click += onClick;
            return b;
        }

        private Label MakeLabel(string text, int x, int y, Color color, Font font)
        {
            Label l = new Label();
            l.Text = Lang.T(text);
            Reg(l, text);
            l.AutoSize = true;
            l.ForeColor = color;
            l.Font = font;
            l.BackColor = Color.Transparent;
            l.Location = new Point(x, y);
            return l;
        }

        private void LayoutShell()
        {
            LayoutSidebar();
            LayoutHeader();
            LayoutContent();
            LayoutTabsRow();
            LayoutScanCard();
            LayoutInfoRow();
            LayoutActionPanel();
            LayoutSpeedCard();
            LayoutTableColumns();
            PositionResultsOverlay();
            if (txtValue != null) SetCue(txtValue, Lang.T("请输入要查找的数值（如：123456）"));
            if (heroCard != null) heroCard.Invalidate();
            if (procPanel != null && procPanel.Visible) LayoutProcPanel();
            PositionShareToast();
            UpdateWindowRegion();
        }

        private readonly Font fTableHead = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
        [DllImport("user32.dll")]
        private static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

        /// <summary>列宽已经按可见宽度算好，主动隐藏 ListView 偶尔残留的横向滚动条</summary>
        private void HideTableHScroll()
        {
            if (lvTable == null || !lvTable.IsHandleCreated) return;
            BeginInvoke((MethodInvoker)delegate
            {
                if (lvTable == null || lvTable.IsDisposed || !lvTable.IsHandleCreated) return;
                ShowScrollBar(lvTable.Handle, 0, false);
            });
        }

        // =====================================================================
        // 中间表格：自绘成设计稿样式（蓝色圆角勾选框 / 地址 / 名称 / 类型 / 白色数值胶囊 / 小锁）
        // =====================================================================

        private Color TableRowBack(ListViewItem it)
        {
            if (it.Selected) return Ui.TableRowSel;
            return (it.Index % 2 == 0) ? Ui.Card : Ui.TableRowAlt;
        }

        private void DrawTableCheck(Graphics g, RectangleF r, bool on)
        {
            using (GraphicsPath gp = Ui.Round(r, 4.5f))
            {
                if (on)
                {
                    using (SolidBrush b = new SolidBrush(Accent)) g.FillPath(b, gp);
                    PointF p1 = new PointF(r.Left + r.Width * 0.25f, r.Top + r.Height * 0.52f);
                    PointF p2 = new PointF(r.Left + r.Width * 0.43f, r.Top + r.Height * 0.69f);
                    PointF p3 = new PointF(r.Left + r.Width * 0.77f, r.Top + r.Height * 0.31f);
                    using (Pen pen = new Pen(Color.White, 2.0f))
                    {
                        pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                        g.DrawLines(pen, new PointF[] { p1, p2, p3 });
                    }
                }
                else
                {
                    using (SolidBrush b = new SolidBrush(Ui.InputBg)) g.FillPath(b, gp);
                    using (Pen p = new Pen(Ui.Pick(Color.FromArgb(0xC2, 0xD2, 0xE8), Color.FromArgb(0x46, 0x53, 0x6B)), 1.4f)) g.DrawPath(p, gp);
                }
            }
        }

        private int lvTableHeaderHeight = 29;
        private Panel tableHeaderPatch;
        private void LvTable_DrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            lvTableHeaderHeight = e.Bounds.Height;
            using (SolidBrush b = new SolidBrush(Ui.TableHeaderBg)) g.FillRectangle(b, e.Bounds);
            if (e.ColumnIndex == 0)
            {
                RectangleF cb = new RectangleF(e.Bounds.Left + 9f, e.Bounds.Top + (e.Bounds.Height - 16) / 2f, 16f, 16f);
                DrawTableCheck(g, cb, false);
                Rectangle tr = new Rectangle(e.Bounds.Left + 34, e.Bounds.Top, Math.Max(10, e.Bounds.Width - 36), e.Bounds.Height);
                Ui.DrawText(g, e.Header.Text, fTableHead, TextColor, tr, StringAlignment.Near, StringAlignment.Center, true);
            }
            else
            {
                Rectangle tr = new Rectangle(e.Bounds.Left + 10, e.Bounds.Top, Math.Max(10, e.Bounds.Width - 14), e.Bounds.Height);
                Ui.DrawText(g, e.Header.Text, fTableHead, TextColor, tr, StringAlignment.Near, StringAlignment.Center, true);
            }
        }

        private void LvTable_DrawItem(object sender, DrawListViewItemEventArgs e)
        {
            // 不要在这里整行刷底色：局部刷新（鼠标悬停 / 定时改值）时 ListView 只重画被触发的格子，
            // 整行刷底会把其他格子擦成空白。底色与内容统一交给每个 DrawSubItem 自己画。
        }

        private void LvTable_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            if (e.Item == null || e.SubItem == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(TableRowBack(e.Item))) g.FillRectangle(b, e.Bounds);
            TableEntry en = e.Item.Tag as TableEntry;
            switch (e.ColumnIndex)
            {
                case 0:
                    RectangleF cb = new RectangleF(e.Bounds.Left + 8f, e.Bounds.Top + (e.Bounds.Height - 18) / 2f, 18f, 18f);
                    DrawTableCheck(g, cb, e.Item.Checked);
                    Rectangle ar = new Rectangle(e.Bounds.Left + 34, e.Bounds.Top, Math.Max(10, e.Bounds.Width - 36), e.Bounds.Height);
                    Ui.DrawText(g, e.Item.Text, lvTable.Font, TextColor, ar, StringAlignment.Near, StringAlignment.Center, true);
                    break;
                case 1:
                    if (inlineRow == e.Item.Index && inlineCol == 1) break; // 名称格正在原地编辑，交给输入框显示
                    goto case 2;
                case 2:
                    Rectangle tr = new Rectangle(e.Bounds.Left + 10, e.Bounds.Top, Math.Max(10, e.Bounds.Width - 12), e.Bounds.Height);
                    Ui.DrawText(g, e.SubItem.Text, lvTable.Font, TextColor, tr, StringAlignment.Near, StringAlignment.Center, true);
                    break;
                case 3:
                    {
                        float ph = 26f;
                        float py = e.Bounds.Top + (e.Bounds.Height - ph) / 2f;
                        RectangleF pill = new RectangleF(e.Bounds.Left + 6f, py, Math.Max(44f, e.Bounds.Width - 12f), ph);
                        using (GraphicsPath gp = Ui.Round(pill, 8f))
                        {
                            using (SolidBrush w = new SolidBrush(Ui.InputBg)) g.FillPath(w, gp);
                            using (Pen p = new Pen(Ui.InputBorder, 1f)) g.DrawPath(p, gp);
                        }
                        if (!(inlineRow == e.Item.Index && inlineCol == 3))
                        {
                            Rectangle vr = new Rectangle((int)pill.Left + 9, (int)pill.Top, Math.Max(10, (int)pill.Width - 34), (int)pill.Height);
                            Ui.DrawText(g, e.SubItem.Text, lvTable.Font, TextColor, vr, StringAlignment.Near, StringAlignment.Center, true);
                            float ax = pill.Right - 13f;
                            float ay = pill.Top + pill.Height / 2f;
                            using (SolidBrush sb = new SolidBrush(Ui.Hint))
                            {
                                g.FillPolygon(sb, new PointF[] { new PointF(ax - 3.6f, ay - 2.5f), new PointF(ax + 3.6f, ay - 2.5f), new PointF(ax, ay - 7f) });
                                g.FillPolygon(sb, new PointF[] { new PointF(ax - 3.6f, ay + 2.5f), new PointF(ax + 3.6f, ay + 2.5f), new PointF(ax, ay + 7f) });
                            }
                        }
                    }
                    break;
                case 4:
                    bool frozen = en != null && en.Frozen;
                    Ui.DrawGlyph(g, frozen ? "\uE72E" : "\uE785", fLock, frozen ? Accent : Ui.IconIdle, e.Bounds);
                    break;
            }
        }

        /// <summary>地址表勾选框：勾选后把这一条收进「已改数据」</summary>
        private void LvTable_ItemChecked(object sender, ItemCheckedEventArgs e)
        {
            if (suppressCheckEvents) return;
            TableEntry en = e.Item != null ? e.Item.Tag as TableEntry : null;
            if (en == null) return;
            if (e.Item.Checked) AddToModified(en);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (LinearGradientBrush br = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height)), Ui.PageTop, Ui.PageBottom, 90f))
            {
                e.Graphics.FillRectangle(br, ClientRectangle);
            }
        }

        // =====================================================================
        // 整体骨架（按设计稿：顶栏 + 左侧导航 + 横幅 + 标签/输入 + 大地址表 + 右侧操作列 + 底部变速/存档）
        // =====================================================================

        private void BuildShell()
        {
            this.SuspendLayout();

            rootLayout = new TableLayoutPanel();
            rootLayout.Dock = DockStyle.Fill;
            rootLayout.BackColor = Color.Transparent;
            rootLayout.ColumnCount = 1;
            rootLayout.RowCount = 2;
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            rootLayout.Padding = new Padding(0);
            rootLayout.Margin = new Padding(0);

            headerPanel = new Panel();
            headerPanel.Dock = DockStyle.Fill;
            headerPanel.Margin = new Padding(0);
            headerPanel.BackColor = Color.Transparent;
            headerPanel.Paint += delegate(object s, PaintEventArgs e) { PaintHeader(e.Graphics); };
            headerPanel.Resize += delegate { LayoutHeader(); };
            headerPanel.MouseDown += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) StartDragWindow(); };
            headerPanel.MouseDoubleClick += delegate { ToggleMaximize(); };
            headerPanel.MouseDown += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) StartDragWindow(); };
            headerPanel.MouseDoubleClick += delegate { ToggleMaximize(); };

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.BackColor = Color.Transparent;
            body.Margin = new Padding(0);

            contentHost = new Panel();
            contentHost.Dock = DockStyle.Fill;
            contentHost.BackColor = Color.Transparent;
            contentHost.Resize += delegate { LayoutContent(); };

            sidebar = new Panel();
            sidebar.Dock = DockStyle.Left;
            sidebar.Width = 176;
            sidebar.BackColor = Color.FromArgb(0xEB, 0xEE, 0xFD);
            sidebar.Paint += delegate(object s, PaintEventArgs e) { PaintSidebar(e.Graphics); };
            navHome = MakeNavButton(Ui.GHome, "首页", 0);
            navHome.Click += delegate { if (miniBar != null && !miniBar.IsDisposed && miniBar.Visible) ExitMiniMode(false); };
            navSettings = MakeNavButton(Ui.GSettings, "设置", 1);
            navSettings.Click += BtnSettings_Click;
            navSettings.Name = "btnSettings";
            navAbout = MakeNavButton(Ui.GInfo, "关于", 2);
            navAbout.Click += delegate { ShowAbout(); };
            navShare = MakeNavButton("", "分享软件", 3);
            navShare.PadLeft = 12;
            navShare.CustomIcon = DrawShareNavIcon;
            navShare.Click += BtnShare_Click;
            navShare.Name = "btnShare";
            sidebar.Controls.Add(navHome);
            sidebar.Controls.Add(navSettings);
            sidebar.Controls.Add(navAbout);
            sidebar.Controls.Add(navShare);
            sidebar.Resize += delegate { LayoutSidebar(); };

            body.Controls.Add(contentHost);
            body.Controls.Add(sidebar);
            rootLayout.Controls.Add(headerPanel, 0, 0);
            rootLayout.Controls.Add(body, 0, 1);

            // 顶栏按钮 + 目标进程选择弹层（挂在 contentHost 上，等 contentHost 建好后再建）
            BuildHeaderControls();

            // 横幅
            heroCard = new CardPanel();
            heroCard.Radius = 20;
            heroCard.Fill = Color.FromArgb(0xDD, 0xEA, 0xFF);
            heroCard.Border = Color.FromArgb(0xC6, 0xDB, 0xFF);
            heroCard.Shadow = false;
            heroCard.ExtraPaint = PaintHero;
            heroCard.MouseMove += delegate(object s, MouseEventArgs e)
            {
                bool overPill = btnProcPill != null && btnProcPill.Bounds.Contains(e.Location);
                Cursor want = overPill ? Cursors.Hand : Cursors.Default;
                if (heroCard.Cursor != want) heroCard.Cursor = want;
            };
            heroCard.MouseLeave += delegate { heroCard.Cursor = Cursors.Default; };
            heroProcName = Lang.T("点击选择游戏");
            contentHost.Controls.Add(heroCard);

            btnProcPill = new SoftButton();
            btnProcPill.Text = Lang.T("选择游戏进程");
            Reg(btnProcPill, "选择游戏进程");
            btnProcPill.HideText = true;
            btnProcPill.BackColor = Color.Transparent;
            btnProcPill.Cursor = Cursors.Hand;
            btnProcPill.Name = "btnProcPill";
            btnProcPill.Click += delegate { ToggleProcPanel(); };
            heroCard.Controls.Add(btnProcPill);
            btnProcPill.BringToFront();

            // 状态文字（底部一行，浅色）
            lblStatus = new Label();
            lblStatus.AutoSize = false;
            lblStatus.AutoEllipsis = true;
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            lblStatus.ForeColor = Ui.Hint;
            lblStatus.Font = fSmall;
            lblStatus.BackColor = Color.Transparent;
            lblStatus.Text = Lang.T("未附加进程 —— 点击横幅右侧的「未连接游戏」选择要修改的游戏（也可把游戏拖进窗口）。");
            contentHost.Controls.Add(lblStatus);
            lblStatus.BringToFront();

            // 主体两列：左（标签/输入/地址表/变速），右（反馈卡/操作按钮/存档）
            bodyLayout = new TableLayoutPanel();
            bodyLayout.BackColor = Color.Transparent;
            bodyLayout.ColumnCount = 2;
            bodyLayout.RowCount = 1;
            bodyLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bodyLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 208));
            bodyLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            bodyLayout.Padding = new Padding(16, 2, 16, 4);
            bodyLayout.Margin = new Padding(0);
            contentHost.Controls.Add(bodyLayout);

            mainCol = new TableLayoutPanel();
            mainCol.Dock = DockStyle.Fill;
            mainCol.BackColor = Color.Transparent;
            mainCol.Margin = new Padding(0, 0, 12, 0);
            mainCol.ColumnCount = 1;
            mainCol.RowCount = 5;
            mainCol.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            mainCol.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            mainCol.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            mainCol.RowStyles.Add(new RowStyle(SizeType.Absolute, 16));
            mainCol.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            mainCol.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));

            tabsRow = new Panel();
            tabsRow.Dock = DockStyle.Fill;
            tabsRow.Margin = new Padding(0);
            tabsRow.BackColor = Color.Transparent;
            tabsRow.Resize += delegate { LayoutTabsRow(); };
            BuildTabsRow();
            mainCol.Controls.Add(tabsRow, 0, 0);

            scanCard = BuildScanCard();
            scanCard.Margin = new Padding(0);
            contentHost.Controls.Add(scanCard);
            scanCard.BringToFront();

            infoRow = new Panel();
            infoRow.Dock = DockStyle.Fill;
            infoRow.Margin = new Padding(0);
            infoRow.BackColor = Color.Transparent;
            infoRow.Resize += delegate { LayoutInfoRow(); };
            BuildInfoRow();
            mainCol.Controls.Add(infoRow, 0, 2);

            tableCard = BuildTableCard();
            mainCol.Controls.Add(tableCard, 0, 3);

            speedCardHost = BuildSpeedCard();
            speedCardHost.Dock = DockStyle.Fill;
            speedCardHost.Margin = new Padding(0);
            mainCol.Controls.Add(speedCardHost, 0, 4);

            bodyLayout.Controls.Add(mainCol, 0, 0);

            actionPanel = new Panel();
            actionPanel.Dock = DockStyle.Fill;
            actionPanel.Margin = new Padding(0);
            actionPanel.BackColor = Color.Transparent;
            actionPanel.Resize += delegate { LayoutActionPanel(); };
            toastTitle = Lang.T("准备就绪");
            toastSub = Lang.T("等待你的操作");
            toastCard = new CardPanel();
            toastCard.Fill = Color.FromArgb(0xEC, 0xFB, 0xF2);
            toastCard.Border = Color.FromArgb(0xCB, 0xF0, 0xDA);
            toastCard.Shadow = false;
            toastCard.Radius = 18;
            toastCard.ExtraPaint = PaintToast;
            actionPanel.Controls.Add(toastCard);

            btnFindResults = new SoftButton();
            btnFindResults.Text = Lang.T("查找结果");
            Reg(btnFindResults, "查找结果");
            btnFindResults.Glyph = Ui.GSearch;
            btnFindResults.BackColor = Color.FromArgb(0xE3, 0xEE, 0xFF);
            btnFindResults.HoverBack = Color.FromArgb(0xD2, 0xE3, 0xFF);
            btnFindResults.ForeColor = Accent;
            btnFindResults.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            btnFindResults.GlyphSize = 13F;
            btnFindResults.Radius = 15;
            btnFindResults.Click += delegate(object s, EventArgs e) { if (suppressActionClick) { suppressActionClick = false; return; } BtnFindResults_Click(s, e); };
            btnFindResults.Name = "btnFindResults";
            actionPanel.Controls.Add(btnFindResults);

            btnClearAll = new SoftButton();
            btnClearAll.Text = Lang.T("清空列表");
            Reg(btnClearAll, "清空列表");
            btnClearAll.Glyph = Ui.GTrash;
            btnClearAll.BackColor = Ui.Soft;
            btnClearAll.HoverBack = Color.FromArgb(0xE2, 0xE8, 0xF5);
            btnClearAll.ForeColor = SubText;
            btnClearAll.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            btnClearAll.GlyphSize = 13F;
            btnClearAll.Radius = 15;
            btnClearAll.Click += delegate(object s, EventArgs e) { if (suppressActionClick) { suppressActionClick = false; return; } BtnClearAll_Click(s, e); };
            btnClearAll.Name = "btnClearAll";
            btnClearAll.Tag = 1;
            actionPanel.Controls.Add(btnClearAll);

            btnModified = new SoftButton();
            btnModified.Text = Lang.T("已改数据");
            Reg(btnModified, "已改数据");
            btnModified.Glyph = Ui.GEdit;
            btnModified.BackColor = Color.FromArgb(0xE3, 0xEE, 0xFF);
            btnModified.HoverBack = Color.FromArgb(0xD2, 0xE3, 0xFF);
            btnModified.ForeColor = Accent;
            btnModified.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            btnModified.GlyphSize = 13F;
            btnModified.Radius = 15;
            btnModified.Badge = 0;
            btnModified.Click += delegate(object s, EventArgs e) { if (suppressActionClick) { suppressActionClick = false; return; } BtnModifiedData_Click(s, e); };
            btnModified.Name = "btnModifiedData";
            btnModified.Tag = 2;
            actionPanel.Controls.Add(btnModified);
            btnFindResults.Tag = 0;
            actionBtns = new SoftButton[] { btnFindResults, btnClearAll, btnModified };
            ApplySavedActionOrder();
            for (int i = 0; i < actionBtns.Length; i++) HookActionButtonDrag(actionBtns[i]);

            btnSaveCard = new SoftButton();
            btnSaveCard.Text = Lang.T("存档管理");
            Reg(btnSaveCard, "存档管理");
            btnSaveCard.SubText = Lang.T("查找游戏存档");
            btnSaveCard.Glyph = "";
            btnSaveCard.CustomIcon = delegate(Graphics g, RectangleF box)
            {
                Ui.DrawSaveFolder(g, box, Color.FromArgb(0xF5, 0x9A, 0x22), Color.FromArgb(255, 244, 226));
            };
            btnSaveCard.TitleFont = new Font("Microsoft YaHei UI", 13.5F, FontStyle.Bold);
            btnSaveCard.SubFont = new Font("Microsoft YaHei UI", 8.5F);
            btnSaveCard.BackColor = Ui.OrangeBg;
            btnSaveCard.HoverBack = Color.FromArgb(0xFF, 0xEC, 0xCF);
            btnSaveCard.ForeColor = Ui.OrangeText;
            btnSaveCard.SubFore = Color.FromArgb(0x8A, 0x5C, 0x2A);
            btnSaveCard.DrawBorder = true;
            btnSaveCard.BorderCol = Ui.OrangeBorder;
            btnSaveCard.Radius = 15;
            btnSaveCard.Click += BtnSaveFinder_Click;
            btnSaveCard.Name = "btnSaveCard";
            actionPanel.Controls.Add(btnSaveCard);

            bodyLayout.Controls.Add(actionPanel, 1, 0);

            this.Controls.Add(rootLayout);

            // 分享按钮点击后的轻量提示（1.6 秒后自动消失，不打开任何页面）
            shareToast = new CardPanel();
            shareToast.Radius = 16;
            shareToast.Fill = Color.FromArgb(0xEC, 0xFB, 0xF2);
            shareToast.Border = Color.FromArgb(0xCB, 0xF0, 0xDA);
            shareToast.Shadow = false;
            shareToast.Size = new Size(160, 40);
            shareToast.Visible = false;
            shareToastText = new Label();
            shareToastText.Dock = DockStyle.Fill;
            shareToastText.TextAlign = ContentAlignment.MiddleCenter;
            shareToastText.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            shareToastText.ForeColor = Color.FromArgb(0x17, 0x7A, 0x43);
            shareToastText.BackColor = Color.Transparent;
            shareToastText.Text = Lang.T("链接已复制");
            shareToast.Controls.Add(shareToastText);
            this.Controls.Add(shareToast);
            shareToast.BringToFront();
            shareToastTimer = new System.Windows.Forms.Timer();
            shareToastTimer.Interval = 1600;
            shareToastTimer.Tick += delegate
            {
                shareToastTimer.Stop();
                if (shareToast != null) shareToast.Visible = false;
            };

            this.ResumeLayout();
            UpdateNavStyles();
            LayoutShell();
        }

        private const int ActionColTop = 42 + 56 + 16;

        private void LayoutContent()
        {
            if (contentHost == null || heroCard == null) return;
            int W = contentHost.ClientSize.Width, H = contentHost.ClientSize.Height;
            if (W < 100 || H < 100) return;
            heroCard.Bounds = new Rectangle(16, 8, Math.Max(280, W - 32), 84);
            bodyLayout.Bounds = new Rectangle(0, 100, W, Math.Max(180, H - 100 - 18));
            if (scanCard != null)
            {
                scanCard.Bounds = new Rectangle(
                    bodyLayout.Left + bodyLayout.Padding.Left,
                    bodyLayout.Top + bodyLayout.Padding.Top + 42,
                    Math.Max(320, bodyLayout.Width - bodyLayout.Padding.Left - bodyLayout.Padding.Right),
                    56);
                LayoutScanCard();
            }
            lblStatus.Bounds = new Rectangle(16, H - 18, Math.Max(100, W - 32), 16);
            if (btnProcPill != null)
            {
                int pw = Math.Min(226, Math.Max(170, heroCard.Width / 3));
                int ph = 52;
                int px = heroCard.Width - 16 - pw;
                int py = (heroCard.Height - ph) / 2;
                btnProcPill.Bounds = new Rectangle(px, py, pw, ph);
            }
            if (procPanel != null) LayoutProcPanel();
        }

        private void ToggleProcPanel()
        {
            if (procPanel == null) return;
            if (!procPanelOpen)
            {
                procPanelOpen = true;
                LayoutProcPanel();
                procPanel.Visible = true;
                procPanel.BringToFront();
                RefreshProcesses();
            }
            else CloseProcPanel();
        }

        private void CloseProcPanel()
        {
            if (procPanel == null) return;
            procPanelOpen = false;
            LayoutProcPanel();
        }

        private void LayoutProcPanel()
        {
            if (procPanel == null || heroCard == null || contentHost == null) return;
            int pw = 390, ph = Math.Min(360, Math.Max(250, contentHost.ClientSize.Height - heroCard.Bottom - 24));
            if (!procPanelOpen)
            {
                procPanel.Bounds = new Rectangle(-4000, -4000, pw, ph);
                return;
            }
            int x = heroCard.Right - pw - 2;
            if (x < 8) x = 8;
            if (x + pw > contentHost.ClientSize.Width - 8) x = Math.Max(8, contentHost.ClientSize.Width - pw - 8);
            int y = heroCard.Bottom + 6;
            procPanel.Bounds = new Rectangle(x, y, pw, ph);
            if (procPanelHint != null) procPanelHint.Bounds = new Rectangle(14, 8, pw - 28, 20);
            if (lstProc != null) lstProc.Bounds = new Rectangle(10, 32, pw - 20, ph - 88);
            if (btnRefresh != null) btnRefresh.Bounds = new Rectangle(14, ph - 44, 86, 30);
            if (btnPickExe != null) btnPickExe.Bounds = new Rectangle(106, ph - 44, 134, 30);
            if (chkWindowed != null) chkWindowed.Bounds = new Rectangle(246, ph - 40, pw - 258, 22);
        }

        private Label procPanelHint;
        private bool procPanelOpen;
        private SoftButton MakeNavButton(string glyph, string text, int idx)
        {
            SoftButton b = new SoftButton();
            b.Text = Lang.T(text);
            Reg(b, text);
            b.Glyph = glyph;
            b.GlyphSize = 13F;
            b.LeftAlign = true;
            b.PadLeft = 16;
            b.Radius = 14;
            b.Font = new Font("Microsoft YaHei UI", 11.5F, FontStyle.Bold);
            b.Size = new Size(144, 44);
            b.Location = new Point(14, 14 + idx * 52);
            b.Name = "nav" + idx;
            return b;
        }

        private void LayoutSidebar()
        {
            if (sidebar == null || navHome == null) return;
            int x = 14, w = sidebar.ClientSize.Width - 28;
            navHome.Bounds = new Rectangle(x, 14, w, 44);
            navSettings.Bounds = new Rectangle(x, 66, w, 44);
            navAbout.Bounds = new Rectangle(x, 118, w, 44);
            navShare.Bounds = new Rectangle(x, 170, w, 44);
        }

        private void UpdateNavStyles()
        {
            if (navHome == null) return;
            navHome.BackColor = Accent;
            navHome.ForeColor = Color.White;
            navHome.HoverBack = AccentDark;
            navHome.DrawBorder = false;
            SoftButton[] rest = new SoftButton[] { navSettings, navAbout, navShare };
            for (int i = 0; i < rest.Length; i++)
            {
                SoftButton b = rest[i];
                b.BackColor = Ui.NavBg;
                b.ForeColor = SubText;
                b.HoverBack = Ui.AccentSoft;
                b.DrawBorder = true;
                b.BorderCol = Ui.NavBorder;
            }
            navSettings.Invalidate(); navAbout.Invalidate(); navShare.Invalidate(); navHome.Invalidate();
        }

        private static void DrawShareNavIcon(Graphics g, RectangleF box)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF tile = new RectangleF(box.X + 1, box.Y + (box.Height - 22f) / 2f, 22f, 22f);
            using (GraphicsPath p = Ui.Round(tile, 7f))
            using (LinearGradientBrush b = new LinearGradientBrush(tile, Color.FromArgb(0x60, 0xA6, 0xFF), Color.FromArgb(0x2F, 0x7B, 0xFF), 45f))
            {
                g.FillPath(b, p);
            }
            PointF a = new PointF(tile.X + 6.4f, tile.Y + 13.2f);
            PointF b2 = new PointF(tile.X + 15.4f, tile.Y + 7.4f);
            PointF c = new PointF(tile.X + 15.4f, tile.Y + 15.4f);
            using (Pen pen = new Pen(Color.FromArgb(235, 255, 255, 255), 1.5f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, a, b2);
                g.DrawLine(pen, a, c);
            }
            using (SolidBrush wb = new SolidBrush(Color.White))
            {
                float d = 4.2f;
                g.FillEllipse(wb, a.X - d / 2f, a.Y - d / 2f, d, d);
                g.FillEllipse(wb, b2.X - d / 2f, b2.Y - d / 2f, d, d);
                g.FillEllipse(wb, c.X - d / 2f, c.Y - d / 2f, d, d);
            }
            float sx = tile.Right - 2.4f, sy = tile.Top + 1.4f;
            PointF[] star = new PointF[]
            {
                new PointF(sx, sy - 4.5f), new PointF(sx + 1.4f, sy - 1.4f),
                new PointF(sx + 4.5f, sy), new PointF(sx + 1.4f, sy + 1.4f),
                new PointF(sx, sy + 4.5f), new PointF(sx - 1.4f, sy + 1.4f),
                new PointF(sx - 4.5f, sy), new PointF(sx - 1.4f, sy - 1.4f)
            };
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(0xFF, 0xD1, 0x5C)))
            using (Pen sp = new Pen(Color.FromArgb(0xF2, 0xA0, 0x24), 1f))
            {
                g.FillPolygon(sb, star);
                g.DrawPolygon(sp, star);
            }
        }

        private void BtnShare_Click(object sender, EventArgs e)
        {
            bool ok = false;
            for (int i = 0; i < 6 && !ok; i++)
            {
                try { Clipboard.SetText(AppInfo.ShareUrl); ok = true; }
                catch { if (i < 5) System.Threading.Thread.Sleep(35); }
            }
            if (ok)
            {
                ShowShareToast("✓  " + Lang.T("链接已复制"));
            }
            else
            {
                UiMessageBox.Show(this, Lang.T("复制失败，请手动复制链接。"), Lang.T("提示"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ShowShareToast(string text)
        {
            if (shareToast == null || shareToastText == null) return;
            shareToastText.Text = text ?? "";
            int tw = TextRenderer.MeasureText(shareToastText.Text, shareToastText.Font).Width + 42;
            shareToast.Size = new Size(Math.Max(148, tw), 40);
            shareToast.Visible = true;
            PositionShareToast();
            shareToast.BringToFront();
            if (shareToastTimer != null)
            {
                shareToastTimer.Stop();
                shareToastTimer.Interval = 1600;
                shareToastTimer.Start();
            }
        }

        private void PositionShareToast()
        {
            if (shareToast == null || navShare == null) return;
            Point p = this.PointToClient(navShare.PointToScreen(Point.Empty));
            // 在分享按钮正下方弹出，正好落在左侧栏的空白区，不遮挡右侧操作
            int x = p.X + (navShare.Width - shareToast.Width) / 2;
            int y = p.Y + navShare.Height + 8;
            x = Math.Max(8, Math.Min(x, ClientSize.Width - shareToast.Width - 12));
            y = Math.Max(8, Math.Min(y, ClientSize.Height - shareToast.Height - 8));
            shareToast.Location = new Point(x, y);
        }

        private void ShowAbout()
        {
            AboutDialog.Show(this);
        }

        private Image GetMascot()
        {
            if (mascotTried) return mascotImg;
            mascotTried = true;
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (System.IO.Stream s = asm.GetManifestResourceStream("MemEditor.mascot.png"))
                {
                    if (s != null) using (Image tmp = Image.FromStream(s)) mascotImg = new Bitmap(tmp);
                }
                if (mascotImg == null)
                {
                    string file = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mascot.png");
                    if (System.IO.File.Exists(file)) using (Image tmp = Image.FromFile(file)) mascotImg = new Bitmap(tmp);
                }
            }
            catch { mascotImg = null; }
            return mascotImg;
        }

        /// <summary>深色主题下把吉祥物底部深蓝标语提亮，避免黑字贴在深色侧栏上看不清</summary>
        private Image GetMascotDark()
        {
            Image src = GetMascot();
            if (src == null) return null;
            if (mascotDarkImg != null) return mascotDarkImg;
            try
            {
                Bitmap bmp = new Bitmap(src.Width, src.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.DrawImage(src, 0, 0, src.Width, src.Height);
                }
                int y0 = (int)(src.Height * 0.72);
                Color lift = Color.FromArgb(0xD8, 0xE4, 0xFF);
                for (int y = y0; y < bmp.Height; y++)
                {
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        Color c = bmp.GetPixel(x, y);
                        if (c.A < 10) continue;
                        int lum = (c.R * 30 + c.G * 59 + c.B * 11) / 100;
                        if (lum >= 180) continue;
                        // 越深提亮越多；保留原透明度和一点原色，边缘抗锯齿不变
                        float t = Math.Min(1f, (190 - lum) / 150f);
                        float k = 0.35f + 0.55f * t;
                        int nr = (int)(c.R + (lift.R - c.R) * k);
                        int ng = (int)(c.G + (lift.G - c.G) * k);
                        int nb = (int)(c.B + (lift.B - c.B) * k);
                        bmp.SetPixel(x, y, Color.FromArgb(c.A, Math.Min(255, nr), Math.Min(255, ng), Math.Min(255, nb)));
                    }
                }
                mascotDarkImg = bmp;
            }
            catch { mascotDarkImg = null; }
            return mascotDarkImg;
        }

        private Image GetAppIcon()
        {
            if (appIconTried) return appIconImg;
            appIconTried = true;
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (System.IO.Stream s = asm.GetManifestResourceStream("MemEditor.appicon.png"))
                {
                    if (s != null) using (Image tmp = Image.FromStream(s)) appIconImg = new Bitmap(tmp);
                }
                if (appIconImg == null)
                {
                    string file = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appicon.png");
                    if (System.IO.File.Exists(file)) using (Image tmp = Image.FromFile(file)) appIconImg = new Bitmap(tmp);
                }
            }
            catch { appIconImg = null; }
            return appIconImg;
        }

        private void DrawAppIcon(Graphics g, RectangleF r)
        {
            Image icon = GetAppIcon();
            if (icon != null)
            {
                GraphicsState st = g.Save();
                try
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    using (System.Drawing.Imaging.ImageAttributes ia = new System.Drawing.Imaging.ImageAttributes())
                    {
                        ia.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(icon, Rectangle.Round(r), 0, 0, icon.Width, icon.Height, GraphicsUnit.Pixel, ia);
                    }
                }
                finally { g.Restore(st); }
                return;
            }
            // 资源缺失时的兜底：保留旧版手柄图形
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Ui.Round(r, Math.Min(r.Width, r.Height) * 0.3f))
            using (LinearGradientBrush b = new LinearGradientBrush(r, Color.FromArgb(0x4A, 0x92, 0xFF), Color.FromArgb(0x1F, 0x6B, 0xF5), 45f))
            {
                g.FillPath(b, p);
            }
            float iw = r.Width * 0.68f, ih = r.Height * 0.52f;
            DrawControllerIcon(g, new RectangleF(r.X + (r.Width - iw) / 2f, r.Y + (r.Height - ih) / 2f, iw, ih), Color.White, Color.FromArgb(0x35, 0x7C, 0xF2));
        }

        private void PaintSidebar(Graphics g)
        {
            int w = sidebar.ClientSize.Width, h = sidebar.ClientSize.Height;
            using (LinearGradientBrush br = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, w), Math.Max(1, h)), Ui.SidebarBg, Ui.SidebarBg, 90f))
            {
                g.FillRectangle(br, 0, 0, w, h);
            }
            using (Pen pen = new Pen(Ui.SidebarBorder))
            {
                g.DrawLine(pen, w - 1, 0, w - 1, h);
            }
            // 底部吉祥物 + 标语
            Image m = Ui.IsDark ? GetMascotDark() : GetMascot();
            if (m != null)
            {
                int mw = Math.Min(w - 10, 146);
                int mh = (int)(m.Height * (mw / (double)m.Width));
                int my = h - mh - 4;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.DrawImage(m, new Rectangle((w - mw) / 2, my, mw, mh));
                g.PixelOffsetMode = PixelOffsetMode.Default;
            }
        }

        private static void DrawControllerIcon(Graphics g, RectangleF r, Color body, Color detail)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Func<float, float, PointF> pt = delegate(float x, float y) { return new PointF(r.X + r.Width * x / 100f, r.Y + r.Height * y / 75f); };
            using (GraphicsPath p = new GraphicsPath())
            {
                p.StartFigure();
                p.AddBezier(pt(22, 15), pt(32, 5), pt(68, 5), pt(78, 15));
                p.AddBezier(pt(78, 15), pt(87, 18), pt(89, 31), pt(92, 43));
                p.AddBezier(pt(92, 43), pt(95, 53), pt(101, 66), pt(94, 70));
                p.AddBezier(pt(94, 70), pt(90, 73), pt(84, 65), pt(75, 56));
                p.AddBezier(pt(75, 56), pt(68, 48), pt(64, 46), pt(56, 46));
                p.AddLine(pt(56, 46), pt(44, 46));
                p.AddBezier(pt(44, 46), pt(36, 46), pt(32, 48), pt(25, 56));
                p.AddBezier(pt(25, 56), pt(16, 65), pt(10, 73), pt(6, 70));
                p.AddBezier(pt(6, 70), pt(-1, 66), pt(5, 53), pt(8, 43));
                p.AddBezier(pt(8, 43), pt(11, 31), pt(13, 18), pt(22, 15));
                p.CloseFigure();
                using (SolidBrush b = new SolidBrush(body)) g.FillPath(b, p);
            }
            using (SolidBrush b = new SolidBrush(detail))
            {
                g.FillRectangle(b, new RectangleF(r.X + r.Width * 0.23f, r.Y + r.Height * 0.36f, r.Width * 0.19f, r.Height * 0.08f));
                g.FillRectangle(b, new RectangleF(r.X + r.Width * 0.285f, r.Y + r.Height * 0.25f, r.Width * 0.08f, r.Height * 0.30f));
                float dw = r.Width * 0.065f, dh = r.Height * 0.085f;
                g.FillEllipse(b, r.X + r.Width * 0.68f, r.Y + r.Height * 0.22f, dw, dh);
                g.FillEllipse(b, r.X + r.Width * 0.79f, r.Y + r.Height * 0.34f, dw, dh);
                g.FillEllipse(b, r.X + r.Width * 0.68f, r.Y + r.Height * 0.46f, dw, dh);
                g.FillEllipse(b, r.X + r.Width * 0.57f, r.Y + r.Height * 0.34f, dw, dh);
            }
        }

        private void PaintHeader(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawAppIcon(g, new RectangleF(18, 7, 32, 32));
            using (Font tf = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold))
            {
                Ui.DrawText(g, "MemEditor", tf, Ui.Text, new RectangleF(60, 3, 320, 40), StringAlignment.Near, StringAlignment.Center);
            }
        }

        private void BuildHeaderControls()
        {
            btnTopMost = MakeButton("置顶", Color.White, Ui.AccentSoft, TextColor, 0, 0, 92, 36, BtnTopMost_Click);
            SoftButton st = (SoftButton)btnTopMost;
            st.Radius = 18;
            st.Glyph = Ui.GPin;
            st.GlyphSize = 11F;
            st.DrawBorder = true;
            st.BorderCol = Color.FromArgb(0xDD, 0xE7, 0xF8);
            st.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            btnTopMost.Name = "btnTopMost";
            headerPanel.Controls.Add(btnTopMost);

            btnWinMin = MakeWinBtn("\uE921", "最小化", delegate { WindowState = FormWindowState.Minimized; });
            btnWinMax = MakeWinBtn("\uE922", "最大化", delegate { ToggleMaximize(); });
            btnWinClose = MakeWinBtn("\uE711", "关闭", delegate { Close(); });
            btnWinClose.GlyphSize = 11F;
            btnWinClose.BackColor = Color.FromArgb(0xFD, 0xE7, 0xE7);
            btnWinClose.HoverBack = Color.FromArgb(0xF9, 0xCF, 0xCF);
            btnWinClose.ForeColor = Color.FromArgb(0xC8, 0x48, 0x48);
            btnWinClose.GlyphSize = 10F;
            btnWinClose.Radius = 15;
            headerPanel.Controls.Add(btnWinMin);
            headerPanel.Controls.Add(btnWinMax);
            headerPanel.Controls.Add(btnWinClose);


            // 顶栏不再放「一键找存档」按钮（右下角存档管理卡片已提供入口），仅保留隐藏对象供状态同步。
            btnSaveFinder = MakeButton("一键找存档", Color.White, Ui.AccentSoft, TextColor, 0, 0, 138, 36, BtnSaveFinder_Click);
            btnSaveFinder.Name = "btnSaveFinder";
            btnSaveFinder.Visible = false;

            // 进程选择弹层（点横幅右侧胶囊时出现）
            procPanel = new CardPanel();
            procPanel.Radius = 16;
            procPanel.Fill = Color.White;
            procPanel.Border = Color.FromArgb(0xC9, 0xD9, 0xF5);
            procPanel.Shadow = true;
            procPanel.Name = "procPanel";

            procPanelHint = new Label();
            procPanelHint.Text = Lang.T("选择要修改的游戏（刷新列表或选择 exe）");
            Reg(procPanelHint, "选择要修改的游戏（刷新列表或选择 exe）");
            procPanelHint.AutoSize = false;
            procPanelHint.TextAlign = ContentAlignment.MiddleLeft;
            procPanelHint.ForeColor = SubText;
            procPanelHint.Font = fSmall;
            procPanelHint.BackColor = Color.Transparent;
            procPanel.Controls.Add(procPanelHint);

            cboProc = new ComboBox();
            cboProc.DropDownStyle = ComboBoxStyle.DropDownList;
            cboProc.DrawMode = DrawMode.OwnerDrawFixed;
            cboProc.ItemHeight = 22;
            cboProc.DropDownHeight = 320;
            cboProc.FlatStyle = FlatStyle.Flat;
            cboProc.Font = fBase;
            cboProc.IntegralHeight = false;
            cboProc.MaxDropDownItems = 12;
            cboProc.DrawItem += CboProc_DrawItem;
            cboProc.SelectedIndexChanged += CboProc_SelectedIndexChanged;
            cboProc.SelectedIndexChanged += delegate { if (pm != null) CloseProcPanel(); };
            cboProc.Visible = false;
            procPanel.Controls.Add(cboProc);

            lstProc = new ListBox();
            lstProc.Name = "lstProc";
            lstProc.BorderStyle = BorderStyle.None;
            lstProc.DrawMode = DrawMode.OwnerDrawFixed;
            lstProc.ItemHeight = 28;
            lstProc.IntegralHeight = false;
            lstProc.BackColor = Color.White;
            lstProc.Font = fBase;
            lstProc.DrawItem += CboProc_DrawItem;
            lstProc.SelectedIndexChanged += delegate
            {
                if (suppressProcList || lstProc.SelectedIndex < 0 || lstProc.SelectedIndex >= cboProc.Items.Count) return;
                cboProc.SelectedIndex = lstProc.SelectedIndex;
            };
            procPanel.Controls.Add(lstProc);

            btnRefresh = MakeButton("刷新列表", Color.White, Ui.AccentSoft, TextColor, 0, 0, 96, 32, BtnRefresh_Click);
            ((SoftButton)btnRefresh).Radius = 12;
            ((SoftButton)btnRefresh).Glyph = Ui.GRefresh;
            ((SoftButton)btnRefresh).DrawBorder = true;
            ((SoftButton)btnRefresh).BorderCol = Ui.CardBorder;
            btnRefresh.Font = fSmall;
            btnRefresh.Name = "btnRefresh";
            procPanel.Controls.Add(btnRefresh);

            btnPickExe = MakeButton("选择游戏 exe…", Accent, AccentDark, Color.White, 0, 0, 146, 32, BtnPickExe_Click);
            ((SoftButton)btnPickExe).Radius = 12;
            btnPickExe.Font = fSmall;
            btnPickExe.Name = "btnPickExe";
            procPanel.Controls.Add(btnPickExe);

            chkWindowed = new CheckBox();
            chkWindowed.Text = Lang.T("仅显示有窗口");
            Reg(chkWindowed, "仅显示有窗口");
            chkWindowed.AutoSize = false;
            chkWindowed.BackColor = Color.Transparent;
            chkWindowed.ForeColor = SubText;
            chkWindowed.Font = fSmall;
            chkWindowed.Checked = true;
            chkWindowed.CheckedChanged += delegate { RefreshProcesses(); };
            chkWindowed.Name = "chkWindowed";
            procPanel.Controls.Add(chkWindowed);

            contentHost.Controls.Add(procPanel);
            procPanel.BringToFront();
            this.Deactivate += delegate { CloseProcPanel(); };
        }

        private void SyncProcList()
        {
            if (lstProc == null || cboProc == null) return;
            suppressProcList = true;
            lstProc.BeginUpdate();
            lstProc.Items.Clear();
            for (int i = 0; i < cboProc.Items.Count; i++) lstProc.Items.Add(cboProc.Items[i]);
            lstProc.EndUpdate();
            suppressProcList = false;
        }

        private void LayoutHeader()
        {
            if (headerPanel == null || btnTopMost == null) return;
            int W = headerPanel.ClientSize.Width;
            int bh = 28, by = Math.Max(2, (headerPanel.ClientSize.Height - bh) / 2);
            if (btnWinClose != null) btnWinClose.Bounds = new Rectangle(W - 10 - 30, by, 30, bh);
            if (btnWinMax != null) btnWinMax.Bounds = new Rectangle(btnWinClose.Left - 4 - 30, by, 30, bh);
            if (btnWinMin != null) btnWinMin.Bounds = new Rectangle(btnWinMax.Left - 4 - 30, by, 30, bh);
            if (btnTopMost != null) btnTopMost.Bounds = new Rectangle(btnWinMin.Left - 12 - 76, by, 76, bh);
        }

        private SoftButton MakeWinBtn(string glyph, string regText, EventHandler onClick)
        {
            SoftButton b = new SoftButton();
            b.Text = "";
            b.Glyph = glyph;
            b.GlyphSize = 10F;
            b.Name = regText;
            b.BackColor = Color.Transparent;
            b.HoverBack = Color.FromArgb(0xE3, 0xEA, 0xF8);
            b.ForeColor = SubText;
            b.Font = new Font("Segoe UI", 11.5F, FontStyle.Bold);
            b.Radius = 9;
            b.Click += onClick;
            return b;
        }

        private void ToggleMaximize()
        {
            if (this.WindowState == FormWindowState.Maximized) this.WindowState = FormWindowState.Normal;
            else this.WindowState = FormWindowState.Maximized;
        }

        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private void StartDragWindow()
        {
            if (WindowState == FormWindowState.Normal)
            {
                ReleaseCapture();
                SendMessage(this.Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            }
        }

        private void UpdateWindowRegion()
        {
            if (this.WindowState == FormWindowState.Normal)
            {
                using (GraphicsPath gp = Ui.Round(new RectangleF(0, 0, Width, Height), 16f))
                    this.Region = new Region(gp);
            }
            else this.Region = null;
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84;
            base.WndProc(ref m);
            if (m.Msg == WM_NCHITTEST && this.WindowState == FormWindowState.Normal && (int)m.Result == 1)
            {
                long lp = m.LParam.ToInt64();
                int sx = (short)(lp & 0xFFFF);
                int sy = (short)((lp >> 16) & 0xFFFF);
                Point pt = this.PointToClient(new Point(sx, sy));
                int edge = 6;
                bool L = pt.X < edge, R = pt.X >= ClientSize.Width - edge;
                bool T = pt.Y < edge, B = pt.Y >= ClientSize.Height - edge;
                if (L && T) m.Result = (IntPtr)13;
                else if (R && T) m.Result = (IntPtr)14;
                else if (L && B) m.Result = (IntPtr)16;
                else if (R && B) m.Result = (IntPtr)17;
                else if (L) m.Result = (IntPtr)10;
                else if (R) m.Result = (IntPtr)11;
                else if (T) m.Result = (IntPtr)12;
                else if (B) m.Result = (IntPtr)15;
            }
        }

        private void PaintHero(Graphics g, Rectangle r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rr = new RectangleF(1, 1, r.Width - 2, r.Height - 2);
            using (GraphicsPath path = Ui.Round(rr, 19))
            using (LinearGradientBrush br = new LinearGradientBrush(new RectangleF(0, 0, r.Width, r.Height), Ui.HeroTop, Ui.HeroBottom, 0f))
            {
                g.FillPath(br, path);
            }
            using (GraphicsPath path = Ui.Round(new RectangleF(0.5f, 0.5f, r.Width - 1.5f, r.Height - 1.5f), 19))
            using (Pen pen = new Pen(Ui.HeroBorder))
            {
                g.DrawPath(pen, path);
            }
            // 左侧改为二次元猫耳少女图标（候选 B），与顶栏 / 任务栏 / exe 图标保持一致
            DrawAppIcon(g, new RectangleF(20, (r.Height - 74) / 2f, 74, 74));

            using (Font tf = new Font("Microsoft YaHei UI", 18.5F, FontStyle.Bold))
                Ui.DrawText(g, "MemEditor", tf, Ui.Text, new RectangleF(106, 8, 360, 40), StringAlignment.Near, StringAlignment.Center);
            using (Font sf2 = new Font("Microsoft YaHei UI", 9.5F))
                Ui.DrawText(g, Lang.T("让游戏修改更简单"), sf2, Ui.Sub, new RectangleF(108, 44, 360, 24), StringAlignment.Near, StringAlignment.Center);

            // 右侧连接状态胶囊（可点击，打开进程选择弹层）
            Rectangle pb = btnProcPill != null && btnProcPill.Width > 10 ? btnProcPill.Bounds : new Rectangle(r.Width - 290, (r.Height - 64) / 2, 266, 64);
            RectangleF pill = new RectangleF(pb.X, pb.Y, pb.Width, pb.Height);
            Color pbg = heroConnected ? Ui.GreenBg : Ui.Pick(Color.FromArgb(0xF0, 0xF4, 0xFB), Color.FromArgb(0x25, 0x2B, 0x3A));
            Color pbd = heroConnected ? Ui.GreenBorder : Ui.Pick(Color.FromArgb(0xDB, 0xE4, 0xF3), Color.FromArgb(0x3B, 0x46, 0x5B));
            using (GraphicsPath p = Ui.Round(pill, pb.Height / 2f))
            using (SolidBrush b = new SolidBrush(pbg))
            using (Pen pen = new Pen(pbd))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            Color dot = heroConnected ? Ui.Green : Ui.Pick(Color.FromArgb(0xB9, 0xC4, 0xD8), Color.FromArgb(0x8F, 0x9D, 0xB5));
            using (SolidBrush b = new SolidBrush(dot))
            {
                g.FillEllipse(b, pb.X + 14, pb.Y + pb.Height / 2f - 5, 10, 10);
            }
            using (Font tf2 = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold))
                Ui.DrawText(g, heroConnected ? Lang.T("游戏已连接") : Lang.T("未连接游戏"), tf2, heroConnected ? Ui.SuccessText : Ui.Sub, new RectangleF(pb.X + 30, pb.Y + 7, pb.Width - 58, 22), StringAlignment.Near, StringAlignment.Center, true);
            using (Font sf = new Font("Microsoft YaHei UI", 8.5F))
                Ui.DrawText(g, heroProcName ?? "", sf, Ui.Sub, new RectangleF(pb.X + 30, pb.Y + 27, pb.Width - 58, 18), StringAlignment.Near, StringAlignment.Center, true);
            using (Font cf = new Font("Segoe UI", 9F, FontStyle.Bold))
                Ui.DrawText(g, "⌄", cf, heroConnected ? Ui.SuccessText : Ui.Sub, new RectangleF(pb.Right - 24, pb.Y, 18, pb.Height), StringAlignment.Center, StringAlignment.Center);
        }

        private void RefreshHero()
        {
            heroConnected = pm != null;
            if (pm != null) heroProcName = pm.ProcessName;
            else heroProcName = Lang.T("点击选择游戏");
            if (heroCard != null) heroCard.Invalidate();
        }
        // =====================================================================
        // 标签行（左：全部/金币/血量/攻击力/其他；右：数据类型 / 重置扫描）
        // =====================================================================

        private ToolTip tipType;

        private void BuildTabsRow()
        {
            tipSlot = new ToolTip();
            slotTabs = new FlowLayoutPanel();
            slotTabs.BackColor = Color.Transparent;
            slotTabs.WrapContents = false;
            slotTabs.AutoScroll = false;
            slotTabs.FlowDirection = FlowDirection.LeftToRight;
            slotTabs.Padding = new Padding(0, 2, 0, 0);
            slotTabs.Margin = new Padding(0);
            tabsRow.Controls.Add(slotTabs);

            btnTabAll = new SoftButton();
            btnTabAll.Text = Lang.T("全部");
            Reg(btnTabAll, "全部");
            btnTabAll.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);
            btnTabAll.Radius = 14;
            btnTabAll.Size = new Size(64, 32);
            btnTabAll.Margin = new Padding(0, 0, 4, 0);
            btnTabAll.Name = "btnTabAll";
            btnTabAll.Click += delegate { EnterAllView(); };
            RebuildSlotTabs();

            cboType = new ComboBox();
            cboType.DropDownStyle = ComboBoxStyle.DropDownList;
            cboType.FlatStyle = FlatStyle.Flat;
            cboType.Font = fBase;
            cboType.BackColor = Color.White;
            cboType.IntegralHeight = false;
            for (int i = 0; i < ValueUtil.AllKinds.Length; i++) cboType.Items.Add(Lang.T(ValueUtil.DisplayName(ValueUtil.AllKinds[i])));
            cboType.SelectedIndex = 2;
            cboType.Visible = false;
            tabsRow.Controls.Add(cboType);

            btnReset = MakeButton("重置扫描", Color.White, Ui.AccentSoft, SubText, 0, 0, 84, 32, BtnReset_Click);
            SoftButton rb = (SoftButton)btnReset;
            rb.Radius = 13;
            rb.DrawBorder = true;
            rb.BorderCol = Ui.CardBorder;
            rb.Font = fSmall;
            btnReset.Visible = false;
            tabsRow.Controls.Add(btnReset);

            StyleWhiteCombo(cboType);
            tipType = new ToolTip();
            tipType.SetToolTip(cboType, Lang.T("数据类型"));
        }

        private void LayoutTabsRow()
        {
            if (tabsRow == null || slotTabs == null || cboType == null || btnReset == null) return;
            int W = tabsRow.ClientSize.Width, H = tabsRow.ClientSize.Height;
            if (W < 80) return;
            int tabsW = W;
            if (cboType.Visible && btnReset.Visible)
            {
                int resetW = Math.Max(68, TextRenderer.MeasureText(btnReset.Text, btnReset.Font).Width + 20);
                int typeW = 110;
                btnReset.Bounds = new Rectangle(W - resetW, (H - 28) / 2, resetW, 28);
                cboType.Bounds = new Rectangle(btnReset.Left - 6 - typeW, (H - 24) / 2, typeW, 24);
                tabsW = Math.Max(80, cboType.Left - 6);
            }
            slotTabs.Bounds = new Rectangle(0, 0, tabsW, H);
            int n = slotTabs.Controls.Count;
            if (n > 0)
            {
                int sumText = 0;
                for (int i = 0; i < n; i++) sumText += TextRenderer.MeasureText(slotTabs.Controls[i].Text, slotTabs.Controls[i].Font).Width;
                int margin = 4, pad = 28, minW = 64;
                int need = 0;
                for (int i = 0; i < n; i++) need += Math.Max(minW, TextRenderer.MeasureText(slotTabs.Controls[i].Text, slotTabs.Controls[i].Font).Width + pad) + margin;
                if (need > tabsW)
                {
                    margin = 2;
                    pad = Math.Max(10, (tabsW - margin * n - sumText) / n);
                    minW = 44;
                }
                for (int i = 0; i < n; i++)
                {
                    Control c = slotTabs.Controls[i];
                    int tw = TextRenderer.MeasureText(c.Text, c.Font).Width;
                    c.Margin = new Padding(0, 0, margin, 0);
                    c.Size = new Size(Math.Max(minW, tw + pad), 32);
                }
            }
        }

        // =====================================================================
        // 数值输入行（大输入框 + 再次扫描方式 + 蓝色大按钮）
        // =====================================================================

        /// <summary>把下拉框画成白底深字（不用系统默认的蓝底选中样式）</summary>
        private void StyleWhiteCombo(ComboBox c)
        {
            c.DrawMode = DrawMode.OwnerDrawFixed;
            c.ItemHeight = 20;
            c.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                ComboBox cb = s as ComboBox;
                if (cb == null) return;
                bool edit = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
                bool sel = (e.State & DrawItemState.Selected) != 0;
                Color bg = (!edit && sel) ? Ui.AccentSoft : Ui.Card;
                using (SolidBrush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.Bounds);
                if (e.Index >= 0 && e.Index < cb.Items.Count)
                {
                    string txt = cb.GetItemText(cb.Items[e.Index]);
                    Color fg = cb.Enabled ? Ui.Text : Ui.Hint;
                    TextRenderer.DrawText(e.Graphics, txt, cb.Font, new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height), fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            };
        }
        private Panel BuildScanCard()
        {
            Panel row = new Panel();
            row.BackColor = Color.Transparent;

            hostValue1 = MakeValueHost();
            txtValue = MakeInnerTextBox(hostValue1);
            txtValue.Font = new Font("Microsoft YaHei UI", 11.5F);
            txtValue.Text = "";
            hostValue1.Resize += delegate { LayoutInnerTextBox(hostValue1, txtValue); };
            row.Controls.Add(hostValue1);

            lblValueTo = new Label();
            lblValueTo.Text = Lang.T("至");
            Reg(lblValueTo, "至");
            lblValueTo.AutoSize = false;
            lblValueTo.TextAlign = ContentAlignment.MiddleCenter;
            lblValueTo.ForeColor = SubText;
            lblValueTo.Font = fBase;
            lblValueTo.BackColor = Color.Transparent;
            lblValueTo.Visible = false;
            row.Controls.Add(lblValueTo);

            hostValue2 = MakeValueHost();
            txtValue2 = MakeInnerTextBox(hostValue2);
            txtValue2.Font = new Font("Microsoft YaHei UI", 11.5F);
            txtValue2.Text = "";
            hostValue2.Resize += delegate { LayoutInnerTextBox(hostValue2, txtValue2); };
            hostValue2.Visible = false;
            row.Controls.Add(hostValue2);

            cboMode = new ComboBox();
            cboMode.DropDownStyle = ComboBoxStyle.DropDownList;
            cboMode.FlatStyle = FlatStyle.Flat;
            cboMode.Font = new Font("Microsoft YaHei UI", 9.5F);
            cboMode.BackColor = Color.White;
            cboMode.IntegralHeight = false;
            cboMode.DropDownHeight = 280;
            RebuildModeItems(0);
            StyleWhiteCombo(cboMode);
            cboMode.SelectedIndexChanged += delegate
            {
                ToggleBetweenInputs();
                SyncModeButtonText();
                LayoutScanCard();
            };
            cboMode.Visible = false;
            row.Controls.Add(cboMode);

            btnModeSelect = new SoftButton();
            btnModeSelect.Name = "btnModeSelect";
            btnModeSelect.Font = new Font("Microsoft YaHei UI", 10.5F);
            btnModeSelect.ForeColor = TextColor;
            btnModeSelect.BackColor = Color.Transparent;
            btnModeSelect.HoverBack = Ui.Pick(Color.FromArgb(0xF0, 0xF5, 0xFC), Color.FromArgb(0x25, 0x2B, 0x39));
            btnModeSelect.Radius = 8;
            btnModeSelect.CornerBack = Ui.Card;
            btnModeSelect.Click += BtnModeSelect_Click;
            row.Controls.Add(btnModeSelect);
            SyncModeButtonText();

            btnFirst = MakeButton("首次扫描", Accent, AccentDark, Color.White, 0, 0, 140, 46, BtnScan_Click);
            SoftButton sb = (SoftButton)btnFirst;
            sb.Radius = 16;
            sb.Glyph = Ui.GSearch;
            sb.GlyphSize = 14F;
            sb.Font = new Font("Microsoft YaHei UI", 11.5F, FontStyle.Bold);
            row.Controls.Add(btnFirst);

            row.Paint += PaintScanCapsule;
            row.Resize += delegate { LayoutScanCard(); };
            hostValue1.PaintFill = false;
            hostValue2.PaintFill = false;
            return row;
        }

        private bool ModeAreaIsReset()
        {
            return current != null && current.HasScan && current.Addrs != null;
        }

        private void BtnModeSelect_Click(object sender, EventArgs e)
        {
            if (scanRunning) return;
            if (ModeAreaIsReset())
            {
                BtnReset_Click(btnReset, EventArgs.Empty);
                return;
            }
            ShowScanOptionsMenu(sender, e);
        }

        private void SyncModeButtonText()
        {
            if (btnModeSelect == null || cboMode == null) return;
            if (ModeAreaIsReset())
            {
                // 已扫描：这里直接变成醒目的深色「重置搜索」按钮
                string rt = Lang.T("重置搜索");
                if (btnModeSelect.Text != rt) btnModeSelect.Text = rt;
                btnModeSelect.BackColor = Ui.Pick(Color.FromArgb(0x3B, 0x4C, 0x6B), Color.FromArgb(0x2D, 0x3E, 0x5C));
                btnModeSelect.HoverBack = Ui.Pick(Color.FromArgb(0x2C, 0x3A, 0x55), Color.FromArgb(0x37, 0x4C, 0x70));
                btnModeSelect.ForeColor = Color.White;
                btnModeSelect.Radius = 10;
                btnModeSelect.DrawBorder = false;
                btnModeSelect.Enabled = !scanRunning;
                btnModeSelect.Invalidate();
            }
            else
            {
                string text = cboMode.SelectedIndex >= 0 ? cboMode.GetItemText(cboMode.SelectedItem) : "";
                string mt = text + "   ▾";
                if (btnModeSelect.Text != mt) btnModeSelect.Text = mt;
                btnModeSelect.BackColor = Color.Transparent;
                btnModeSelect.HoverBack = Ui.Pick(Color.FromArgb(0xF0, 0xF5, 0xFC), Color.FromArgb(0x25, 0x2B, 0x39));
                btnModeSelect.ForeColor = TextColor;
                btnModeSelect.Radius = 8;
                btnModeSelect.DrawBorder = false;
                btnModeSelect.Enabled = !scanRunning;
                btnModeSelect.Invalidate();
            }
        }

        private void ShowScanOptionsMenu(object sender, EventArgs e)
        {
            if (cboMode == null || btnModeSelect == null) return;
            ContextMenuStrip menu = new RoundedMenuStrip();
            menu.Font = new Font("Microsoft YaHei UI", 10F);
            for (int i = 0; i < cboMode.Items.Count; i++)
            {
                int index = i;
                ToolStripMenuItem item = new ToolStripMenuItem(cboMode.GetItemText(cboMode.Items[i]));
                item.Checked = cboMode.SelectedIndex == i;
                item.Click += delegate { cboMode.SelectedIndex = index; };
                menu.Items.Add(item);
            }
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem typeMenu = new ToolStripMenuItem(Lang.T("数据类型"));
            for (int i = 0; i < cboType.Items.Count; i++)
            {
                int index = i;
                ToolStripMenuItem item = new ToolStripMenuItem(cboType.GetItemText(cboType.Items[i]));
                item.Checked = cboType.SelectedIndex == i;
                item.Click += delegate { cboType.SelectedIndex = index; };
                typeMenu.DropDownItems.Add(item);
            }
            menu.Items.Add(typeMenu);
            menu.Show(btnModeSelect, new Point(0, btnModeSelect.Height + 3));
        }

        private Label lblHint;

        private CardPanel MakeValueHost()
        {
            CardPanel h = new CardPanel();
            h.Radius = 15;
            h.Fill = Ui.InputBg;
            h.Border = Ui.InputBorder;
            h.Shadow = false;
            return h;
        }

        private TextBox MakeInnerTextBox(Control host)
        {
            TextBox tb = new TextBox();
            tb.BorderStyle = BorderStyle.None;
            tb.Font = fBase;
            tb.BackColor = Ui.InputBg;
            tb.ForeColor = TextColor;
            host.Controls.Add(tb);
            Control h = host;
            tb.Enter += delegate { if (h is CardPanel) { ((CardPanel)h).Border = Accent; h.Invalidate(); } };
            tb.Leave += delegate { if (h is CardPanel) { ((CardPanel)h).Border = Ui.InputBorder; h.Invalidate(); } };
            return tb;
        }

        private void LayoutInnerTextBox(Control host, TextBox tb)
        {
            if (host == null || tb == null) return;
            tb.Bounds = new Rectangle(10, Math.Max(2, (host.ClientSize.Height - tb.PreferredHeight) / 2), Math.Max(20, host.ClientSize.Width - 20), tb.PreferredHeight);
        }

        private void PaintScanCapsule(object sender, PaintEventArgs e)
        {
            if (searchCapsule.Width <= 0) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rc = new RectangleF(0.5f, searchCapsule.Y + 0.5f, searchCapsule.Width - 1f, searchCapsule.Height - 1f);
            using (GraphicsPath gp = Ui.Round(rc, 15f))
            using (SolidBrush b = new SolidBrush(Ui.InputBg))
            using (Pen pen = new Pen(Ui.InputBorder, 1f))
            {
                g.FillPath(b, gp);
                g.DrawPath(pen, gp);
            }
            if (searchModeDividerX > 0)
            {
                using (Pen pen = new Pen(Ui.TableHeaderLine, 1f))
                    g.DrawLine(pen, searchModeDividerX, searchCapsule.Y + 9, searchModeDividerX, searchCapsule.Bottom - 9);
            }
        }


        private void LayoutScanCard()
        {
            if (scanCard == null || txtValue == null) return;
            int W = scanCard.ClientSize.Width, H = scanCard.ClientSize.Height;
            if (W < 160 || H < 20) return;

            int gap = 12;
            int scanW = Math.Min(176, Math.Max(148, W / 5));
            int capW = Math.Max(260, W - scanW - gap);
            int modeW = Math.Min(200, Math.Max(170, W / 4));
            int inputW = Math.Max(100, capW - modeW);
            int ih = 48;
            int iy = Math.Max(0, (H - ih) / 2);
            searchCapsule = new Rectangle(0, iy, capW, ih);
            searchModeDividerX = capW - modeW;

            bool between = cboMode != null && cboMode.SelectedIndex == (int)NextScanMode.Between && hostValue2 != null && hostValue2.Visible;
            if (between)
            {
                int w1 = (inputW - 32) / 2;
                hostValue1.Bounds = new Rectangle(6, iy + 3, Math.Max(30, w1 - 6), ih - 6);
                lblValueTo.Bounds = new Rectangle(w1, iy, 32, ih);
                hostValue2.Bounds = new Rectangle(w1 + 32, iy + 3, Math.Max(30, inputW - w1 - 38), ih - 6);
            }
            else
            {
                hostValue1.Bounds = new Rectangle(6, iy + 3, Math.Max(60, inputW - 12), ih - 6);
            }

            int mx = searchModeDividerX + 1;
            btnModeSelect.Bounds = new Rectangle(mx, iy + 3, Math.Max(100, modeW - 2), ih - 6);
            int bx = capW + gap;
            btnFirst.Bounds = new Rectangle(bx, iy, Math.Max(148, W - bx), ih);
            SyncModeButtonText();
            if (scanCard != null) scanCard.Invalidate();
        }

        // =====================================================================
        // 扫描信息行（左：扫描结果说明；右：进度条 + 撤销按钮）
        // =====================================================================

        private void BuildInfoRow()
        {
            lblScanInfo = new Label();
            lblScanInfo.ForeColor = SubText;
            lblScanInfo.Font = fSmall;
            lblScanInfo.BackColor = Color.Transparent;
            lblScanInfo.AutoSize = false;
            lblScanInfo.AutoEllipsis = true;
            lblScanInfo.TextAlign = ContentAlignment.MiddleLeft;
            lblScanInfo.Text = Lang.T("输入数值后点击「首次扫描」。");
            lblScanInfo.TextChanged += delegate { OnScanInfoChanged(); };
            lblScanInfo.TextChanged += delegate { LayoutInfoRow(); };
            infoRow.Controls.Add(lblScanInfo);

            progressBar = new SoftProgress();
            progressBar.Minimum = 0;
            progressBar.Maximum = 1000;
            progressBar.Name = "progressBar";
            infoRow.Controls.Add(progressBar);

            btnUndo = new SoftButton();
            btnUndo.Text = Lang.T("撤销上一次修改");
            Reg(btnUndo, "撤销上一次修改");
            btnUndo.Font = fSmall;
            btnUndo.BackColor = Color.White;
            btnUndo.ForeColor = SubText;
            btnUndo.HoverBack = Ui.AccentSoft;
            btnUndo.Radius = 11;
            btnUndo.DrawBorder = true;
            btnUndo.BorderCol = Ui.CardBorder;
            btnUndo.Size = new Size(112, 22);
            btnUndo.Enabled = false;
            btnUndo.EnabledChanged += delegate { LayoutInfoRow(); };
            btnUndo.Click += delegate { UndoLastWrite(); };
            btnUndo.Name = "btnUndo";
            infoRow.Controls.Add(btnUndo);
        }

        private void LayoutInfoRow()
        {
            if (infoRow == null || lblScanInfo == null || btnUndo == null || progressBar == null) return;
            int W = infoRow.ClientSize.Width, H = infoRow.ClientSize.Height;
            if (W < 80) return;
            lblScanInfo.Visible = scanRunning;
            progressBar.Visible = scanRunning;
            btnUndo.Visible = btnUndo.Enabled;
            int bh = Math.Min(20, H);
            int undoW = Math.Max(104, btnUndo.Width);
            btnUndo.Bounds = new Rectangle(W - undoW, Math.Max(0, (H - bh) / 2), undoW, bh);
            int progW = Math.Min(100, Math.Max(48, W / 7));
            progressBar.Bounds = new Rectangle(btnUndo.Left - 10 - progW, Math.Max(1, (H - 4) / 2), progW, 4);
            lblScanInfo.Bounds = new Rectangle(2, 0, Math.Max(40, progressBar.Left - 10), H);
        }

        private void OnScanInfoChanged()
        {
            // 扫描结果现在直接显示在中间表格，不再弹出独立的「加入地址表」结果浮层
            if (scanRunning) resultsDismissed = false;
        }

        // =====================================================================
        // 扫描结果浮层（扫描完成后出现在地址表上方，可收起/加入地址表后自动收起）
        // =====================================================================

        private CardPanel BuildResultsCard()
        {
            CardPanel card = new CardPanel();
            card.Radius = 16;
            card.Fill = Color.White;
            card.Border = Color.White;
            card.Shadow = false;

            lblResultsTitle = MakeLabel("扫描结果", 0, 0, TextColor, fTitle);
            card.Controls.Add(lblResultsTitle);

            lblResultSummary = new Label();
            lblResultSummary.Text = "";
            lblResultSummary.AutoSize = false;
            lblResultSummary.TextAlign = ContentAlignment.MiddleRight;
            lblResultSummary.ForeColor = SubText;
            lblResultSummary.Font = fSmall;
            lblResultSummary.BackColor = Color.Transparent;
            card.Controls.Add(lblResultSummary);

            lvResults = new BufferedListView();
            lvResults.View = View.Details;
            lvResults.FullRowSelect = true;
            lvResults.HideSelection = false;
            lvResults.MultiSelect = true;
            lvResults.BorderStyle = BorderStyle.None;
            lvResults.BackColor = Color.White;
            lvResults.ForeColor = TextColor;
            lvResults.Font = new Font("Microsoft YaHei UI", 9.5F);
            lvResults.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            AddCol(lvResults, "地址", 160);
            AddCol(lvResults, "当前值", 160);
            lvResults.MouseDoubleClick += LvResults_MouseDoubleClick;
            lvResults.Resize += delegate
            {
                if (lvResults.Columns.Count == 2)
                {
                    int w = lvResults.ClientSize.Width;
                    int c0 = (int)(w * 0.48);
                    lvResults.Columns[0].Width = c0;
                    lvResults.Columns[1].Width = Math.Max(80, w - c0 - 4);
                }
            };
            card.Controls.Add(lvResults);

            btnAddSelected = MakeButton("加入地址表", Accent, AccentDark, Color.White, 0, 0, 120, 30, BtnAddSelected_Click);
            SoftButton ab = (SoftButton)btnAddSelected;
            ab.Radius = 12;
            ab.Font = fSmall;
            card.Controls.Add(btnAddSelected);

            btnCloseResults = new SoftButton();
            btnCloseResults.Text = Lang.T("收起");
            Reg(btnCloseResults, "收起");
            btnCloseResults.Font = fSmall;
            btnCloseResults.BackColor = Ui.Soft;
            btnCloseResults.HoverBack = Color.FromArgb(0xE2, 0xE8, 0xF5);
            btnCloseResults.ForeColor = SubText;
            btnCloseResults.Radius = 12;
            btnCloseResults.Name = "btnCloseResults";
            btnCloseResults.Click += delegate { HideResultsOverlay(); };
            card.Controls.Add(btnCloseResults);

            lblResultsTip = new Label();
            lblResultsTip.Text = Lang.T("双击结果行也可以加入地址表");
            Reg(lblResultsTip, "双击结果行也可以加入地址表");
            lblResultsTip.AutoSize = false;
            lblResultsTip.ForeColor = Ui.Hint;
            lblResultsTip.Font = fSmall;
            lblResultsTip.BackColor = Color.Transparent;
            lblResultsTip.AutoEllipsis = true;
            lblResultsTip.Visible = false;
            card.Controls.Add(lblResultsTip);

            card.Resize += delegate
            {
                int W = card.ClientSize.Width, H = card.ClientSize.Height;
                if (W < 80) return;
                lblResultsTitle.Location = new Point(18, 10);
                lblResultSummary.Bounds = new Rectangle(W - 160, 10, 140, 24);
                int footY = H - 42;
                lvResults.Bounds = new Rectangle(14, 40, W - 28, Math.Max(40, footY - 46));
                btnAddSelected.Bounds = new Rectangle(16, footY, 122, 30);
                btnCloseResults.Bounds = new Rectangle(W - 16 - 68, footY, 68, 30);
            };
            return card;
        }

        private Label lblResultsTip;

        private void PositionResultsOverlay()
        {
            if (tableCard == null || resultsCard == null) return;
            int W = tableCard.ClientSize.Width, H = tableCard.ClientSize.Height;
            if (W < 100 || H < 100) return;
            resultsCard.Bounds = new Rectangle(0, 0, W, H);
        }

        private void ShowResultsOverlay()
        {
            if (resultsCard == null) return;
            if (resultsDismissed) return;
            HideModifiedPanel();
            resultsOpen = true;
            PositionResultsOverlay();
            resultsCard.Visible = true;
            resultsCard.BringToFront();
        }

        private void HideResultsOverlay()
        {
            resultsDismissed = true;
            if (resultsOpen && resultsCard != null)
            {
                resultsOpen = false;
                resultsCard.Visible = false;
            }
        }
        // =====================================================================
        // 地址表卡片（中下）
        // =====================================================================

        private CardPanel BuildTableCard()
        {
            CardPanel card = new CardPanel();
            card.Radius = 16;
            card.Fill = Color.White;
            card.Border = Color.FromArgb(0xC3, 0xD6, 0xF4);
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0, 0, 0, 14);
            inlineHost = card;

            lblTableTitle = new Label();
            lblTableTip = new Label();

            lvTable = new BufferedListView();
            lvTable.View = View.Details;
            lvTable.CheckBoxes = true;
            lvTable.FullRowSelect = true;
            lvTable.HideSelection = false;
            lvTable.MultiSelect = true;
            lvTable.BorderStyle = BorderStyle.None;
            lvTable.BackColor = Color.White;
            lvTable.ForeColor = TextColor;
            lvTable.Font = new Font("Microsoft YaHei UI", 10F);
            lvTable.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            lvTable.SmallImageList = new ImageList();
            lvTable.SmallImageList.ImageSize = new Size(1, 34);
            AddCol(lvTable, "地址", 180);
            AddCol(lvTable, "名称", 90);
            AddCol(lvTable, "类型", 80);
            AddCol(lvTable, "当前值", 150);
            AddCol(lvTable, "锁", 48);
            lvTable.ShowItemToolTips = true;
            lvTable.OwnerDraw = true;
            lvTable.DrawColumnHeader += LvTable_DrawColumnHeader;
            lvTable.DrawItem += LvTable_DrawItem;
            lvTable.DrawSubItem += LvTable_DrawSubItem;
            lvTable.Paint += delegate(object s, PaintEventArgs e)
            {
                // 表头右侧留给滚动条的空余区域由下方补色面板覆盖
            };
            lvTable.MouseDown += LvTable_MouseDown;
            lvTable.MouseUp += LvTable_MouseUp;
            lvTable.KeyDown += LvTable_KeyDown;
            lvTable.ItemChecked += LvTable_ItemChecked;
            lvTable.Resize += delegate
            {
                LayoutTableColumns();
                CancelInlineEdit();
            };

            tableMenu = new RoundedMenuStrip();
            tableMenu.Font = fBase;
            tableMenu.Items.Add(MakeMenuItem("修改选中值…", delegate { BatchEditSelected(); }));
            miFreezeSel = MakeMenuItem("冻结选中行", delegate { SetFrozenSelected(true); });
            miUnfreezeSel = MakeMenuItem("解冻选中行", delegate { SetFrozenSelected(false); });
            tableMenu.Items.Add(miFreezeSel);
            tableMenu.Items.Add(miUnfreezeSel);
            tableMenu.Items.Add(MakeMenuItem("设置名称…", delegate { RenameSelectedEntry(); }));
            tableMenu.Items.Add(MakeMenuItem("设置备注…", delegate { EditNoteSelected(); }));
            tableMenu.Items.Add(MakeMenuItem("从地址表移除", delegate { RemoveSelectedRows(); }));
            tableMenu.Items.Add(new ToolStripSeparator());
            miUndo = MakeMenuItem("撤销上一次修改", delegate { UndoLastWrite(); });
            tableMenu.Items.Add(miUndo);
            tableMenu.Items.Add(new ToolStripSeparator());
            tableMenu.Items.Add(MakeMenuItem("导出地址表…", delegate { ExportTable(); }));
            tableMenu.Items.Add(MakeMenuItem("导入地址表…", delegate { ImportTable(); }));
            lvTable.ContextMenuStrip = tableMenu;
            card.Controls.Add(lvTable);
            tableHeaderPatch = new Panel();
            tableHeaderPatch.BackColor = Ui.TableHeaderBg;
            tableHeaderPatch.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Ui.TableHeaderLine, 1f))
                    e.Graphics.DrawLine(p, 0, tableHeaderPatch.Height - 1, tableHeaderPatch.Width, tableHeaderPatch.Height - 1);
            };
            card.Controls.Add(tableHeaderPatch);
            tableHeaderPatch.BringToFront();

            inlineEdit = new TextBox();
            inlineEdit.Name = "txtInlineEdit";
            inlineEdit.Font = new Font("Microsoft YaHei UI", 9.5F);
            inlineEdit.BorderStyle = BorderStyle.None;
            inlineEdit.BackColor = Color.White;
            inlineEdit.Visible = false;
            inlineEdit.KeyDown += InlineEdit_KeyDown;
            inlineEdit.Leave += delegate { CommitInlineEdit(true); };
            card.Controls.Add(inlineEdit);

            // 旧的独立扫描结果浮层已取消：搜索结果直接显示在中间这张表格里
            resultsCard = BuildResultsCard();
            resultsCard.Visible = false;
            resultsCard.Bounds = new Rectangle(-4000, -4000, 360, 200);

            modifiedPanel = BuildModifiedPanel();
            modifiedPanel.Visible = false;
            card.Controls.Add(modifiedPanel);

            card.Resize += delegate
            {
                int W = card.ClientSize.Width, H = card.ClientSize.Height;
                if (W < 60 || H < 60) return;
                lvTable.Bounds = new Rectangle(8, 8, W - 16, Math.Max(40, H - 16));
                if (modifiedPanel != null) modifiedPanel.Bounds = new Rectangle(0, 0, W, H);
            };
            return card;
        }

        private Label lblTableTitle, lblTableTip;

        private void LayoutTableColumns()
        {
            if (lvTable == null || lvTable.Columns.Count != 5) return;
            int w = lvTable.ClientSize.Width - 48;   // 给复选框状态区 + 纵向滚动条留余量，避免出现横向滚动条
            if (w < 160) w = Math.Max(160, lvTable.ClientSize.Width - 24);
            int c4 = 48;
            int avail = Math.Max(280, w - c4);
            int c1 = Math.Max(56, (int)(avail * 0.16));
            int c2 = Math.Max(54, (int)(avail * 0.13));
            int c3 = Math.Max(96, (int)(avail * 0.24));
            int c0 = avail - c1 - c2 - c3;
            int needAddr = TextRenderer.MeasureText("0xFEDCBA9876543210", lvTable.Font).Width + 44;
            int maxAddr = (int)(avail * 0.42);
            int wantAddr = Math.Min(needAddr, Math.Max(c0, maxAddr));
            if (c0 < wantAddr)
            {
                int add = Math.Min(wantAddr - c0, Math.Max(0, c3 - 96));
                c0 += add;
                c3 -= add;
            }
            lvTable.Columns[0].Width = c0;
            lvTable.Columns[1].Width = c1;
            lvTable.Columns[2].Width = c2;
            lvTable.Columns[3].Width = Math.Max(80, c3);
            lvTable.Columns[4].Width = c4;
            int totalCols = 0;
            for (int i = 0; i < lvTable.Columns.Count; i++) totalCols += lvTable.Columns[i].Width;
            if (tableHeaderPatch != null)
            {
                int x = lvTable.Left + totalCols;
                int wRight = lvTable.Right - x;
                if (wRight > 0)
                {
                    tableHeaderPatch.Bounds = new Rectangle(x, lvTable.Top, wRight, lvTableHeaderHeight);
                    tableHeaderPatch.Visible = true;
                    tableHeaderPatch.BringToFront();
                }
                else tableHeaderPatch.Visible = false;
            }
            HideTableHScroll();
        }
        // =====================================================================
        // 操作列（修改成功卡片 + 三个按钮）
        // =====================================================================

        private void LayoutActionPanel()
        {
            if (actionPanel == null || toastCard == null || btnSaveCard == null) return;
            if (actionBtns == null || actionBtns.Length != 3) return;
            int W = actionPanel.ClientSize.Width, H = actionPanel.ClientSize.Height;
            if (W < 60 || H < 200) return;
            int saveH = 92, gap = 10, bh = 42;
            btnSaveCard.Bounds = new Rectangle(0, H - saveH, W, saveH);
            for (int i = 0; i < 3; i++)
            {
                int y = btnSaveCard.Top - 10 - bh - (2 - i) * (bh + gap);
                actionBtns[i].Bounds = new Rectangle(0, y, W, bh);
            }
            int top = ActionColTop;
            int bottom = actionBtns[0].Top - 10;
            toastCard.Bounds = new Rectangle(0, top, W, Math.Max(80, bottom - top));
        }

        /// <summary>读取上次保存的右侧三个按钮顺序（0=查找结果 1=清空列表 2=已改数据）</summary>
        private void ApplySavedActionOrder()
        {
            if (actionBtns == null || actionBtns.Length != 3) return;
            string[] parts = (AppSettings.ActionOrder ?? "").Split(',');
            if (parts.Length != 3) return;
            SoftButton[] ordered = new SoftButton[3];
            bool[] used = new bool[3];
            for (int i = 0; i < 3; i++)
            {
                int key;
                if (!int.TryParse(parts[i].Trim(), out key)) return;
                SoftButton found = null;
                for (int j = 0; j < 3; j++)
                {
                    if (!used[j] && actionBtns[j] != null && Convert.ToInt32(actionBtns[j].Tag) == key)
                    {
                        found = actionBtns[j];
                        used[j] = true;
                        break;
                    }
                }
                if (found == null) return;
                ordered[i] = found;
            }
            actionBtns = ordered;
        }

        private void SaveActionOrder()
        {
            if (actionBtns == null || actionBtns.Length != 3) return;
            AppSettings.ActionOrder = Convert.ToInt32(actionBtns[0].Tag) + "," + Convert.ToInt32(actionBtns[1].Tag) + "," + Convert.ToInt32(actionBtns[2].Tag);
            AppSettings.Save();
        }

        /// <summary>右侧三个按钮：按住上下拖动即可交换顺序，松手后记住</summary>
        private void HookActionButtonDrag(SoftButton b)
        {
            b.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                suppressActionClick = false;
                draggingActionBtn = b;
                actionDragMoved = false;
                actionDragStart = Control.MousePosition;
            };
            b.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (draggingActionBtn != b || actionPanel == null) return;
                if (!actionDragMoved)
                {
                    Point cur = Control.MousePosition;
                    if (Math.Abs(cur.X - actionDragStart.X) < 5 && Math.Abs(cur.Y - actionDragStart.Y) < 5) return;
                    actionDragMoved = true;
                    suppressActionClick = true;
                    b.Capture = true;
                }
                int y = actionPanel.PointToClient(Control.MousePosition).Y;
                int idx = Array.IndexOf(actionBtns, b);
                if (idx < 0) return;
                if (idx > 0)
                {
                    SoftButton prev = actionBtns[idx - 1];
                    if (y < prev.Top + prev.Height / 2)
                    {
                        actionBtns[idx] = prev;
                        actionBtns[idx - 1] = b;
                        LayoutActionPanel();
                    }
                }
                else if (idx < actionBtns.Length - 1)
                {
                    SoftButton next = actionBtns[idx + 1];
                    if (y > next.Top + next.Height / 2)
                    {
                        actionBtns[idx] = next;
                        actionBtns[idx + 1] = b;
                        LayoutActionPanel();
                    }
                }
            };
            b.MouseUp += delegate(object s, MouseEventArgs e)
            {
                if (draggingActionBtn != b) return;
                draggingActionBtn = null;
                if (b.Capture) b.Capture = false;
                if (actionDragMoved)
                {
                    actionDragMoved = false;
                    SaveActionOrder();
                }
            };
        }

        private void ShowScanResultsView()
        {
            HideModifiedPanel();
            HideResultsOverlay();
            if (lvTable != null)
            {
                if (lvTable.Items.Count == 0 && AnySlotHasScan())
                {
                    showAllView = true;
                    PopulateResultsTable();
                    UpdateSlotTabStyles();
                    UpdateScanButtonState();
                }
                lvTable.Focus();
            }
            lblStatus.Text = Lang.T("已回到查找结果。");
        }

        private void BtnFindResults_Click(object sender, EventArgs e)
        {
            ShowScanResultsView();
        }

        private void PaintToast(Graphics g, Rectangle r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int cw = r.Width;
            int d = 44;
            int cx = (cw - d) / 2;
            int cy = Math.Max(10, (int)(r.Height * 0.22) - d / 2);
            using (SolidBrush b = new SolidBrush(Ui.Green))
                g.FillEllipse(b, cx, cy, d, d);
            using (Font cf = new Font("Segoe MDL2 Assets", 19F))
                Ui.DrawGlyph(g, Ui.GCheck, cf, Color.White, new RectangleF(cx, cy, d, d));
            using (Font tf = new Font("Microsoft YaHei UI", 12.5F, FontStyle.Bold))
            {
                Color tc = toastDefault ? Ui.Text : Ui.SuccessText;
                Ui.DrawText(g, toastTitle ?? "", tf, tc, new RectangleF(6, cy + d + 6, cw - 12, 30), StringAlignment.Center, StringAlignment.Center, true);
            }
            Ui.DrawText(g, toastSub ?? "", fSmall, SubText, new RectangleF(8, cy + d + 34, cw - 16, 22), StringAlignment.Center, StringAlignment.Center, true);
        }
        private void SetToast(string title, string sub)
        {
            toastTitle = title ?? "";
            toastSub = sub ?? "";
            toastDefault = false;
            if (toastCard != null) toastCard.Invalidate();
        }

        private void ResetToastDefault()
        {
            toastTitle = Lang.T("准备就绪");
            toastSub = Lang.T("等待你的操作");
            toastDefault = true;
            if (toastCard != null) toastCard.Invalidate();
        }

        private void BtnClearAll_Click(object sender, EventArgs e)
        {
            if (entries.Count == 0) { lblStatus.Text = Lang.T("列表已经是空的了。"); return; }
            DialogResult r = UiMessageBox.Show(this, Lang.T("确定要清空当前列表吗？\r\n\r\n（已经收进「已改数据」的地址仍会保留，之后还能继续修改，重新扫描即可再出现）"), Lang.T("清空列表"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) return;
            string resetInfo = Lang.T("已清空，输入数值后点击「首次扫描」。");
            if (showAllView)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    ScanSlot s = slots[i];
                    s.HasScan = false; s.Addrs = null; s.Vals = null; s.Truncated = false; s.ProgressValue = 0; s.InfoText = resetInfo;
                }
            }
            else if (current != null)
            {
                current.HasScan = false; current.Addrs = null; current.Vals = null; current.Truncated = false; current.ProgressValue = 0; current.InfoText = resetInfo;
            }
            progressBar.Value = 0;
            PopulateResultsTable();
            lblScanInfo.Text = resetInfo;
            UpdateSlotTabStyles();
            UpdateScanButtonState();
            lblStatus.Text = Lang.T("列表已清空，可以直接重新扫描。");
        }

        private void BtnModifiedData_Click(object sender, EventArgs e)
        {
            if (modifiedPanel != null && modifiedPanel.Visible) { HideModifiedPanel(); return; }
            HideResultsOverlay();
            ReloadModifiedPanel();
            modifiedPanel.Bounds = tableCard.ClientRectangle;
            modifiedPanel.Visible = true;
            modifiedPanel.BringToFront();
        }

        private Panel BuildModifiedPanel()
        {
            Panel p = new Panel();
            p.BackColor = Color.White;
            lblModifiedTitle = MakeLabel("已改数据", 16, 10, TextColor, fTitle);
            p.Controls.Add(lblModifiedTitle);

            SoftButton back = new SoftButton();
            back.Text = Lang.T("查找结果");
            back.Font = fSmall;
            back.BackColor = Ui.Soft;
            back.ForeColor = SubText;
            back.Radius = 11;
            back.Click += delegate { ShowScanResultsView(); };
            p.Controls.Add(back);

            lvModified = new BufferedListView();
            lvModified.View = View.Details;
            lvModified.FullRowSelect = true;
            lvModified.HideSelection = false;
            lvModified.MultiSelect = false;
            lvModified.BorderStyle = BorderStyle.None;
            lvModified.BackColor = Color.White;
            lvModified.Font = fBase;
            lvModified.SmallImageList = new ImageList();
            lvModified.SmallImageList.ImageSize = new Size(1, 34);
            AddCol(lvModified, "地址", 170);
            AddCol(lvModified, "名称", 110);
            AddCol(lvModified, "类型", 80);
            AddCol(lvModified, "当前值", 140);
            lvModified.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left || lvModified == null) return;
                ListViewHitTestInfo hi = lvModified.HitTest(e.X, e.Y);
                if (hi.Item == null) return;
                if (ModifiedHitColumn(hi, e.X) != 1) return;
                int row = hi.Item.Index;
                BeginInvoke((MethodInvoker)delegate
                {
                    if (lvModified != null && row >= 0 && row < lvModified.Items.Count) BeginModNameEdit(row);
                });
            };
            lvModified.MouseDoubleClick += delegate(object s, MouseEventArgs e)
            {
                if (lvModified == null) return;
                ListViewHitTestInfo hi = lvModified.HitTest(e.X, e.Y);
                if (hi.Item == null) return;
                if (ModifiedHitColumn(hi, e.X) == 1) return; // 名称格是单击改名，不弹改数值对话框
                EditModifiedPanel();
            };
            p.Controls.Add(lvModified);

            modNameEdit = new TextBox();
            modNameEdit.BorderStyle = BorderStyle.None;
            modNameEdit.Font = fBase;
            modNameEdit.BackColor = Color.White;
            modNameEdit.ForeColor = TextColor;
            modNameEdit.Visible = false;
            modNameEdit.KeyDown += ModNameEdit_KeyDown;
            modNameEdit.Leave += delegate { CommitModNameEdit(true); };
            p.Controls.Add(modNameEdit);

            Button edit = MakeButton("修改数值…", Accent, AccentDark, Color.White, 0, 0, 110, 32, delegate { EditModifiedPanel(); });
            ((SoftButton)edit).Radius = 11;
            p.Controls.Add(edit);
            Button remove = MakeButton("从列表移除", Ui.Soft, Color.FromArgb(0xE2, 0xE8, 0xF5), SubText, 0, 0, 110, 32, delegate
            {
                if (lvModified.SelectedItems.Count == 0) return;
                ModData m = lvModified.SelectedItems[0].Tag as ModData;
                if (m != null) { RemoveModified(m); ReloadModifiedPanel(); }
            });
            ((SoftButton)remove).Radius = 11;
            p.Controls.Add(remove);

            p.Resize += delegate
            {
                int W = p.ClientSize.Width, H = p.ClientSize.Height;
                if (W < 100 || H < 80) return;
                if (modNameRow >= 0) CommitModNameEdit(true);
                back.Bounds = new Rectangle(W - 106, 10, 92, 28);
                lvModified.Bounds = new Rectangle(12, 46, W - 24, Math.Max(40, H - 96));
                edit.Bounds = new Rectangle(14, H - 42, 110, 30);
                remove.Bounds = new Rectangle(132, H - 42, 110, 30);
                int w = lvModified.ClientSize.Width - 4;
                lvModified.Columns[0].Width = (int)(w * 0.36);
                lvModified.Columns[1].Width = (int)(w * 0.22);
                lvModified.Columns[2].Width = (int)(w * 0.16);
                lvModified.Columns[3].Width = Math.Max(70, w - lvModified.Columns[0].Width - lvModified.Columns[1].Width - lvModified.Columns[2].Width);
            };
            return p;
        }

        private void HideModifiedPanel()
        {
            CommitModNameEdit(true);
            if (modifiedPanel != null) modifiedPanel.Visible = false;
        }

        private void ReloadModifiedPanel()
        {
            if (lvModified == null) return;
            CommitModNameEdit(false);
            modNameRow = -1;
            if (modNameEdit != null) modNameEdit.Visible = false;
            lvModified.BeginUpdate();
            lvModified.Items.Clear();
            List<ModData> list = SnapshotModified();
            for (int i = 0; i < list.Count; i++)
            {
                ModData m = list[i];
                ListViewItem it = new ListViewItem("0x" + m.Address.ToString("X"));
                it.SubItems.Add(m.Name ?? "");
                it.SubItems.Add(ShortTypeName(m.Kind));
                it.SubItems.Add(m.Stale ? "?" : ValueUtil.BitsToString(m.Kind, m.Bits));
                it.Tag = m;
                lvModified.Items.Add(it);
            }
            lvModified.EndUpdate();
        }

        private int ModifiedHitColumn(ListViewHitTestInfo hi, int clientX)
        {
            if (hi.Item == null) return -1;
            if (hi.SubItem != null)
            {
                for (int c = 0; c < hi.Item.SubItems.Count && c < lvModified.Columns.Count; c++)
                    if (hi.SubItem == hi.Item.SubItems[c]) return c;
            }
            Rectangle rb = hi.Item.Bounds;
            int x = rb.Left;
            for (int c = 0; c < lvModified.Columns.Count; c++)
            {
                int w = lvModified.Columns[c].Width;
                if (clientX >= x && clientX < x + w) return c;
                x += w;
            }
            return -1;
        }

        private void BeginModNameEdit(int row)
        {
            if (lvModified == null || modNameEdit == null || modifiedPanel == null) return;
            if (row < 0 || row >= lvModified.Items.Count) return;
            if (modNameRow >= 0) CommitModNameEdit(true);
            ListViewItem it = lvModified.Items[row];
            ModData m = it.Tag as ModData;
            if (m == null) return;
            Rectangle rb = it.Bounds;
            int colX = rb.Left + lvModified.Columns[0].Width;
            int colW = lvModified.Columns[1].Width;
            Point screen = lvModified.PointToScreen(new Point(colX, rb.Top));
            Point hostPt = modifiedPanel.PointToClient(screen);
            int eh = Math.Max(18, modNameEdit.PreferredHeight);
            modNameEdit.Bounds = new Rectangle(hostPt.X + 3, hostPt.Y + (rb.Height - eh) / 2, Math.Max(30, colW - 6), eh);
            modNameEdit.Text = m.Name ?? "";
            modNameRow = row;
            modNameEdit.Visible = true;
            modNameEdit.BringToFront();
            modNameEdit.Focus();
            modNameEdit.SelectAll();
        }

        private void ModNameEdit_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                CommitModNameEdit(true);
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                CommitModNameEdit(false);
            }
        }

        private void CommitModNameEdit(bool save)
        {
            if (modNameRow < 0 || modNameEdit == null || modNameCommitting) return;
            modNameCommitting = true;
            try
            {
                int row = modNameRow;
                string text = modNameEdit.Text;
                modNameRow = -1;
                modNameEdit.Visible = false;
                if (!save || row < 0 || row >= lvModified.Items.Count) return;
                ModData m = lvModified.Items[row].Tag as ModData;
                if (m == null) return;
                string nm = (text ?? "").Trim();
                if (nm.Length > 8) nm = nm.Substring(0, 8);
                m.Name = nm;
                lock (modifiedData)
                {
                    for (int i = 0; i < modifiedData.Count; i++)
                    {
                        ModData md = modifiedData[i];
                        if (md.Address == m.Address && md.Kind == m.Kind) md.Name = nm;
                    }
                }
                lvModified.Items[row].SubItems[1].Text = nm;
                SyncNameToTable(m.Address, m.Kind, nm);
                lblStatus.Text = nm.Length > 0 ? Lang.F("已把名称改为 {0}。", nm) : Lang.T("已清空名称。");
            }
            finally
            {
                modNameCommitting = false;
            }
        }

        private void EditModifiedPanel()
        {
            if (lvModified == null || lvModified.SelectedItems.Count == 0) return;
            ModData m = lvModified.SelectedItems[0].Tag as ModData;
            if (m == null) return;
            string input = InputDialog.Show(this, Lang.T("修改数值"), Lang.F("输入「{0}」的新数值（{1}）：", m.Name, Lang.T(ValueUtil.DisplayName(m.Kind))), ValueUtil.BitsToString(m.Kind, m.Bits), 24, false);
            if (input == null) return;
            string err;
            if (!WriteModifiedValue(m, input, out err))
            {
                UiMessageBox.Show(this, err ?? Lang.T("修改失败"), Lang.T("提示"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            ReloadModifiedPanel();
        }

        // ---------- 已改数据：增删 / 徽标 / 主表格回写 ----------

        private void AddToModified(TableEntry en)
        {
            if (en == null) return;
            lock (modifiedData)
            {
                ModData hit = null;
                for (int i = 0; i < modifiedData.Count; i++)
                {
                    if (modifiedData[i].Address == en.Address && modifiedData[i].Kind == en.Kind) { hit = modifiedData[i]; break; }
                }
                if (hit == null)
                {
                    hit = new ModData();
                    hit.Address = en.Address;
                    hit.Kind = en.Kind;
                    hit.Name = en.Name ?? "";
                    modifiedData.Add(hit);
                }
                else
                {
                    // 表格里名称留空时，保留「已改数据」里用户自己起好的名称
                    string enName = en.Name ?? "";
                    if (enName.Length > 0 || string.IsNullOrEmpty(hit.Name)) hit.Name = enName;
                }
                hit.Bits = en.Bits;
                hit.Stale = en.Stale;
            }
            UpdateModifiedBadge();
        }

        private void UpdateModifiedBadge()
        {
            if (btnModified == null) return;
            int n;
            lock (modifiedData) { n = modifiedData.Count; }
            if (btnModified.Badge != n) { btnModified.Badge = n; btnModified.Invalidate(); }
        }

        internal List<ModData> SnapshotModified()
        {
            List<ModData> list = new List<ModData>();
            lock (modifiedData)
            {
                for (int i = 0; i < modifiedData.Count; i++)
                {
                    ModData m = modifiedData[i];
                    ModData c = new ModData();
                    c.Address = m.Address; c.Name = m.Name; c.Kind = m.Kind; c.Bits = m.Bits; c.Stale = m.Stale;
                    list.Add(c);
                }
            }
            return list;
        }

        internal void RemoveModified(ModData m)
        {
            if (m == null) return;
            lock (modifiedData)
            {
                for (int i = modifiedData.Count - 1; i >= 0; i--)
                    if (modifiedData[i].Address == m.Address && modifiedData[i].Kind == m.Kind) modifiedData.RemoveAt(i);
            }
            UpdateModifiedBadge();
        }

        /// <summary>从「已改数据」弹窗里再次修改数值：写内存、记撤销、同步地址表那一行</summary>
        internal bool WriteModifiedValue(ModData m, string text, out string error)
        {
            error = null;
            if (pm == null) { error = Lang.T("请先附加目标进程。"); return false; }
            ulong bits;
            if (!ValueUtil.TryParse(m.Kind, text, out bits))
            {
                error = Lang.F("数值格式不正确（类型是 {0}）。", Lang.T(ValueUtil.DisplayName(m.Kind)));
                return false;
            }
            ulong oldBits = m.Bits, live;
            if (pm.ReadValue(m.Address, m.Kind, out live)) oldBits = live;
            bool ok = pm.WriteValue(m.Address, m.Kind, bits);
            if (!ok) { error = Lang.T("写入失败（目标进程可能已退出，或目标内存不可写）。"); return false; }
            m.Bits = bits; m.Stale = false;
            lock (modifiedData)
            {
                for (int i = 0; i < modifiedData.Count; i++)
                    if (modifiedData[i].Address == m.Address && modifiedData[i].Kind == m.Kind) { modifiedData[i].Bits = bits; modifiedData[i].Stale = false; }
            }
            UndoRecord ur = new UndoRecord();
            ur.Address = m.Address; ur.Kind = m.Kind; ur.OldBits = oldBits; ur.NewBits = bits; ur.Name = m.Name ?? "";
            UndoHistory.Push(ur);
            lock (entries)
            {
                for (int i = 0; i < entries.Count && i < lvTable.Items.Count; i++)
                {
                    TableEntry en = entries[i];
                    if (en.Address == m.Address && en.Kind == m.Kind)
                    {
                        en.Bits = bits; en.Stale = false;
                        lvTable.Items[i].SubItems[3].Text = ValueUtil.BitsToString(en.Kind, bits);
                        lvTable.Items[i].SubItems[3].ForeColor = TextColor;
                    }
                }
            }
            lblStatus.Text = Lang.F("已把「{0}」(@{1}) 改写为 {2}。", m.Name, FormatAddress(m.Address), ValueUtil.BitsToString(m.Kind, bits));
            SetToast(Lang.T("修改成功！"), Lang.F("「{0}」已改为 {1}", m.Name, ValueUtil.BitsToString(m.Kind, bits)));
            return true;
        }

        // =====================================================================
        // 游戏变速卡片（底部左） + 存档管理（底部右）
        // =====================================================================

        private Panel BuildSpeedCard()
        {
            CardPanel card = new CardPanel();
            card.Dock = DockStyle.Fill;
            card.Radius = 16;
            card.Fill = Color.White;
            card.Border = Ui.CardBorder;
            card.ExtraPaint = delegate(Graphics g, Rectangle r)
            {
                // 黄色圆底 + 闪电
                int cx = 16, cy = 9;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(0xFF, 0xE7, 0xA8)))
                    g.FillEllipse(b, cx, cy, 22, 22);
                PointF[] bolt = new PointF[] {
                    new PointF(cx + 12f, cy + 4.5f), new PointF(cx + 7f, cy + 11.5f), new PointF(cx + 10.5f, cy + 11.5f),
                    new PointF(cx + 9.5f, cy + 17.5f), new PointF(cx + 15f, cy + 10f), new PointF(cx + 11.5f, cy + 10f) };
                using (SolidBrush b = new SolidBrush(Color.FromArgb(0xF5, 0x9E, 0x0B)))
                    g.FillPolygon(b, bolt);
            };

            lblSpeedCaption = MakeLabel("游戏变速", 0, 0, TextColor, new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold));
            card.Controls.Add(lblSpeedCaption);
            lblSpeedNowCaption = MakeLabel("当前速度：", 0, 0, SubText, fBase);
            card.Controls.Add(lblSpeedNowCaption);

            lblSpeedValue = new Label();
            lblSpeedValue.AutoSize = false;
            lblSpeedValue.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);
            lblSpeedValue.ForeColor = Accent;
            lblSpeedValue.BackColor = Color.Transparent;
            lblSpeedValue.TextAlign = ContentAlignment.MiddleLeft;
            lblSpeedValue.Text = SpeedUtil.Format(SpeedUtil.FactorFromSlider(SpeedUtil.SliderFromFactor(2.0)));
            card.Controls.Add(lblSpeedValue);

            btnSpeedMinus = new SoftButton();
            btnSpeedMinus.Text = "−";
            btnSpeedMinus.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            btnSpeedMinus.BackColor = Ui.Soft;
            btnSpeedMinus.HoverBack = Ui.AccentSoft;
            btnSpeedMinus.ForeColor = TextColor;
            btnSpeedMinus.Radius = 14;
            btnSpeedMinus.Name = "btnSpeedMinus";
            btnSpeedMinus.Click += delegate { if (trkSpeed != null) trkSpeed.Value = trkSpeed.Value - 30; };
            card.Controls.Add(btnSpeedMinus);

            trkSpeed = new SliderBar();
            trkSpeed.Minimum = 0;
            trkSpeed.Maximum = SpeedUtil.SliderMax;
            trkSpeed.Value = SpeedUtil.SliderFromFactor(2.0);
            trkSpeed.ValueChanged += TrkSpeed_ValueChanged;
            card.Controls.Add(trkSpeed);

            btnSpeedPlus = new SoftButton();
            btnSpeedPlus.Text = "+";
            btnSpeedPlus.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            btnSpeedPlus.BackColor = Ui.Soft;
            btnSpeedPlus.HoverBack = Ui.AccentSoft;
            btnSpeedPlus.ForeColor = TextColor;
            btnSpeedPlus.Radius = 14;
            btnSpeedPlus.Name = "btnSpeedPlus";
            btnSpeedPlus.Click += delegate { if (trkSpeed != null) trkSpeed.Value = trkSpeed.Value + 30; };
            card.Controls.Add(btnSpeedPlus);

            btnSpeedApply = MakeButton("开启 / 应用", Accent, AccentDark, Color.White, 0, 0, 86, 26, BtnSpeedApply_Click);
            ((SoftButton)btnSpeedApply).Radius = 13;
            btnSpeedApply.Font = fSmall;
            card.Controls.Add(btnSpeedApply);

            btnSpeedReset = MakeButton("恢复正常", SoftBtn, Ui.AccentSoft, TextColor, 0, 0, 76, 26, BtnSpeedReset_Click);
            ((SoftButton)btnSpeedReset).Radius = 13;
            btnSpeedReset.Font = fSmall;
            card.Controls.Add(btnSpeedReset);

            lblSpeedStatus = new Label();
            lblSpeedStatus.AutoSize = false;
            lblSpeedStatus.TextAlign = ContentAlignment.MiddleLeft;
            lblSpeedStatus.ForeColor = SubText;
            lblSpeedStatus.BackColor = Color.Transparent;
            lblSpeedStatus.Font = fSmall;
            lblSpeedStatus.Text = Lang.T("未开启（附加进程后可用）");
            card.Controls.Add(lblSpeedStatus);

            card.Resize += delegate { LayoutSpeedCard(); };
            return card;
        }

        private Label lblSpeedCaption, lblSpeedNowCaption;

        private void LayoutSpeedCard()
        {
            if (speedCardHost == null || trkSpeed == null || btnSpeedApply == null || btnSpeedReset == null) return;
            int cw = speedCardHost.ClientSize.Width;
            int ch = speedCardHost.ClientSize.Height;
            if (cw <= 0 || ch <= 0) return;

            lblSpeedCaption.Location = new Point(44, 9);
            int nowX = Math.Max(110, lblSpeedCaption.Right + 10);
            lblSpeedNowCaption.Location = new Point(nowX, 12);
            lblSpeedValue.Bounds = new Rectangle(lblSpeedNowCaption.Right + 2, 9, 64, 24);

            int applyW = Math.Max(80, TextRenderer.MeasureText(btnSpeedApply.Text, btnSpeedApply.Font).Width + 20);
            int resetW = Math.Max(70, TextRenderer.MeasureText(btnSpeedReset.Text, btnSpeedReset.Font).Width + 20);
            btnSpeedReset.Bounds = new Rectangle(cw - 12 - resetW, 8, resetW, 26);
            btnSpeedApply.Bounds = new Rectangle(btnSpeedReset.Left - 6 - applyW, 8, applyW, 26);

            int rowY = 38;
            btnSpeedMinus.Bounds = new Rectangle(14, rowY, 28, 28);
            btnSpeedPlus.Bounds = new Rectangle(cw - 14 - 28, rowY, 28, 28);
            int sliderX = btnSpeedMinus.Right + 10;
            int sliderW = btnSpeedPlus.Left - 10 - sliderX;
            trkSpeed.Bounds = new Rectangle(sliderX, rowY - 1, Math.Max(60, sliderW), 30);
            lblSpeedStatus.Bounds = new Rectangle(16, ch - 18, Math.Max(40, cw - 32), 16);
        }
        // =====================================================================
        // 标签（全部 / 金币 / 血量 / 攻击力 / 其他 / 自定义恢复的）
        // =====================================================================

        private void RebuildSlotTabs()
        {
            slotTabs.SuspendLayout();
            slotTabs.Controls.Clear();
            slotButtons.Clear();
            if (btnTabAll != null) slotTabs.Controls.Add(btnTabAll);
            for (int i = 0; i < slots.Count; i++)
            {
                ScanSlot s = slots[i];
                if (s.Builtin && s.BuiltinKey == 3) continue;
                SoftButton b = new SoftButton();
                b.Text = s.Name;
                b.Name = "btnSlot" + i;
                b.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);
                b.Radius = 14;
                b.Size = new Size(Math.Max(64, TextRenderer.MeasureText(s.Name, b.Font).Width + 28), 32);
                b.Margin = new Padding(0, 0, 4, 0);
                b.TabStop = false;
                b.Tag = s;
                b.Click += SlotButton_Click;
                b.MouseUp += SlotButton_MouseUp;
                slotTabs.Controls.Add(b);
                slotButtons.Add(b);
                if (tipSlot != null)
                {
                    string tipText = s.Builtin
                        ? Lang.F("{0}（右键可重命名）", s.Name)
                        : Lang.F("{0}（右键可重命名 / 删除）", s.Name);
                    tipSlot.SetToolTip(b, tipText);
                }
            }
            if (btnAddFunction == null)
            {
                btnAddFunction = new SoftButton();
                btnAddFunction.Name = "btnAddFunction";
                btnAddFunction.Text = Lang.T("添加功能");
                btnAddFunction.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);
                btnAddFunction.ForeColor = Accent;
                btnAddFunction.BackColor = Color.Transparent;
                btnAddFunction.HoverBack = Ui.AccentSoft;
                btnAddFunction.Radius = 14;
                btnAddFunction.Click += BtnAddSlot_Click;
            }
            btnAddFunction.Size = new Size(Math.Max(88, TextRenderer.MeasureText(btnAddFunction.Text, btnAddFunction.Font).Width + 28), 32);
            btnAddFunction.Margin = new Padding(0, 0, 4, 0);
            slotTabs.Controls.Add(btnAddFunction);
            slotTabs.ResumeLayout();
            UpdateSlotTabStyles();
        }

        private void UpdateSlotTabStyles()
        {
            if (btnTabAll != null)
            {
                btnTabAll.Text = Lang.T("全部");
                btnTabAll.BackColor = showAllView ? Accent : Color.Transparent;
                btnTabAll.ForeColor = showAllView ? Color.White : SubText;
                btnTabAll.HoverBack = showAllView ? AccentDark : Ui.AccentSoft;
                btnTabAll.Invalidate();
            }
            for (int i = 0; i < slotButtons.Count; i++)
            {
                ScanSlot s = slotButtons[i].Tag as ScanSlot;
                bool cur = !showAllView && s == current;
                SoftButton b = slotButtons[i] as SoftButton;
                slotButtons[i].BackColor = cur ? Accent : Color.Transparent;
                slotButtons[i].ForeColor = cur ? Color.White : SubText;
                if (b != null)
                {
                    b.HoverBack = cur ? AccentDark : Ui.AccentSoft;
                    b.Invalidate();
                }
            }
        }

        private void EnterAllView()
        {
            if (scanRunning) return;
            HideModifiedPanel();
            if (showAllView) return;
            SaveUiToSlot();
            showAllView = true;
            RebuildResultsView();
            UpdateSlotTabStyles();
            UpdateScanButtonState();
            lblScanInfo.Text = Lang.T("「全部」= 汇总查看所有分类已找到的地址；也可以直接在这里输入数值点「首次扫描」。");
        }

        /// <summary>在「全部」视图里按地址反查它属于哪个分类</summary>
        private ScanSlot FindSlotForAddress(long addr)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                ScanSlot s = slots[i];
                if (!s.HasScan || s.Addrs == null) continue;
                if (Array.IndexOf(s.Addrs, addr) >= 0) return s;
            }
            return null;
        }

        /// <summary>切换目标时重置所有分类的结果；「全部」视图也回到默认分类</summary>
        private void ResetAllView()
        {
            HideModifiedPanel();
            showAllView = true;   // 默认停留在「全部」
            UpdateSlotTabStyles();
        }
    }

    /// <summary>「已改数据」弹窗：列出勾选过 / 修改过的地址，双击可再次修改数值</summary>
    internal class ModifiedDataDialog : Form
    {
        private readonly MainForm owner;
        private ListView lv;
        private readonly List<MainForm.ModData> items;

        public ModifiedDataDialog(MainForm ownerForm)
        {
            owner = ownerForm;
            this.Text = Lang.T("已改数据（双击可再次修改）");
            this.ClientSize = new Size(520, 340);
            this.MinimumSize = new Size(440, 280);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Ui.Card;
            this.Font = Ui.FBase;
            this.ShowInTaskbar = false;

            Label title = new Label();
            title.Text = Lang.T("已改数据");
            title.Font = Ui.FTitle;
            title.ForeColor = Ui.Text;
            title.AutoSize = true;
            title.Location = new Point(14, 12);
            this.Controls.Add(title);

            Label tip = new Label();
            tip.Text = Lang.T("勾选或修改过的地址会自动收进这里；双击一行即可再次修改数值。");
            tip.Font = Ui.FSmall;
            tip.ForeColor = Ui.Sub;
            tip.AutoSize = true;
            tip.Location = new Point(14, 36);
            this.Controls.Add(tip);

            lv = new ListView();
            lv.View = View.Details;
            lv.FullRowSelect = true;
            lv.HideSelection = false;
            lv.MultiSelect = false;
            lv.BorderStyle = BorderStyle.FixedSingle;
            lv.Font = Ui.FBase;
            lv.ForeColor = Ui.Text;
            lv.BackColor = Ui.Card;
            lv.Location = new Point(14, 64);
            lv.Size = new Size(492, 210);
            lv.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            lv.Columns.Add(Lang.T("地址"), 170);
            lv.Columns.Add(Lang.T("名称"), 110);
            lv.Columns.Add(Lang.T("类型"), 80);
            lv.Columns.Add(Lang.T("当前值"), 150);
            lv.DoubleClick += delegate { EditSelected(); };
            this.Controls.Add(lv);

            Button btnEdit = MakeBtn(Lang.T("修改数值…"), Ui.Accent, Color.White, 14, 0);
            btnEdit.Click += delegate { EditSelected(); };
            this.Controls.Add(btnEdit);

            Button btnRemove = MakeBtn(Lang.T("从列表移除"), Ui.Soft, Ui.Text, 120, 0);
            btnRemove.Click += delegate { RemoveSelected(); };
            this.Controls.Add(btnRemove);

            Button btnClose = MakeBtn(Lang.T("关闭"), Ui.Soft, Ui.Text, 406, 0);
            btnClose.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnClose.Click += delegate { this.Close(); };
            this.Controls.Add(btnClose);

            this.Resize += delegate
            {
                btnClose.Location = new Point(this.ClientSize.Width - 14 - btnClose.Width, this.ClientSize.Height - 14 - btnClose.Height);
            };

            items = owner.SnapshotModified();
            Reload(null);
            this.Shown += delegate { Ui.ApplyThemeToForm(this); lv.Invalidate(); };
        }

        private Button MakeBtn(string text, Color back, Color fore, int x, int y)
        {
            SoftButton b = new SoftButton();
            b.Text = text;
            b.BackColor = back;
            b.ForeColor = fore;
            b.Radius = 12;
            b.Font = Ui.FBase;
            b.Size = new Size(96, 32);
            b.Location = new Point(x, this.ClientSize.Height - 14 - 32);
            return b;
        }

        private void Reload(MainForm.ModData keep)
        {
            lv.BeginUpdate();
            lv.Items.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                MainForm.ModData m = items[i];
                ListViewItem it = new ListViewItem(FormatAddr(m.Address));
                it.SubItems.Add(m.Name ?? "");
                it.SubItems.Add(Lang.T(ValueUtil.DisplayName(m.Kind)));
                it.SubItems.Add(m.Stale ? "?" : ValueUtil.BitsToString(m.Kind, m.Bits));
                it.Tag = m;
                lv.Items.Add(it);
                if (keep != null && keep.Address == m.Address && keep.Kind == m.Kind) it.Selected = true;
            }
            lv.EndUpdate();
        }

        private static string FormatAddr(long a)
        {
            return "0x" + a.ToString("X");
        }

        private MainForm.ModData Selected()
        {
            if (lv.SelectedItems.Count == 0) return null;
            return lv.SelectedItems[0].Tag as MainForm.ModData;
        }

        private void EditSelected()
        {
            MainForm.ModData m = Selected();
            if (m == null) return;
            string input = InputDialog.Show(this, Lang.T("修改数值"), Lang.F("输入「{0}」的新数值（{1}）：", m.Name, Lang.T(ValueUtil.DisplayName(m.Kind))), ValueUtil.BitsToString(m.Kind, m.Bits), 24, false);
            if (input == null) return;
            string err;
            if (!owner.WriteModifiedValue(m, input, out err))
            {
                UiMessageBox.Show(this, err ?? Lang.T("修改失败"), Lang.T("提示"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Reload(m);
        }

        private void RemoveSelected()
        {
            MainForm.ModData m = Selected();
            if (m == null) return;
            owner.RemoveModified(m);
            items.Remove(m);
            Reload(null);
        }
    }
}