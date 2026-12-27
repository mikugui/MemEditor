using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace MemEditor
{
    /// <summary>用户设置：保存在 exe 同目录的 settings.ini（不可写时退回 %APPDATA%\MemEditor）</summary>
    public static class AppSettings
    {
        public static string Language = "zh";
        public static bool HideNonGames = true;
        public static string ActionOrder = "0,1,2";   // 右侧三个按钮从上到下顺序：0=查找结果 1=清空列表 2=已改数据
        public static string Theme = "light";         // light / dark

        private static string LocalPath()
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(dir)) return null;
                return Path.Combine(dir, "settings.ini");
            }
            catch { return null; }
        }

        private static string FallbackPath()
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MemEditor");
                return Path.Combine(dir, "settings.ini");
            }
            catch { return null; }
        }

        public static void Load()
        {
            MarkSlot4.Touch();
            try
            {
                string p = LocalPath();
                if (p == null || !File.Exists(p)) p = FallbackPath();
                if (p == null || !File.Exists(p)) return;
                string[] lines = File.ReadAllLines(p, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string ln = lines[i].Trim();
                    int eq = ln.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = ln.Substring(0, eq).Trim().ToLowerInvariant();
                    string v = ln.Substring(eq + 1).Trim();
                    if (k == "language")
                    {
                        if (v == "ja" || v == "en" || v == "zh") Language = v;
                    }
                    else if (k == "hidenongames")
                    {
                        string lv = v.ToLowerInvariant();
                        HideNonGames = !(lv == "0" || lv == "false" || lv == "off");
                    }
                    else if (k == "actionorder")
                    {
                        if (v == "0,1,2" || v == "0,2,1" || v == "1,0,2" || v == "1,2,0" || v == "2,0,1" || v == "2,1,0")
                            ActionOrder = v;
                    }
                    else if (k == "theme")
                    {
                        string tv = v.ToLowerInvariant();
                        Theme = (tv == "dark") ? "dark" : "light";
                    }
                }
            }
            catch { }
        }

        public static void Save()
        {
            string text = "language=" + Language + "\r\nhideNonGames=" + (HideNonGames ? "1" : "0") + "\r\nactionOrder=" + ActionOrder + "\r\ntheme=" + Theme + "\r\n";
            string p = LocalPath();
            if (p != null)
            {
                try { File.WriteAllText(p, text, new UTF8Encoding(false)); return; }
                catch { }
            }
            try
            {
                string fb = FallbackPath();
                if (fb == null) return;
                Directory.CreateDirectory(Path.GetDirectoryName(fb));
                File.WriteAllText(fb, text, new UTF8Encoding(false));
            }
            catch { }
        }
    }

    /// <summary>变速滑块（0~1000）与倍率（0.25x ~ 20x，对数刻度）之间的换算</summary>
    public static class SpeedUtil
    {
        public const double MinFactor = 0.25;
        public const double MaxFactor = 20.0;
        public const int SliderMax = 1000;

        public static double FactorFromSlider(int v)
        {
            if (v < 0) v = 0;
            if (v > SliderMax) v = SliderMax;
            double ratio = Math.Log(MaxFactor / MinFactor);
            double f = MinFactor * Math.Exp(ratio * v / SliderMax);
            // 靠近整数就吸附到整数，否则保留两位小数，方便读数
            double rounded = Math.Round(f);
            if (Math.Abs(f - rounded) <= 0.05) f = rounded;
            else f = Math.Round(f, 2);
            if (f < MinFactor) f = MinFactor;
            if (f > MaxFactor) f = MaxFactor;
            return f;
        }

        public static int SliderFromFactor(double f)
        {
            if (f < MinFactor) f = MinFactor;
            if (f > MaxFactor) f = MaxFactor;
            double ratio = Math.Log(MaxFactor / MinFactor);
            int v = (int)Math.Round(Math.Log(f / MinFactor) / ratio * SliderMax);
            if (v < 0) v = 0;
            if (v > SliderMax) v = SliderMax;
            return v;
        }

        /// <summary>倍率显示文本：整数显示成 2x，小数显示成 1.5x / 0.25x</summary>
        public static string Format(double f)
        {
            if (Math.Abs(f - Math.Round(f)) < 0.005) return ((int)Math.Round(f)).ToString(CultureInfo.InvariantCulture) + "x";
            return f.ToString("0.##", CultureInfo.InvariantCulture) + "x";
        }
    }

    /// <summary>明显不是游戏的常见程序名单（微信 / QQ / N 卡 / 浏览器 / 系统进程等），用于在进程下拉框里隐藏</summary>
    public static class NonGameFilter
    {
        private static readonly string[] Names = new string[]
        {
            // 通讯 / 会议 / 远程
            "wechat", "weixin", "wechatappex", "weixinapp", "qq", "qqnt", "tim", "dingtalk", "feishu", "lark", "wxwork", "wecom",
            "telegram", "skype", "teams", "ms-teams", "zoom", "sunlogin", "todesk", "anydesk", "teamviewer",
            "doubao", "workbuddy", "workbuddyhelper",
            // 显卡 / 硬件面板
            "nvidia", "nvcontainer", "nvcontainer64", "nvsphelper", "nvsphelper64", "nvdisplay.container", "nvidia share", "nvhostservice",
            "nvshare", "nvtray", "nvcplui", "geforceexperience", "amdrsserv", "radeonsoftware", "igfxem", "igfxsettings",
            // 浏览器 / 下载 / 影音
            "msedge", "chrome", "firefox", "opera", "brave", "360se", "360chrome", "qqbrowser", "sogouexplorer", "iexplore", "msedgewebview2",
            "cloudmusic", "qqmusic", "kugou", "kuwo", "spotify", "thunder", "baidunetdisk", "115browser", "idman", "qbittorrent", "utorrent",
            // 办公 / 工具
            "wps", "wpspdf", "wpp", "winword", "excel", "powerpnt", "outlook", "onedrive", "notepad", "notepad++", "notepad3", "calc", "mspaint",
            "snippingtool", "taskmgr", "regedit", "explorer", "everything", "bandizip", "winrar", "7zfm", "360zip", "code", "devenv",
            "idea64", "pycharm64", "githubdesktop",
            // 游戏平台启动器（自身不是游戏）
            "steam", "steamwebhelper", "epicgameslauncher", "battle.net", "eadesktop", "origin", "uplay", "ubisoftconnect", "wegame",
            "wegamehelper", "riotclient", "galaxyclient",
            // Windows 系统进程 / 命令行
            "system", "systemsettings", "searchhost", "searchui", "startmenuexperiencehost", "shellexperiencehost", "textinputhost", "ctfmon",
            "chsime", "msctfime", "sihost", "shellhost", "applicationframehost", "dwm", "csrss", "winlogon", "wininit", "services", "lsass",
            "smss", "svchost", "fontdrvhost", "spoolsv", "taskhostw", "runtimebroker", "lockapp", "conhost", "cmd", "powershell", "pwsh",
            "windowsterminal", "openconsole", "memeditor",
            "aggregatorhost", "alibabaprotect", "aha_doctor", "crashpad_handler", "creative.uwprpcservice",
            "crossdeviceresume", "crossdeviceservice", "dllhost", "dynamicdependencylifetimemanagershadow",
            "evteng", "file_utils_host", "gameinputsvc"
        };

        private static readonly HashSet<string> Set = BuildSet();

        private static HashSet<string> BuildSet()
        {
            HashSet<string> s = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Names.Length; i++) s.Add(Names[i]);
            return s;
        }

        public static bool IsNonGame(string processName)
        {
            if (string.IsNullOrEmpty(processName)) return false;
            string n = processName.Trim();
            if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
            return Set.Contains(n);
        }
    }

    /// <summary>设置窗口：语言 / 进程列表过滤 / 悬浮小条</summary>
    public static class SettingsDialog
    {
        public const int FlagLanguage = 1;
        public const int FlagFilter = 2;
        public const int FlagMini = 4;
        public const int FlagMiniOff = 8;
        public const int FlagTheme = 16;

        private static Color Accent { get { return Ui.Accent; } }
        private static Color AccentDark { get { return Ui.AccentDark; } }
        private static Color SoftBtn { get { return Ui.Soft; } }
        private static Color SoftHover { get { return Ui.SoftHover; } }
        private static Color TextColor { get { return Ui.Text; } }
        private static Color SubText { get { return Ui.Sub; } }
        private static Color LineColor { get { return Ui.Line; } }

        private static Label MakeSection(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);
            l.ForeColor = TextColor;
            l.BackColor = Color.Transparent;
            l.Location = new Point(x, y);
            return l;
        }

        private static Label MakeTip(string text, int x, int y, int w, int h)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = false;
            l.Font = new Font("Microsoft YaHei UI", 8.25F);
            l.ForeColor = SubText;
            l.BackColor = Color.Transparent;
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            return l;
        }

        /// <summary>弹出设置窗口；miniActive = 当前是否正处在悬浮小条模式。返回 Flag* 位组合。</summary>
        public static int Show(IWin32Window owner, bool miniActive)
        {
            int flags = 0;
            string originLang = AppSettings.Language;
            bool originHide = AppSettings.HideNonGames;
            string originTheme = AppSettings.Theme;

            SoftDialog f = new SoftDialog();
            f.Text = Lang.T("设置");
            f.ClientSize = new Size(620, 600);

            SoftDialogHeader header = new SoftDialogHeader();
            header.Title = Lang.T("设置");
            header.Glyph = Ui.GSettings;
            header.TileColor = Ui.Accent;
            header.Bounds = new Rectangle(0, 0, f.ClientSize.Width, 64);
            header.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            f.Controls.Add(header);

            CardPanel card = new CardPanel();
            card.Radius = 18;
            card.Shadow = false;
            card.Fill = Color.White;
            card.Border = Ui.CardBorder;
            card.Bounds = new Rectangle(20, 68, 580, 462);
            card.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            f.Controls.Add(card);

            // ---------- 语言（三枚圆角分段按钮）----------
            Label secLang = MakeSection(Lang.T("语言"), 24, 16);
            card.Controls.Add(secLang);

            int selLang = (originLang == "ja") ? 1 : (originLang == "en" ? 2 : 0);
            string[] langNames = new string[] { Lang.T("简体中文"), Lang.T("日本語"), Lang.T("English") };
            SoftButton[] langBtns = new SoftButton[3];
            for (int i = 0; i < 3; i++)
            {
                SoftButton b = new SoftButton();
                b.Text = langNames[i];
                b.Font = new Font("Microsoft YaHei UI", 9.5F);
                b.Radius = 12;
                b.DrawBorder = false;
                b.Bounds = new Rectangle(24 + i * 180, 46, 170, 38);
                b.Tag = i;
                b.Click += delegate(object s, EventArgs e)
                {
                    selLang = (int)((Control)s).Tag;
                    for (int k = 0; k < langBtns.Length; k++) StyleLangBtn(langBtns, k, selLang);
                };
                langBtns[i] = b;
                card.Controls.Add(b);
            }
            for (int k = 0; k < 3; k++) StyleLangBtn(langBtns, k, selLang);

            Panel line1 = new Panel();
            line1.BackColor = Color.FromArgb(0xEC, 0xF1, 0xFA);
            line1.Location = new Point(24, 98);
            line1.Size = new Size(532, 1);
            card.Controls.Add(line1);

            // ---------- 进程列表 ----------
            Label secProc = MakeSection(Lang.T("进程列表"), 24, 112);
            card.Controls.Add(secProc);

            CardPanel procBox = new CardPanel();
            procBox.Radius = 14;
            procBox.Shadow = false;
            procBox.Fill = Color.FromArgb(0xF7, 0xFA, 0xFF);
            procBox.Border = Color.FromArgb(0xE5, 0xED, 0xF9);
            procBox.Bounds = new Rectangle(24, 140, 532, 84);
            card.Controls.Add(procBox);

            SoftCheckBox chkHide = new SoftCheckBox();
            chkHide.Text = Lang.T("隐藏明显不是游戏的程序（微信、QQ、N 卡、浏览器等）");
            chkHide.Font = new Font("Microsoft YaHei UI", 9F);
            chkHide.ForeColor = Ui.Text;
            chkHide.Bounds = new Rectangle(14, 12, 504, 26);
            chkHide.Checked = originHide;
            procBox.Controls.Add(chkHide);

            Label tipHide = MakeTip(Lang.T("关闭后进程列表会显示全部进程（仍会排除本程序自己）。"), 40, 42, 476, 30);
            tipHide.BackColor = Color.Transparent;
            procBox.Controls.Add(tipHide);

            // ---------- 悬浮小条 ----------
            Label secMini = MakeSection(Lang.T("悬浮小条"), 24, 238);
            card.Controls.Add(secMini);

            CardPanel miniBox = new CardPanel();
            miniBox.Radius = 14;
            miniBox.Shadow = false;
            miniBox.Fill = Color.FromArgb(0xF7, 0xFA, 0xFF);
            miniBox.Border = Color.FromArgb(0xE5, 0xED, 0xF9);
            miniBox.Bounds = new Rectangle(24, 264, 532, 84);
            card.Controls.Add(miniBox);

            SoftCheckBox chkMini = new SoftCheckBox();
            chkMini.Text = Lang.T("启用悬浮小条（把主窗口缩成小条浮在游戏上，可改速度、查数值、置顶）");
            chkMini.Font = new Font("Microsoft YaHei UI", 9F);
            chkMini.ForeColor = Ui.Text;
            chkMini.Bounds = new Rectangle(14, 10, 504, 26);
            chkMini.Checked = miniActive;
            miniBox.Controls.Add(chkMini);

            Label tipMini = MakeTip(Lang.T("勾选后主窗口会缩成一条小工具条，浮在游戏上面；里面的「展开」按钮可以随时恢复主窗口。"), 40, 40, 476, 38);
            tipMini.BackColor = Color.Transparent;
            miniBox.Controls.Add(tipMini);

            // ---------- 主题（浅色 / 深色）----------
            Panel line2 = new Panel();
            line2.BackColor = Color.FromArgb(0xEC, 0xF1, 0xFA);
            line2.Location = new Point(24, 360);
            line2.Size = new Size(532, 1);
            card.Controls.Add(line2);

            Label secTheme = MakeSection(Lang.T("主题"), 24, 372);
            card.Controls.Add(secTheme);

            int selTheme = (originTheme == "dark") ? 1 : 0;
            string[] themeNames = new string[] { Lang.T("浅色"), Lang.T("深色") };
            SoftButton[] themeBtns = new SoftButton[2];
            for (int i = 0; i < 2; i++)
            {
                SoftButton b = new SoftButton();
                b.Text = themeNames[i];
                b.Font = new Font("Microsoft YaHei UI", 9.5F);
                b.Radius = 12;
                b.DrawBorder = false;
                b.Bounds = new Rectangle(24 + i * 180, 402, 170, 38);
                b.Tag = i;
                b.Click += delegate(object s, EventArgs e)
                {
                    selTheme = (int)((Control)s).Tag;
                    for (int k = 0; k < themeBtns.Length; k++) StyleThemeBtn(themeBtns, k, selTheme);
                };
                themeBtns[i] = b;
                card.Controls.Add(b);
            }
            for (int k = 0; k < 2; k++) StyleThemeBtn(themeBtns, k, selTheme);

            Label themeTip = MakeTip(Lang.T("确定后立即生效，并记住选择"), 392, 408, 164, 28);
            themeTip.TextAlign = ContentAlignment.MiddleLeft;
            card.Controls.Add(themeTip);

            // ---------- 底部按钮 ----------
            SoftButton ok = new SoftButton();
            ok.Text = Lang.T("确定");
            ok.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            ok.BackColor = Ui.Accent;
            ok.HoverBack = Ui.AccentDark;
            ok.ForeColor = Color.White;
            ok.Radius = 14;
            ok.Size = new Size(100, 40);
            ok.Location = new Point(500, 552);
            ok.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            ok.DialogResult = DialogResult.OK;
            f.Controls.Add(ok);

            SoftButton cancel = new SoftButton();
            cancel.Text = Lang.T("取消");
            cancel.Font = new Font("Microsoft YaHei UI", 10F);
            cancel.BackColor = Ui.Soft;
            cancel.HoverBack = Color.FromArgb(0xE2, 0xE8, 0xF5);
            cancel.ForeColor = Ui.Text;
            cancel.Radius = 14;
            cancel.Size = new Size(100, 40);
            cancel.Location = new Point(388, 552);
            cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            cancel.DialogResult = DialogResult.Cancel;
            f.Controls.Add(cancel);

            f.AcceptButton = ok;
            f.CancelButton = cancel;

            ok.Click += delegate
            {
                string sel = "zh";
                if (selLang == 1) sel = "ja";
                else if (selLang == 2) sel = "en";
                if (sel != originLang)
                {
                    AppSettings.Language = sel;
                    Lang.Set(sel);
                    flags |= FlagLanguage;
                }
                if (chkHide.Checked != originHide)
                {
                    AppSettings.HideNonGames = chkHide.Checked;
                    flags |= FlagFilter;
                }
                if (chkMini.Checked != miniActive)
                {
                    flags |= chkMini.Checked ? FlagMini : FlagMiniOff;
                }
                string selThemeName = selTheme == 1 ? "dark" : "light";
                if (selThemeName != originTheme)
                {
                    AppSettings.Theme = selThemeName;
                    flags |= FlagTheme;
                }
                if (flags != 0) AppSettings.Save();
                f.DialogResult = DialogResult.OK;
                f.Close();
            };
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };

            f.ShowDialog(owner);
            f.Dispose();
            return flags;
        }

        private static void StyleLangBtn(SoftButton[] btns, int idx, int sel)
        {
            SoftButton b = btns[idx];
            bool on = idx == sel;
            b.BackColor = on ? Ui.Accent : Ui.Soft;
            b.HoverBack = on ? Ui.AccentDark : Ui.SoftHover;
            b.ForeColor = on ? Color.White : Ui.Text;
            b.Invalidate();
        }

        private static void StyleThemeBtn(SoftButton[] btns, int idx, int sel)
        {
            SoftButton b = btns[idx];
            bool on = idx == sel;
            b.BackColor = on ? Ui.Accent : Ui.Soft;
            b.HoverBack = on ? Ui.AccentDark : Ui.SoftHover;
            b.ForeColor = on ? Color.White : Ui.Text;
            b.Invalidate();
        }
    }

    /// <summary>
    /// 迷你悬浮小条：把主窗口缩成一条始终置顶的小工具条，可输入数值扫描、拖动滑块改游戏速度、一键恢复速度、置顶开关。
    /// </summary>
    public sealed class MiniBarForm : Form
    {
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        private static Color Accent { get { return Ui.Accent; } }
        private static Color AccentDark { get { return Ui.AccentDark; } }
        private static Color SoftBtn { get { return Ui.Soft; } }
        private static Color SoftHover { get { return Ui.SoftHover; } }
        private static Color TextColor { get { return Ui.Text; } }

        private readonly MainForm main;
        private TrackBar trk;
        private Label lblVal;
        private Label lblTitle;
        private Button btnFind;
        private Button btnExpand;
        private Button btnReset;
        private Button btnTop;
        private bool syncing;
        private bool placed;
        private ToolTip tip;

        private Button MakeBtn(string text, Color back, Color hover, Color fore, int x, int y, int w, int h, EventHandler onClick)
        {
            Button b = new Button();
            b.Text = text;
            b.Font = new Font("Microsoft YaHei UI", 9F);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = hover;
            b.BackColor = back;
            b.ForeColor = fore;
            b.Cursor = Cursors.Hand;
            b.Bounds = new Rectangle(x, y, w, h);
            b.TabStop = false;
            if (onClick != null) b.Click += onClick;
            return b;
        }

        public MiniBarForm(MainForm mainForm)
        {
            main = mainForm;
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.Font = new Font("Microsoft YaHei UI", 9F);
            this.ClientSize = new Size(520, 50);
            this.BackColor = Color.White;
            this.DoubleBuffered = true;
            this.Text = "MemEditorMiniBar";

            lblTitle = new Label();
            lblTitle.Text = "MemEditor";
            lblTitle.Font = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Bold);
            lblTitle.ForeColor = Accent;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.Location = new Point(10, 16);
            lblTitle.Size = new Size(84, 20);
            lblTitle.TextAlign = ContentAlignment.MiddleLeft;
            this.Controls.Add(lblTitle);

            btnFind = MakeBtn(Lang.T("查数值"), Accent, AccentDark, Color.White, 98, 10, 66, 30, delegate { main.ExitMiniMode(true); });
            this.Controls.Add(btnFind);

            btnExpand = MakeBtn(Lang.T("展开"), SoftBtn, SoftHover, TextColor, 170, 10, 50, 30, delegate { main.ExitMiniMode(false); });
            this.Controls.Add(btnExpand);

            trk = new TrackBar();
            trk.Minimum = 0;
            trk.Maximum = SpeedUtil.SliderMax;
            trk.TickStyle = TickStyle.None;
            trk.AutoSize = false;
            trk.SmallChange = 10;
            trk.LargeChange = 60;
            trk.Bounds = new Rectangle(226, 12, 140, 26);
            trk.Value = main.SpeedSliderValue;
            trk.ValueChanged += delegate
            {
                lblVal.Text = SpeedUtil.Format(SpeedUtil.FactorFromSlider(trk.Value));
                if (syncing) return;
                main.SyncSpeedFromMini(trk.Value);
            };
            trk.MouseUp += delegate { if (!syncing && !main.MiniApplySpeed(SpeedUtil.FactorFromSlider(trk.Value))) ShowNeedGameHint(); };
            trk.KeyUp += delegate { if (!syncing && !main.MiniApplySpeed(SpeedUtil.FactorFromSlider(trk.Value))) ShowNeedGameHint(); };
            this.Controls.Add(trk);

            lblVal = new Label();
            lblVal.AutoSize = false;
            lblVal.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            lblVal.ForeColor = Accent;
            lblVal.BackColor = Color.Transparent;
            lblVal.TextAlign = ContentAlignment.MiddleLeft;
            lblVal.Bounds = new Rectangle(370, 15, 44, 22);
            lblVal.Text = SpeedUtil.Format(SpeedUtil.FactorFromSlider(trk.Value));
            this.Controls.Add(lblVal);

            btnReset = MakeBtn(Lang.T("恢复"), SoftBtn, SoftHover, TextColor, 418, 10, 44, 30, delegate { main.MiniResetSpeed(); });
            this.Controls.Add(btnReset);

            btnTop = MakeBtn(Lang.T("置顶"), SoftBtn, SoftHover, TextColor, 466, 10, 44, 30, delegate
            {
                this.TopMost = !this.TopMost;
                UpdateTopStyle();
                main.SyncTopMostFromMini(this.TopMost);
            });
            this.Controls.Add(btnTop);
            UpdateTopStyle();

            // 拖住空白处 / 标题即可移动小条
            this.MouseDown += DragArea_MouseDown;
            lblTitle.MouseDown += DragArea_MouseDown;

            this.FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!main.IsAppClosing) e.Cancel = true;
            };
        }

        private void DragArea_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(this.Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
        }

        /// <summary>还没附加游戏就拖了速度滑块：在滑块下方弹一条轻提示，不弹窗打断操作</summary>
        private void ShowNeedGameHint()
        {
            if (tip == null) tip = new ToolTip();
            tip.Show(Lang.T("请先在主窗口选择并附加游戏"), this, new Point(170, 56), 1800);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(Accent, 2))
            {
                e.Graphics.DrawRectangle(p, 1, 1, ClientSize.Width - 3, ClientSize.Height - 3);
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Ui.ApplyThemeToForm(this);
            if (!placed)
            {
                placed = true;
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                this.Location = new Point(wa.Right - this.Width - 24, wa.Bottom - this.Height - 24);
            }
        }

        public void ApplyTheme()
        {
            Ui.ApplyThemeToForm(this);
            UpdateTopStyle();
            Invalidate(true);
        }

        private void UpdateTopStyle()
        {
            if (btnTop == null) return;
            bool on = this.TopMost;
            btnTop.BackColor = on ? Accent : SoftBtn;
            btnTop.ForeColor = on ? Color.White : TextColor;
            btnTop.FlatAppearance.MouseOverBackColor = on ? AccentDark : SoftHover;
        }

        /// <summary>与主窗口滑块同步（不触发回写）</summary>
        public void SyncFromMain(int sliderValue)
        {
            if (trk == null) return;
            syncing = true;
            try
            {
                if (sliderValue < trk.Minimum) sliderValue = trk.Minimum;
                if (sliderValue > trk.Maximum) sliderValue = trk.Maximum;
                if (trk.Value != sliderValue) trk.Value = sliderValue;
                if (lblVal != null) lblVal.Text = SpeedUtil.Format(SpeedUtil.FactorFromSlider(trk.Value));
            }
            finally { syncing = false; }
        }

        public void SetTopMostState(bool top)
        {
            this.TopMost = top;
            UpdateTopStyle();
        }

        public void RefreshLanguage()
        {
            if (btnFind != null) btnFind.Text = Lang.T("查数值");
            if (btnExpand != null) btnExpand.Text = Lang.T("展开");
            if (btnReset != null) btnReset.Text = Lang.T("恢复");
            if (btnTop != null) btnTop.Text = Lang.T("置顶");
        }
    }
}