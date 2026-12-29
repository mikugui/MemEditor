using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Cache;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace MemEditor
{
    /// <summary>软件版本与公开地址（集中放这里，关于页与更新检查共用）</summary>
    public static class AppInfo
    {
        public const string Version = "8.4";
        public const string GitHubUser = "mikugui";
        public const string RepoName = "MemEditor";
        public const string RepoUrl = "https://github.com/mikugui/MemEditor";
        public const string ReleasesUrl = RepoUrl + "/releases/latest";
        public const string IssuesUrl = RepoUrl + "/issues";
        public const string StarUrl = RepoUrl;
        public const string DefaultBaiduUrl = "https://pan.baidu.com/s/1nSBbC6zhqRtfY3cbouL0hg?pwd=7pb1";
        public const string DefaultBaiduCode = "7pb1";

        // 从 GitHub 的 update.json 同步过来的最新下载链接；取不到时回退到上面内置的默认链接
        private static readonly object LinkGate = new object();
        private static string remoteBaiduUrl = "";
        private static string remoteBaiduCode = "";
        private static string remoteReleaseUrl = "";

        public static string BaiduUrl
        {
            get { lock (LinkGate) return remoteBaiduUrl.Length > 0 ? remoteBaiduUrl : DefaultBaiduUrl; }
        }
        public static string BaiduCode
        {
            get { lock (LinkGate) return remoteBaiduCode.Length > 0 ? remoteBaiduCode : DefaultBaiduCode; }
        }
        public static string CurrentReleaseUrl
        {
            get { lock (LinkGate) return remoteReleaseUrl.Length > 0 ? remoteReleaseUrl : ReleasesUrl; }
        }
        // 「分享软件」按钮点击后复制到剪贴板的内容：百度网盘放前面，GitHub 放后面（都跟随 update.json 同步）。
        public static string ShareUrl
        {
            get
            {
                lock (LinkGate)
                {
                    string bu = remoteBaiduUrl.Length > 0 ? remoteBaiduUrl : DefaultBaiduUrl;
                    string bc = remoteBaiduCode.Length > 0 ? remoteBaiduCode : DefaultBaiduCode;
                    string ru = remoteReleaseUrl.Length > 0 ? remoteReleaseUrl : ReleasesUrl;
                    return "百度网盘：" + bu + " 提取码：" + bc + "\r\n" + "GitHub：" + ru;
                }
            }
        }

        public static bool IsAllowedBaiduUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            url = url.Trim();
            if (url.Length < 24 || url.Length > 300) return false;
            if (url.IndexOfAny(new char[] { '\r', '\n', ' ', '\t', '"', '\'' }) >= 0) return false;
            return url.StartsWith("https://pan.baidu.com/", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("http://pan.baidu.com/", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsAllowedBaiduCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            code = code.Trim();
            if (code.Length < 1 || code.Length > 16) return false;
            for (int i = 0; i < code.Length; i++)
            {
                char c = code[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
                if (!ok) return false;
            }
            return true;
        }

        public static string ExtractBaiduCode(string url)
        {
            if (string.IsNullOrEmpty(url)) return "";
            try
            {
                int q = url.IndexOf('?');
                if (q < 0) return "";
                string[] parts = url.Substring(q + 1).Split('&');
                for (int i = 0; i < parts.Length; i++)
                {
                    int eq = parts[i].IndexOf('=');
                    if (eq <= 0) continue;
                    string k = parts[i].Substring(0, eq);
                    if (!string.Equals(k, "pwd", StringComparison.OrdinalIgnoreCase)) continue;
                    string v = parts[i].Substring(eq + 1).Trim();
                    if (IsAllowedBaiduCode(v)) return v;
                }
            }
            catch { }
            return "";
        }

        public static bool IsAllowedReleaseUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            // 只允许打开本仓库的 GitHub 页面，避免 update.json 被填成外部链接
            if (url.Equals(RepoUrl, StringComparison.OrdinalIgnoreCase)) return true;
            if (url.StartsWith(RepoUrl + "/", StringComparison.OrdinalIgnoreCase)) return true;
            // 允许本地更新检查测试时使用 127.0.0.1 地址
            string overrideUrl = null;
            try { overrideUrl = Environment.GetEnvironmentVariable("MEMEDITOR_UPDATE_FEED"); } catch { }
            if (!string.IsNullOrEmpty(overrideUrl) && url.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static string CacheLocalPath()
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(dir)) return null;
                return Path.Combine(dir, "links.ini");
            }
            catch { return null; }
        }

        private static string CacheFallbackPath()
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MemEditor");
                return Path.Combine(dir, "links.ini");
            }
            catch { return null; }
        }

        public static void LoadCachedLinks()
        {
            try
            {
                string p = CacheLocalPath();
                if (p == null || !File.Exists(p)) p = CacheFallbackPath();
                if (p == null || !File.Exists(p)) return;
                string[] lines = File.ReadAllLines(p, Encoding.UTF8);
                string bu = "", bc = "", ru = "";
                for (int i = 0; i < lines.Length; i++)
                {
                    string ln = lines[i].Trim();
                    int eq = ln.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = ln.Substring(0, eq).Trim().ToLowerInvariant();
                    string v = ln.Substring(eq + 1).Trim();
                    if (k == "baiduurl") bu = v;
                    else if (k == "baiducode") bc = v;
                    else if (k == "releaseurl") ru = v;
                }
                ApplyRemoteLinksCore(bu, bc, ru, false);
            }
            catch { }
        }

        private static void SaveCachedLinks()
        {
            string bu, bc, ru;
            lock (LinkGate) { bu = remoteBaiduUrl; bc = remoteBaiduCode; ru = remoteReleaseUrl; }
            string text = "baiduUrl=" + bu + "\r\nbaiduCode=" + bc + "\r\nreleaseUrl=" + ru + "\r\n";
            string p = CacheLocalPath();
            if (p != null)
            {
                try { File.WriteAllText(p, text, new UTF8Encoding(false)); return; }
                catch { }
            }
            try
            {
                string fb = CacheFallbackPath();
                if (fb == null) return;
                Directory.CreateDirectory(Path.GetDirectoryName(fb));
                File.WriteAllText(fb, text, new UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>用从 update.json 读到的最新链接刷新软件内链接，并缓存到本地 links.ini</summary>
        public static void ApplyRemoteLinks(string baiduUrl, string baiduCode, string releaseUrl)
        {
            ApplyRemoteLinksCore(baiduUrl, baiduCode, releaseUrl, true);
        }

        private static void ApplyRemoteLinksCore(string baiduUrl, string baiduCode, string releaseUrl, bool persist)
        {
            bool changed = false;
            lock (LinkGate)
            {
                if (!string.IsNullOrEmpty(baiduUrl) && IsAllowedBaiduUrl(baiduUrl))
                {
                    string bu = baiduUrl.Trim();
                    string bc = IsAllowedBaiduCode(baiduCode) ? baiduCode.Trim() : ExtractBaiduCode(bu);
                    if (bc.Length == 0) bc = DefaultBaiduCode;
                    if (!string.Equals(bu, remoteBaiduUrl, StringComparison.OrdinalIgnoreCase) || !string.Equals(bc, remoteBaiduCode, StringComparison.OrdinalIgnoreCase))
                    {
                        remoteBaiduUrl = bu;
                        remoteBaiduCode = bc;
                        changed = true;
                    }
                }
                if (!string.IsNullOrEmpty(releaseUrl) && IsAllowedReleaseUrl(releaseUrl))
                {
                    string ru = releaseUrl.Trim();
                    if (ru.Equals(ReleasesUrl, StringComparison.OrdinalIgnoreCase)) ru = ""; // 和默认一致就不必单独缓存
                    if (!string.Equals(ru, remoteReleaseUrl, StringComparison.OrdinalIgnoreCase))
                    {
                        remoteReleaseUrl = ru;
                        changed = true;
                    }
                }
            }
            if (changed && persist) SaveCachedLinks();
        }

        public static readonly string[] UpdateManifestUrls = new string[]
        {
            "https://raw.githubusercontent.com/mikugui/MemEditor/main/update.json",
            "https://cdn.jsdelivr.net/gh/mikugui/MemEditor@main/update.json",
            "https://raw.githubusercontent.com/mikugui/MemEditor/master/update.json"
        };
    }

    public sealed class UpdateInfo
    {
        public string Version = "";
        public bool Force;
        public string Notes = "";
        public string ReleaseUrl = AppInfo.ReleasesUrl;
        public string BaiduUrl = "";
        public string BaiduCode = "";
    }

    public static class VersionCompare
    {
        public static int Compare(string a, string b)
        {
            int[] pa = Parse(a), pb = Parse(b);
            int n = Math.Max(pa.Length, pb.Length);
            for (int i = 0; i < n; i++)
            {
                int x = i < pa.Length ? pa[i] : 0;
                int y = i < pb.Length ? pb[i] : 0;
                if (x != y) return x < y ? -1 : 1;
            }
            return 0;
        }

        private static int[] Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return new int[0];
            s = s.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase) || s.StartsWith("V", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            int cut = s.IndexOfAny(new char[] { '-', '+', ' ', '\t' });
            if (cut >= 0) s = s.Substring(0, cut);
            string[] parts = s.Split('.');
            List<int> list = new List<int>();
            for (int i = 0; i < parts.Length; i++)
            {
                int v = 0;
                int.TryParse(parts[i], out v);
                list.Add(v);
            }
            return list.ToArray();
        }
    }

    /// <summary>
    /// 联网检查 GitHub 仓库根目录的 update.json。
    /// 只在成功读取并解析出更高版本号时提示；断网、超时、解析失败一律静默放行。
    /// update.json 字段：version（最新版本号）、force（true=强制更新）、notes（更新说明）、releaseUrl（可选，仅允许指向本仓库）。
    /// </summary>
    public static class UpdateChecker
    {
        private static readonly object Gate = new object();
        private static bool startupCheckStarted;
        private static string lastStartupNotified = "";

        public static void CheckOnStartup(Form owner)
        {
            if (owner == null) return;
            lock (Gate)
            {
                if (startupCheckStarted) return;
                startupCheckStarted = true;
            }
            CheckAsync(owner, delegate(UpdateInfo info, string error)
            {
                if (owner.IsDisposed) return;
                if (info == null) return;
                if (VersionCompare.Compare(info.Version, AppInfo.Version) <= 0) return;
                lock (Gate)
                {
                    if (lastStartupNotified == info.Version) return;
                    lastStartupNotified = info.Version;
                }
                UpdateDialog.Show(owner, info);
            });
        }

        /// <summary>后台检查；回调保证回到 context 所在 UI 线程。info 为 null 表示检查失败。</summary>
        public static void CheckAsync(Form context, Action<UpdateInfo, string> done)
        {
            if (context == null || done == null) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateInfo info = null;
                string error = null;
                try
                {
                    info = Fetch();
                    if (info == null) error = Lang.T("检查更新失败，请检查网络后重试。");
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
                try
                {
                    if (context.IsDisposed || !context.IsHandleCreated) return;
                    context.BeginInvoke((MethodInvoker)delegate
                    {
                        if (context.IsDisposed) return;
                        done(info, error);
                    });
                }
                catch { }
            });
        }

        public static UpdateInfo Fetch()
        {
            MarkSlot2.Touch();
            string[] urls = AppInfo.UpdateManifestUrls;
            string overrideUrl = null;
            try { overrideUrl = Environment.GetEnvironmentVariable("MEMEDITOR_UPDATE_FEED"); } catch { }
            if (!string.IsNullOrEmpty(overrideUrl)) urls = new string[] { overrideUrl };

            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // Tls12
            }
            catch { }

            for (int i = 0; i < urls.Length; i++)
            {
                string json = Download(urls[i]);
                if (string.IsNullOrEmpty(json)) continue;
                UpdateInfo info = Parse(json);
                if (info != null)
                {
                    // 不管版本是否更新，只要成功读到 update.json 就同步最新下载链接
                    try { AppInfo.ApplyRemoteLinks(info.BaiduUrl, info.BaiduCode, info.ReleaseUrl); } catch { }
                    return info;
                }
            }
            return null;
        }

        private static string Download(string url)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = 3200;
                req.ReadWriteTimeout = 3200;
                req.UserAgent = "MemEditor/" + AppInfo.Version;
                if (url.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase) || url.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase))
                    req.Proxy = null;
                req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    if (resp.StatusCode != HttpStatusCode.OK) return null;
                    using (Stream s = resp.GetResponseStream())
                    using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                        return sr.ReadToEnd();
                }
            }
            catch { return null; }
        }

        private static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return "";
            if (v is string) return (string)v;
            return Convert.ToString(v);
        }

        private static UpdateInfo Parse(string json)
        {
            try
            {
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = 256 * 1024;
                Dictionary<string, object> d = js.DeserializeObject(json) as Dictionary<string, object>;
                if (d == null) return null;
                string ver = Str(d, "version").Trim();
                if (ver.Length == 0) return null;
                UpdateInfo info = new UpdateInfo();
                info.Version = ver;
                string fs = Str(d, "force").Trim().ToLowerInvariant();
                info.Force = (fs == "true" || fs == "1" || fs == "yes");
                info.Notes = Str(d, "notes").Replace("\r\n", "\n").Replace("\r", "\n");
                string rel = Str(d, "releaseUrl").Trim();
                if (!AppInfo.IsAllowedReleaseUrl(rel)) rel = AppInfo.ReleasesUrl;
                info.ReleaseUrl = rel;
                // 可选：同步百度网盘下载链接和提取码（不填或格式不对时沿用内置 / 上次缓存的链接）
                string bu = Str(d, "baiduUrl").Trim();
                if (AppInfo.IsAllowedBaiduUrl(bu))
                {
                    info.BaiduUrl = bu;
                    string bc = Str(d, "baiduCode").Trim();
                    if (!AppInfo.IsAllowedBaiduCode(bc)) bc = AppInfo.ExtractBaiduCode(bu);
                    info.BaiduCode = bc;
                }
                return info;
            }
            catch { return null; }
        }

        public static bool OpenUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(url);
                psi.UseShellExecute = true;
                Process.Start(psi);
                return true;
            }
            catch { return false; }
        }
    }

    /// <summary>「关于」浅蓝圆角弹窗：版本、GitHub 链接、点 Star、检查更新、免责声明</summary>
    public static class AboutDialog
    {
        private static Color LinkColor { get { return Ui.Accent; } }
        private static Color SubColor { get { return Ui.Sub; } }
        private static Color TextColor { get { return Ui.Text; } }

        private static Label MakeLabel(string text, int x, int y, int w, int h, float size, FontStyle style, Color color, ContentAlignment align)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = false;
            l.Font = new Font("Microsoft YaHei UI", size, style);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            l.TextAlign = align;
            return l;
        }

        private static LinkLabel MakeLink(string text, int x, int y, int w, string url)
        {
            LinkLabel l = new LinkLabel();
            l.Text = text;
            l.AutoSize = false;
            l.Font = new Font("Microsoft YaHei UI", 10F);
            l.LinkColor = LinkColor;
            l.VisitedLinkColor = LinkColor;
            l.ActiveLinkColor = Ui.AccentDark;
            l.LinkBehavior = LinkBehavior.HoverUnderline;
            l.BackColor = Color.Transparent;
            l.Location = new Point(x, y);
            l.Size = new Size(w, 24);
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Cursor = Cursors.Hand;
            l.TabStop = false;
            l.Click += delegate { UpdateChecker.OpenUrl(url); };
            return l;
        }

        public static void Show(IWin32Window owner)
        {
            MarkSlot3.Touch();
            SoftDialog f = new SoftDialog();
            f.Text = Lang.T("关于 MemEditor");
            f.ClientSize = new Size(620, 574);

            SoftDialogHeader header = new SoftDialogHeader();
            header.Title = Lang.T("关于 MemEditor");
            header.Glyph = Ui.GInfo;
            header.TileColor = Ui.Accent;
            header.Bounds = new Rectangle(0, 0, f.ClientSize.Width, 64);
            header.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            f.Controls.Add(header);

            CardPanel card = new CardPanel();
            card.Radius = 18;
            card.Shadow = false;
            card.Fill = Color.White;
            card.Border = Ui.CardBorder;
            card.Bounds = new Rectangle(20, 76, 580, 410);
            card.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            f.Controls.Add(card);

            Label title = MakeLabel("MemEditor", 28, 16, 208, 38, 21F, FontStyle.Bold, TextColor, ContentAlignment.MiddleLeft);
            card.Controls.Add(title);

            Label ver = MakeLabel("v" + AppInfo.Version, 236, 25, 120, 24, 10.5F, FontStyle.Bold, Ui.Accent, ContentAlignment.MiddleLeft);
            card.Controls.Add(ver);

            Label sub = MakeLabel(Lang.T("简单的游戏内存修改小工具"), 30, 56, 500, 24, 9.5F, FontStyle.Regular, SubColor, ContentAlignment.MiddleLeft);
            card.Controls.Add(sub);

            Panel line = new Panel();
            line.BackColor = Color.FromArgb(0xEC, 0xF1, 0xFA);
            line.Location = new Point(24, 88);
            line.Size = new Size(532, 1);
            card.Controls.Add(line);

            // ---------- GitHub 链接 / 百度网盘下载 ----------
            card.Controls.Add(MakeLabel(Lang.T("GitHub 仓库"), 28, 102, 110, 24, 9.5F, FontStyle.Bold, TextColor, ContentAlignment.MiddleLeft));
            card.Controls.Add(MakeLink("github.com/" + AppInfo.GitHubUser + "/" + AppInfo.RepoName, 140, 100, 416, AppInfo.RepoUrl));

            card.Controls.Add(MakeLabel(Lang.T("百度网盘"), 28, 136, 110, 24, 9.5F, FontStyle.Bold, TextColor, ContentAlignment.MiddleLeft));
            string baiduText = Lang.F("点击打开百度网盘（提取码：{0}）", AppInfo.BaiduCode);
            card.Controls.Add(MakeLink(baiduText, 140, 134, 416, AppInfo.BaiduUrl));

            card.Controls.Add(MakeLabel(Lang.T("更新日志"), 28, 170, 110, 24, 9.5F, FontStyle.Bold, TextColor, ContentAlignment.MiddleLeft));
            card.Controls.Add(MakeLink(Lang.T("查看 Releases 发布页"), 140, 168, 416, AppInfo.CurrentReleaseUrl));

            card.Controls.Add(MakeLabel(Lang.T("问题反馈"), 28, 204, 110, 24, 9.5F, FontStyle.Bold, TextColor, ContentAlignment.MiddleLeft));
            card.Controls.Add(MakeLink(Lang.T("在 GitHub 提交 Issue"), 140, 202, 416, AppInfo.IssuesUrl));

            // ---------- 点 Star + 检查更新 ----------
            SoftButton star = new SoftButton();
            star.Text = Lang.T("★ 去 GitHub 点个 Star");
            star.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            star.BackColor = Color.FromArgb(0xEA, 0xF2, 0xFF);
            star.HoverBack = Color.FromArgb(0xDB, 0xE9, 0xFF);
            star.ForeColor = Ui.Accent;
            star.Radius = 14;
            star.DrawBorder = true;
            star.BorderCol = Color.FromArgb(0xCF, 0xDF, 0xFA);
            star.Size = new Size(214, 40);
            star.Location = new Point(28, 242);
            star.Cursor = Cursors.Hand;
            star.TabStop = false;
            star.Click += delegate
            {
                if (!UpdateChecker.OpenUrl(AppInfo.StarUrl))
                    ShowStatus(card, Lang.T("无法打开浏览器，请手动访问 GitHub 仓库。"));
            };
            card.Controls.Add(star);

            Label status = MakeLabel(Lang.T("点「检查更新」查看是否有新版本。"), 256, 242, 300, 40, 8.5F, FontStyle.Regular, SubColor, ContentAlignment.MiddleLeft);
            status.Name = "lblAboutStatus";
            card.Controls.Add(status);

            // ---------- 免责声明 ----------
            CardPanel discBox = new CardPanel();
            discBox.Radius = 14;
            discBox.Shadow = false;
            discBox.Fill = Color.FromArgb(0xF7, 0xFA, 0xFF);
            discBox.Border = Color.FromArgb(0xE5, 0xED, 0xF9);
            discBox.Bounds = new Rectangle(24, 298, 532, 92);
            card.Controls.Add(discBox);

            Label discTitle = MakeLabel(Lang.T("免责声明"), 14, 8, 480, 20, 8.75F, FontStyle.Bold, TextColor, ContentAlignment.MiddleLeft);
            discBox.Controls.Add(discTitle);
            Label disc = MakeLabel(Lang.T("本工具仅用于单机游戏 / 自己的程序的调试与学习，请勿用于网络游戏或绕过游戏规则。\r\n使用本软件产生的任何后果由使用者自行承担，作者不承担相关责任。"), 14, 28, 504, 58, 8.25F, FontStyle.Regular, SubColor, ContentAlignment.TopLeft);
            discBox.Controls.Add(disc);

            // ---------- 底部按钮 ----------
            SoftButton close = new SoftButton();
            close.Text = Lang.T("关闭");
            close.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            close.BackColor = Ui.Accent;
            close.HoverBack = Ui.AccentDark;
            close.ForeColor = Color.White;
            close.Radius = 14;
            close.Size = new Size(100, 40);
            close.Location = new Point(500, 508);
            close.DialogResult = DialogResult.Cancel;
            f.Controls.Add(close);

            SoftButton check = new SoftButton();
            check.Text = Lang.T("检查更新");
            check.Font = new Font("Microsoft YaHei UI", 10F);
            check.BackColor = Ui.Soft;
            check.HoverBack = Color.FromArgb(0xE2, 0xE8, 0xF5);
            check.ForeColor = Ui.Text;
            check.Radius = 14;
            check.Size = new Size(112, 40);
            check.Location = new Point(378, 508);
            f.Controls.Add(check);

            f.CancelButton = close;

            check.Click += delegate
            {
                if (!check.Enabled) return;
                check.Enabled = false;
                status.ForeColor = SubColor;
                status.Text = Lang.T("正在检查更新…");
                UpdateChecker.CheckAsync(f, delegate(UpdateInfo info, string error)
                {
                    if (f.IsDisposed) return;
                    check.Enabled = true;
                    if (info == null)
                    {
                        status.ForeColor = Ui.OrangeText;
                        status.Text = Lang.T("检查更新失败，请检查网络后重试。");
                        return;
                    }
                    if (VersionCompare.Compare(info.Version, AppInfo.Version) <= 0)
                    {
                        status.ForeColor = Ui.Green;
                        status.Text = Lang.F("当前已是最新版本（v{0}）。", AppInfo.Version);
                        return;
                    }
                    status.ForeColor = Ui.Accent;
                    status.Text = Lang.F("发现新版本 v{0}", info.Version);
                    UpdateDialog.Show(f, info);
                });
            };

            f.ShowDialog(owner);
            f.Dispose();
        }

        private static void ShowStatus(CardPanel card, string text)
        {
            Control[] cs = card.Controls.Find("lblAboutStatus", true);
            if (cs.Length > 0 && cs[0] is Label)
            {
                Label l = (Label)cs[0];
                l.ForeColor = Ui.OrangeText;
                l.Text = text;
            }
        }
    }

    /// <summary>发现新版本弹窗；Force=true 时不可关闭，只能打开发布页或退出</summary>
    public static class UpdateDialog
    {
        public static void Show(IWin32Window owner, UpdateInfo info)
        {
            bool force = info != null && info.Force;

            SoftDialog f = new SoftDialog();
            f.Text = force ? Lang.T("需要更新") : Lang.T("发现新版本");
            f.ClientSize = new Size(600, 424);

            SoftDialogHeader header = new SoftDialogHeader();
            header.Title = force ? Lang.T("需要更新") : Lang.T("发现新版本");
            header.Glyph = Ui.GRefresh;
            header.TileColor = force ? Ui.Orange : Ui.Accent;
            header.Bounds = new Rectangle(0, 0, f.ClientSize.Width, 64);
            header.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            if (force) header.CloseButton.Visible = false;
            f.Controls.Add(header);

            CardPanel card = new CardPanel();
            card.Radius = 18;
            card.Shadow = false;
            card.Fill = Color.White;
            card.Border = Ui.CardBorder;
            card.Bounds = new Rectangle(20, 76, 560, 266);
            card.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            f.Controls.Add(card);

            Label headLine = new Label();
            headLine.Text = Lang.F("当前版本 v{0} → 最新版本 v{1}", AppInfo.Version, info.Version);
            headLine.AutoSize = false;
            headLine.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
            headLine.ForeColor = force ? Ui.OrangeText : Ui.Accent;
            headLine.BackColor = Color.Transparent;
            headLine.Location = new Point(26, 18);
            headLine.Size = new Size(508, 26);
            headLine.TextAlign = ContentAlignment.MiddleLeft;
            card.Controls.Add(headLine);

            Label notesTitle = new Label();
            notesTitle.Text = Lang.T("更新内容");
            notesTitle.AutoSize = false;
            notesTitle.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            notesTitle.ForeColor = Ui.Text;
            notesTitle.BackColor = Color.Transparent;
            notesTitle.Location = new Point(26, 52);
            notesTitle.Size = new Size(200, 22);
            notesTitle.TextAlign = ContentAlignment.MiddleLeft;
            card.Controls.Add(notesTitle);

            TextBox notes = new TextBox();
            notes.Multiline = true;
            notes.ReadOnly = true;
            notes.BorderStyle = BorderStyle.None;
            notes.BackColor = Color.White;
            notes.ForeColor = Ui.Text;
            notes.Font = new Font("Microsoft YaHei UI", 9.25F);
            notes.ScrollBars = ScrollBars.Vertical;
            notes.Location = new Point(24, 80);
            notes.Size = new Size(512, 126);
            notes.TabStop = false;
            string nt = info.Notes != null ? info.Notes.Trim() : "";
            if (nt.Length == 0) nt = Lang.T("本次更新没有填写更新说明，请前往发布页查看。");
            notes.Text = nt.Replace("\n", "\r\n");
            card.Controls.Add(notes);

            if (force)
            {
                CardPanel warnBox = new CardPanel();
                warnBox.Radius = 12;
                warnBox.Shadow = false;
                warnBox.Fill = Ui.OrangeBg;
                warnBox.Border = Ui.OrangeBorder;
                warnBox.Bounds = new Rectangle(24, 212, 512, 40);
                card.Controls.Add(warnBox);

                Label warn = new Label();
                warn.Text = Lang.T("当前版本已停止使用，请先更新到最新版本。");
                warn.AutoSize = false;
                warn.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
                warn.ForeColor = Ui.OrangeText;
                warn.BackColor = Color.Transparent;
                warn.Location = new Point(14, 0);
                warn.Size = new Size(484, 40);
                warn.TextAlign = ContentAlignment.MiddleLeft;
                warnBox.Controls.Add(warn);
            }
            else
            {
                Label tip = new Label();
                tip.Text = Lang.T("更新不会自动下载，请前往发布页手动下载最新版本。");
                tip.AutoSize = false;
                tip.Font = new Font("Microsoft YaHei UI", 8.5F);
                tip.ForeColor = Color.FromArgb(0x7E, 0x8A, 0xA3);
                tip.BackColor = Color.Transparent;
                tip.Location = new Point(26, 212);
                tip.Size = new Size(508, 40);
                tip.TextAlign = ContentAlignment.MiddleLeft;
                card.Controls.Add(tip);
            }

            // ---------- 底部按钮 ----------
            bool allowClose = false;
            if (force)
            {
                f.FormClosing += delegate(object s, FormClosingEventArgs e)
                {
                    if (!allowClose) e.Cancel = true;
                };
            }

            SoftButton open = new SoftButton();
            open.Text = Lang.T("打开发布页");
            open.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            open.BackColor = Ui.Accent;
            open.HoverBack = Ui.AccentDark;
            open.ForeColor = Color.White;
            open.Radius = 14;
            open.Size = new Size(110, 40);
            open.Location = new Point(470, 360);
            open.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            open.Click += delegate
            {
                if (!UpdateChecker.OpenUrl(info.ReleaseUrl))
                    UiMessageBox.Show(f, Lang.T("无法打开浏览器，请手动访问 GitHub 仓库。"), Lang.T("发现新版本"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            f.Controls.Add(open);

            SoftButton second = new SoftButton();
            second.Font = new Font("Microsoft YaHei UI", 10F);
            second.BackColor = Ui.Soft;
            second.HoverBack = Color.FromArgb(0xE2, 0xE8, 0xF5);
            second.ForeColor = Ui.Text;
            second.Radius = 14;
            second.Size = new Size(104, 40);
            second.Location = new Point(356, 360);
            second.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            f.Controls.Add(second);

            if (force)
            {
                second.Text = Lang.T("退出");
                second.Click += delegate
                {
                    allowClose = true;
                    f.DialogResult = DialogResult.Abort;
                    f.Close();
                    try
                    {
                        // 强制更新点「退出」：把所有还打开的窗口（主窗口/关于等）一起关掉，确保进程真正退出
                        List<Form> opens = new List<Form>();
                        foreach (Form frm in Application.OpenForms) opens.Add(frm);
                        for (int i = opens.Count - 1; i >= 0; i--)
                        {
                            Form of = opens[i];
                            if (of != null && of != f && !of.IsDisposed)
                            {
                                try { of.Close(); } catch { }
                            }
                        }
                        Application.Exit();
                    }
                    catch { }
                };
            }
            else
            {
                second.Text = Lang.T("暂不更新");
                second.DialogResult = DialogResult.Cancel;
                second.Click += delegate
                {
                    f.DialogResult = DialogResult.Cancel;
                    f.Close();
                };
                f.CancelButton = second;
            }

            f.ShowDialog(owner);
            f.Dispose();
        }
    }
}