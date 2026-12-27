using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MemEditor
{
    /// <summary>新版视觉规范：支持浅色 / 深色两套配色（浅蓝软萌 / 深灰黑 + 橙蓝二次元点缀）</summary>
    internal static class Ui
    {
        public static bool IsDark = false;

        private static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }
        public static Color Pick(Color light, Color dark) { return IsDark ? dark : light; }

        public static Color PageTop { get { return IsDark ? C(0x12, 0x14, 0x1C) : C(0xEA, 0xF1, 0xFE); } }
        public static Color PageBottom { get { return IsDark ? C(0x17, 0x1A, 0x24) : C(0xF5, 0xF8, 0xFF); } }
        public static Color Card { get { return IsDark ? C(0x1E, 0x22, 0x2E) : Color.White; } }
        public static Color CardBorder { get { return IsDark ? C(0x30, 0x37, 0x48) : C(0xE0, 0xE8, 0xF6); } }
        public static Color Accent { get { return IsDark ? C(0x4C, 0x9B, 0xFF) : C(0x2F, 0x7B, 0xFF); } }
        public static Color AccentDark { get { return IsDark ? C(0x2E, 0x7B, 0xE8) : C(0x1F, 0x5F, 0xE8); } }
        public static Color AccentSoft { get { return IsDark ? C(0x23, 0x32, 0x4D) : C(0xE4, 0xEE, 0xFF); } }
        public static Color Text { get { return IsDark ? C(0xEE, 0xF2, 0xFA) : C(0x22, 0x2C, 0x44); } }
        public static Color Sub { get { return IsDark ? C(0xA3, 0xAE, 0xC2) : C(0x7E, 0x8A, 0xA3); } }
        public static Color Hint { get { return IsDark ? C(0x76, 0x83, 0x9A) : C(0x9C, 0xA7, 0xBC); } }
        public static Color Soft { get { return IsDark ? C(0x26, 0x2C, 0x3A) : C(0xEE, 0xF2, 0xFA); } }
        public static Color Green { get { return IsDark ? C(0x3C, 0xD0, 0x7A) : C(0x16, 0xA8, 0x4E); } }
        public static Color GreenBg { get { return IsDark ? C(0x17, 0x33, 0x25) : C(0xE7, 0xF9, 0xEF); } }
        public static Color GreenBorder { get { return IsDark ? C(0x2B, 0x5A, 0x40) : C(0xC2, 0xEE, 0xD3); } }
        public static Color Orange { get { return IsDark ? C(0xF5, 0xA6, 0x23) : C(0xE8, 0x8A, 0x1A); } }
        public static Color OrangeText { get { return IsDark ? C(0xFF, 0xC9, 0x78) : C(0x8A, 0x4D, 0x0C); } }
        public static Color OrangeBg { get { return IsDark ? C(0x33, 0x28, 0x1A) : C(0xFF, 0xF4, 0xE2); } }
        public static Color OrangeBorder { get { return IsDark ? C(0x5A, 0x45, 0x26) : C(0xF7, 0xDF, 0xB8); } }
        public static Color Danger { get { return IsDark ? C(0xFF, 0x6B, 0x5E) : C(0xC0, 0x39, 0x2B); } }

        public static Color SidebarBg { get { return IsDark ? C(0x1B, 0x1F, 0x2B) : C(0xEB, 0xEE, 0xFD); } }
        public static Color SidebarBorder { get { return IsDark ? C(0x2A, 0x30, 0x40) : C(0xDA, 0xE5, 0xF8); } }
        public static Color NavBg { get { return IsDark ? C(0x20, 0x26, 0x35) : C(0xF8, 0xFB, 0xFF); } }
        public static Color NavBorder { get { return IsDark ? C(0x32, 0x3A, 0x4E) : C(0xE1, 0xEA, 0xF9); } }
        public static Color CardAlt { get { return IsDark ? C(0x24, 0x29, 0x36) : C(0xF7, 0xFA, 0xFF); } }
        public static Color CardAltBorder { get { return IsDark ? C(0x34, 0x3C, 0x50) : C(0xE5, 0xED, 0xF9); } }
        public static Color SoftHover { get { return IsDark ? C(0x2F, 0x36, 0x48) : C(0xE2, 0xE8, 0xF5); } }
        public static Color InputBg { get { return IsDark ? C(0x1B, 0x1F, 0x2A) : Color.White; } }
        public static Color InputBorder { get { return IsDark ? C(0x3A, 0x4A, 0x63) : C(0xC9, 0xD9, 0xF5); } }
        public static Color TableHeaderBg { get { return IsDark ? C(0x24, 0x2A, 0x38) : C(0xFB, 0xFC, 0xFF); } }
        public static Color TableHeaderLine { get { return IsDark ? C(0x32, 0x3B, 0x4E) : C(0xE2, 0xEA, 0xF6); } }
        public static Color TableRowAlt { get { return IsDark ? C(0x22, 0x27, 0x36) : C(0xF9, 0xFB, 0xFF); } }
        public static Color TableRowSel { get { return IsDark ? C(0x26, 0x3B, 0x5E) : C(0xE4, 0xF0, 0xFF); } }
        public static Color HeroTop { get { return IsDark ? C(0x1D, 0x2B, 0x43) : C(0xD5, 0xE6, 0xFF); } }
        public static Color HeroBottom { get { return IsDark ? C(0x1A, 0x22, 0x33) : C(0xE9, 0xF1, 0xFF); } }
        public static Color HeroBorder { get { return IsDark ? C(0x2E, 0x41, 0x60) : C(0xC6, 0xDB, 0xFF); } }
        public static Color DialogBorder { get { return IsDark ? C(0x2E, 0x36, 0x48) : C(0xD4, 0xE1, 0xF5); } }
        public static Color Line { get { return IsDark ? C(0x2C, 0x33, 0x44) : C(0xEC, 0xF1, 0xFA); } }
        public static Color SuccessText { get { return IsDark ? C(0x6F, 0xE0, 0x9F) : C(0x17, 0x7A, 0x43); } }
        public static Color OrangeSub { get { return IsDark ? C(0xD6, 0xA5, 0x6E) : C(0x8A, 0x5C, 0x2A); } }
        public static Color IconIdle { get { return IsDark ? C(0x7F, 0x8C, 0xA3) : C(0xA6, 0xAE, 0xBA); } }
        public static Color CloseBg { get { return IsDark ? C(0x27, 0x2E, 0x3D) : C(0xE9, 0xF0, 0xFC); } }
        public static Color CloseHover { get { return IsDark ? C(0x3A, 0x23, 0x28) : C(0xFF, 0xE7, 0xE7); } }
        public static Color CloseFg { get { return IsDark ? C(0xFF, 0x8A, 0x8A) : C(0xC8, 0x48, 0x48); } }
        public static Color BadgeBg { get { return IsDark ? C(0x2A, 0x3F, 0x5F) : C(0xE3, 0xEE, 0xFF); } }
        public static Color DisabledBtn { get { return IsDark ? C(0x35, 0x3D, 0x50) : C(0xC9, 0xD4, 0xE6); } }

        public static void SetTheme(bool dark) { IsDark = dark; }
        public static void SetTheme(string theme) { IsDark = string.Equals(theme, "dark", StringComparison.OrdinalIgnoreCase); }

        public static readonly Font FBase = new Font("Microsoft YaHei UI", 9F);
        public static readonly Font FSmall = new Font("Microsoft YaHei UI", 8.25F);
        public static readonly Font FSmallBold = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Bold);
        public static readonly Font FTitle = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);
        public static readonly Font FBig = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold);
        public static readonly Font FHero = new Font("Microsoft YaHei UI", 21F, FontStyle.Bold);
        public static readonly Font FHeroSub = new Font("Microsoft YaHei UI", 10F);
        public static readonly Font FGlyph = new Font("Segoe MDL2 Assets", 11F);
        public static readonly Font FGlyphBig = new Font("Segoe MDL2 Assets", 26F);
        public static readonly Font FGlyphCard = new Font("Segoe MDL2 Assets", 24F);
        public static readonly Font FCardTitle = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);

        // Segoe MDL2 Assets 字形
        public const string GHome = "\uE80F";
        public const string GSettings = "\uE713";
        public const string GInfo = "\uE946";
        public const string GGame = "\uE7FC";
        public const string GLock = "\uE72E";
        public const string GUnlock = "\uE785";
        public const string GTrash = "\uE74D";
        public const string GEdit = "\uE70F";
        public const string GSearch = "\uE721";
        public const string GFolder = "\uE8B7";
        public const string GPin = "\uE718";
        public const string GCheck = "\uE73E";
        public const string GSave = "\uE74E";
        public const string GRefresh = "\uE72C";

        public static Color Blend(Color a, Color b, double t)
        {
            return Color.FromArgb(a.A, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // ---------------- 主题切换：把旧版硬编码的浅色统一映射到深色（并可逆） ----------------
        private static readonly Dictionary<int, Color> BackL2D = new Dictionary<int, Color>();
        private static readonly Dictionary<int, Color> BackD2L = new Dictionary<int, Color>();
        private static readonly Dictionary<int, Color> ForeL2D = new Dictionary<int, Color>();
        private static readonly Dictionary<int, Color> ForeD2L = new Dictionary<int, Color>();

        private static void AddBack(int lr, int lg, int lb, int dr, int dg, int db)
        {
            Color l = Color.FromArgb(lr, lg, lb), d = Color.FromArgb(dr, dg, db);
            BackL2D[l.ToArgb()] = d;
            BackD2L[d.ToArgb()] = l;
        }
        private static void AddFore(int lr, int lg, int lb, int dr, int dg, int db)
        {
            Color l = Color.FromArgb(lr, lg, lb), d = Color.FromArgb(dr, dg, db);
            ForeL2D[l.ToArgb()] = d;
            ForeD2L[d.ToArgb()] = l;
        }

        static Ui()
        {
            // 背景 / 填充 / 边框：浅色 -> 深色
            AddBack(0xFF, 0xFF, 0xFF, 0x1E, 0x22, 0x2E); // 白卡片 / 输入框
            AddBack(0xF5, 0xF8, 0xFF, 0x17, 0x1A, 0x24); // 页面底
            AddBack(0xEA, 0xF1, 0xFE, 0x12, 0x14, 0x1C); // 页面顶
            AddBack(0xF7, 0xFA, 0xFF, 0x24, 0x29, 0x36); // 浅色内嵌块
            AddBack(0xF9, 0xFB, 0xFF, 0x22, 0x27, 0x36); // 表格隔行
            AddBack(0xF8, 0xFB, 0xFF, 0x20, 0x26, 0x35); // 导航按钮底
            AddBack(0xFB, 0xFC, 0xFF, 0x24, 0x2A, 0x38); // 表头
            AddBack(0xF0, 0xF5, 0xFC, 0x25, 0x2B, 0x39);
            AddBack(0xF0, 0xF4, 0xFB, 0x25, 0x2B, 0x3A);
            AddBack(0xEE, 0xF2, 0xFA, 0x26, 0x2C, 0x3A); // soft
            AddBack(0xEC, 0xF1, 0xFA, 0x2C, 0x33, 0x44); // 分隔线
            AddBack(0xE2, 0xE8, 0xF5, 0x2F, 0x36, 0x48); // soft hover
            AddBack(0xE3, 0xEA, 0xF8, 0x30, 0x38, 0x4A);
            AddBack(0xE5, 0xED, 0xF9, 0x34, 0x3C, 0x50); // 内嵌块描边
            AddBack(0xE1, 0xEA, 0xF9, 0x32, 0x3A, 0x4E);
            AddBack(0xE0, 0xE8, 0xF6, 0x30, 0x37, 0x48);
            AddBack(0xD4, 0xE1, 0xF5, 0x2E, 0x36, 0x48); // 弹窗描边
            AddBack(0xDD, 0xE7, 0xF7, 0x32, 0x3B, 0x4E);
            AddBack(0xDD, 0xE7, 0xF8, 0x33, 0x3C, 0x50);
            AddBack(0xDD, 0xE6, 0xF5, 0x35, 0x3E, 0x52);
            AddBack(0xD6, 0xE2, 0xF3, 0x34, 0x42, 0x57);
            AddBack(0xC9, 0xD9, 0xF5, 0x3A, 0x4A, 0x63); // 输入框描边
            AddBack(0xC3, 0xD6, 0xF4, 0x36, 0x45, 0x5B);
            AddBack(0xD2, 0xE3, 0xFF, 0x2C, 0x3E, 0x5C);
            AddBack(0xDB, 0xE9, 0xFF, 0x2B, 0x3D, 0x59);
            AddBack(0xCF, 0xDF, 0xFA, 0x34, 0x49, 0x66);
            AddBack(0xC6, 0xDB, 0xFF, 0x2E, 0x41, 0x60); // 横幅描边
            AddBack(0xD5, 0xE6, 0xFF, 0x1D, 0x2B, 0x43); // 横幅顶
            AddBack(0xDD, 0xEA, 0xFF, 0x1C, 0x29, 0x40); // 横幅卡片底
            AddBack(0xE9, 0xF1, 0xFF, 0x1A, 0x22, 0x33); // 横幅底
            AddBack(0xE4, 0xEE, 0xFF, 0x23, 0x32, 0x4D); // accent soft
            AddBack(0xE3, 0xEE, 0xFF, 0x2A, 0x3E, 0x5D); // 徽标底
            AddBack(0xE4, 0xF0, 0xFF, 0x26, 0x3B, 0x5E); // 选中行
            AddBack(0xEA, 0xF2, 0xFF, 0x25, 0x38, 0x52);
            AddBack(0xEB, 0xEE, 0xFD, 0x1B, 0x1F, 0x2B); // 侧栏
            AddBack(0xEB, 0xF0, 0xF8, 0x26, 0x2D, 0x3B);
            AddBack(0xDA, 0xE5, 0xF8, 0x2A, 0x30, 0x40);
            AddBack(0xE9, 0xF0, 0xFC, 0x27, 0x2E, 0x3D); // 关闭钮底
            AddBack(0xFF, 0xE7, 0xE7, 0x3A, 0x23, 0x28);
            AddBack(0xFD, 0xE7, 0xE7, 0x3A, 0x24, 0x29);
            AddBack(0xF9, 0xCF, 0xCF, 0x4B, 0x2B, 0x32);
            AddBack(0xE3, 0xE9, 0xF4, 0x2A, 0x31, 0x42); // 进度条 / 滑条底
            AddBack(0xE7, 0xF9, 0xEF, 0x17, 0x33, 0x25); // 绿色成功底
            AddBack(0xEC, 0xFB, 0xF2, 0x18, 0x36, 0x28);
            AddBack(0xDD, 0xF7, 0xE7, 0x1F, 0x3D, 0x2C);
            AddBack(0xC2, 0xEE, 0xD3, 0x2B, 0x5A, 0x40);
            AddBack(0xCB, 0xF0, 0xDA, 0x2C, 0x5B, 0x41);
            AddBack(0xFF, 0xF4, 0xE2, 0x33, 0x28, 0x1A); // 橙色存档底
            AddBack(0xFF, 0xEC, 0xCF, 0x38, 0x2B, 0x1B);
            AddBack(0xFF, 0xF0, 0xDC, 0x35, 0x29, 0x18);
            AddBack(0xF7, 0xDF, 0xB8, 0x5A, 0x45, 0x26);
            AddBack(0xC9, 0xD4, 0xE6, 0x4A, 0x56, 0x6B); // 禁用按钮
            AddBack(0xC2, 0xD2, 0xE8, 0x46, 0x53, 0x6B);
            AddBack(0xDB, 0xE4, 0xF3, 0x3B, 0x46, 0x5B);
            AddBack(0xF5, 0xF7, 0xFA, 0x2C, 0x33, 0x42);

            // 前景 / 文字：浅色 -> 深色
            AddFore(0x22, 0x2C, 0x44, 0xEE, 0xF2, 0xFA); // 正文
            AddFore(0x7E, 0x8A, 0xA3, 0xA3, 0xAE, 0xC2); // 次要文字
            AddFore(0x9C, 0xA7, 0xBC, 0x76, 0x83, 0x9A); // 提示文字
            AddFore(0x17, 0x7A, 0x43, 0x6F, 0xE0, 0x9F);
            AddFore(0x8A, 0x4D, 0x0C, 0xFF, 0xC9, 0x78);
            AddFore(0x8A, 0x5C, 0x2A, 0xD6, 0xA5, 0x6E);
            AddFore(0xC8, 0x48, 0x48, 0xFF, 0x8A, 0x8A);
            AddFore(0xC0, 0x39, 0x2B, 0xFF, 0x6B, 0x5E);
            AddFore(0xA6, 0xAE, 0xBA, 0x7F, 0x8C, 0xA3);
            AddFore(0x8E, 0x9E, 0xB5, 0x85, 0x93, 0xAC);
            AddFore(0xB9, 0xC4, 0xD8, 0x8F, 0x9D, 0xB5);
            AddFore(0x6B, 0x72, 0x80, 0xA8, 0xB2, 0xC5);
            AddFore(0x1F, 0x29, 0x37, 0xEE, 0xF2, 0xFA);
            AddFore(0x2C, 0x3A, 0x55, 0xDC, 0xE5, 0xF5);
            AddFore(0x3B, 0x4C, 0x6B, 0xC7, 0xD2, 0xE5);
            AddFore(0x2F, 0x7B, 0xFF, 0x4C, 0x9B, 0xFF);
            AddFore(0x1F, 0x5F, 0xE8, 0x2E, 0x7B, 0xE8);
            AddFore(0x2B, 0x6C, 0xF6, 0x4C, 0x9B, 0xFF);
            AddFore(0x1E, 0x40, 0xAF, 0x7F, 0xB6, 0xFF);
            AddFore(0x16, 0xA8, 0x4E, 0x3C, 0xD0, 0x7A);
        }

        public static Color MapBackColor(Color c, bool toDark)
        {
            if (c.A == 0) return c;
            int k = c.ToArgb();
            Color v;
            if (toDark) return BackL2D.TryGetValue(k, out v) ? v : c;
            return BackD2L.TryGetValue(k, out v) ? v : c;
        }

        public static Color MapForeColor(Color c, bool toDark)
        {
            if (c.A == 0) return c;
            int k = c.ToArgb();
            Color v;
            if (toDark) return ForeL2D.TryGetValue(k, out v) ? v : c;
            return ForeD2L.TryGetValue(k, out v) ? v : c;
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        public static void ApplyThemeToForm(Control root)
        {
            if (root == null) return;
            ApplyControlTheme(root);
            for (int i = 0; i < root.Controls.Count; i++) ApplyThemeToForm(root.Controls[i]);
        }

        private static Color MapOptionalBack(Color c, bool d) { return c.A == 0 ? c : MapBackColor(c, d); }
        private static Color MapOptionalFore(Color c, bool d) { return c.A == 0 ? c : MapForeColor(c, d); }

        private static void ApplyControlTheme(Control c)
        {
            bool d = IsDark;
            if (c is SoftButton)
            {
                SoftButton b = (SoftButton)c;
                if (b.BackColor.A != 0) b.BackColor = MapBackColor(b.BackColor, d);
                b.ForeColor = MapForeColor(b.ForeColor, d);
                b.SubFore = MapForeColor(b.SubFore, d);
                b.HoverBack = MapOptionalBack(b.HoverBack, d);
                b.PressBack = MapOptionalBack(b.PressBack, d);
                b.BorderCol = MapOptionalBack(b.BorderCol, d);
                b.CornerBack = MapOptionalBack(b.CornerBack, d);
                b.Invalidate();
            }
            else if (c is CardPanel)
            {
                CardPanel cp = (CardPanel)c;
                cp.Fill = MapOptionalBack(cp.Fill, d);
                cp.Border = MapOptionalBack(cp.Border, d);
                cp.Invalidate();
            }
            else if (c is SoftDialogHeader)
            {
                SoftDialogHeader h = (SoftDialogHeader)c;
                h.TileColor = MapBackColor(h.TileColor, d);
                h.Invalidate();
            }
            else if (c is SoftCheckBox)
            {
                c.ForeColor = MapForeColor(c.ForeColor, d);
                c.Invalidate();
            }
            else if (c is RoundedMenuStrip)
            {
                c.BackColor = MapBackColor(c.BackColor, d);
                c.ForeColor = MapForeColor(c.ForeColor, d);
                c.Invalidate();
            }
            else if (c is SoftDialog || c is SoftProgress || c is SliderBar || c is SoftDialogHeader)
            {
                if (c.BackColor.A != 0) c.BackColor = MapBackColor(c.BackColor, d);
                c.Invalidate();
            }
            else
            {
                if (c.BackColor.A != 0)
                {
                    Color nb = MapBackColor(c.BackColor, d);
                    if (nb != c.BackColor) c.BackColor = nb;
                }
                if (c.ForeColor.A != 0)
                {
                    Color nf = MapForeColor(c.ForeColor, d);
                    if (nf != c.ForeColor) c.ForeColor = nf;
                }
                Button btn = c as Button;
                if (btn != null && !(c is SoftButton))
                {
                    btn.FlatAppearance.BorderColor = MapBackColor(btn.FlatAppearance.BorderColor, d);
                    btn.FlatAppearance.MouseOverBackColor = MapBackColor(btn.FlatAppearance.MouseOverBackColor, d);
                    btn.FlatAppearance.MouseDownBackColor = MapBackColor(btn.FlatAppearance.MouseDownBackColor, d);
                }
                // ListView 的列分隔线由自绘表头和行负责，不再套 DarkMode_Explorer（否则空表格会带出竖线）
                c.Invalidate();
            }
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            if (rad <= 0.5f) { p.AddRectangle(r); return p; }
            if (rad > r.Width / 2f) rad = r.Width / 2f;
            if (rad > r.Height / 2f) rad = r.Height / 2f;
            float d = rad * 2f;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void DrawGlyph(Graphics g, string glyph, Font font, Color color, RectangleF box, StringAlignment h = StringAlignment.Center, StringAlignment v = StringAlignment.Center)
        {
            if (string.IsNullOrEmpty(glyph)) return;
            TextFormatFlags fl = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            if (h == StringAlignment.Center) fl |= TextFormatFlags.HorizontalCenter;
            else if (h == StringAlignment.Far) fl |= TextFormatFlags.Right;
            if (v == StringAlignment.Center) fl |= TextFormatFlags.VerticalCenter;
            else if (v == StringAlignment.Far) fl |= TextFormatFlags.Bottom;
            Rectangle r = new Rectangle((int)Math.Round(box.X), (int)Math.Round(box.Y), Math.Max(1, (int)Math.Round(box.Width)), Math.Max(1, (int)Math.Round(box.Height)));
            TextRenderer.DrawText(g, glyph, font, r, color, fl);
        }

        public static void DrawText(Graphics g, string text, Font font, Color color, RectangleF box, StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center, bool ellipsis = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            TextFormatFlags fl = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            if (h == StringAlignment.Center) fl |= TextFormatFlags.HorizontalCenter;
            else if (h == StringAlignment.Far) fl |= TextFormatFlags.Right;
            if (v == StringAlignment.Center) fl |= TextFormatFlags.VerticalCenter;
            else if (v == StringAlignment.Far) fl |= TextFormatFlags.Bottom;
            if (ellipsis) fl |= TextFormatFlags.EndEllipsis;
            Rectangle r = new Rectangle((int)Math.Round(box.X), (int)Math.Round(box.Y), Math.Max(1, (int)Math.Round(box.Width)), Math.Max(1, (int)Math.Round(box.Height)));
            TextRenderer.DrawText(g, text, font, r, color, fl);
        }

        /// <summary>实心橙色文件夹图标（存档管理卡片，参考设计稿）</summary>
        public static void DrawSaveFolder(Graphics g, RectangleF box, Color orange, Color light)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float w = box.Width, h = box.Height;
            float x = box.X + (w - 34f) / 2f;
            float y = box.Y + (h - 28f) / 2f;
            // 后片（带标签耳）
            using (GraphicsPath back = new GraphicsPath())
            {
                float bw = 34f, bh = 27f;
                float r = 4.5f;
                back.AddArc(x, y, r * 2, r * 2, 180, 90);
                back.AddLine(x + r, y, x + 12f, y);
                back.AddArc(x + 9.5f, y, r * 2, r * 2, 180, 90);
                back.AddLine(x + 14f, y + 5.5f, x + bw - r, y + 5.5f);
                back.AddArc(x + bw - r * 2, y + 0f, r * 2, r * 2, 270, 90);
                back.AddLine(x + bw, y + 2f, x + bw, y + bh - r);
                back.AddArc(x + bw - r * 2, y + bh - r * 2, r * 2, r * 2, 0, 90);
                back.AddLine(x + bw - r, y + bh, x + r, y + bh);
                back.AddArc(x, y + bh - r * 2, r * 2, r * 2, 90, 90);
                back.CloseFigure();
                using (SolidBrush b = new SolidBrush(Blend(orange, Color.FromArgb(255, 190, 90), 0.25))) g.FillPath(b, back);
            }
            // 前片（圆角矩形，顶部留一条浅色折线）
            RectangleF front = new RectangleF(x, y + 7.5f, 34f, 19.5f);
            using (GraphicsPath fp = Round(front, 4.5f))
            using (LinearGradientBrush lb = new LinearGradientBrush(new RectangleF(front.X, front.Y, front.Width, front.Height), Color.FromArgb(255, 170, 46), orange, 90f))
            {
                g.FillPath(lb, fp);
            }
            using (Pen pen = new Pen(light, 2.2f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                g.DrawLine(pen, x + 6.5f, y + 12.5f, x + 27.5f, y + 12.5f);
            }
        }
    }

    /// <summary>圆角白色卡片（带柔和阴影和浅蓝描边）；可通过 ExtraPaint 追加自定义绘制</summary>
    internal class CardPanel : Panel
    {
        public int Radius = 18;
        public Color Fill = Color.White;
        public Color Border = Ui.CardBorder;
        public bool Shadow = true;
        public bool PaintFill = true;
        public Action<Graphics, Rectangle> ExtraPaint;

        public CardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (Shadow)
            {
                for (int i = 3; i >= 1; i--)
                {
                    Rectangle sr = Rectangle.Inflate(r, i, i);
                    sr.Offset(0, i);
                    if (sr.Width <= 2 || sr.Height <= 2) continue;
                    using (GraphicsPath sp = Ui.Round(sr, Radius + i))
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(8 + (3 - i) * 3, 90, 110, 160)))
                    {
                        g.FillPath(sb, sp);
                    }
                }
            }
            if (PaintFill)
            {
                using (GraphicsPath p = Ui.Round(r, Radius))
                using (SolidBrush b = new SolidBrush(Fill))
                {
                    g.FillPath(b, p);
                }
                if (!Border.IsEmpty && Border.A > 0)
                {
                    using (GraphicsPath p = Ui.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius))
                    using (Pen pen = new Pen(Border, 1f))
                    {
                        g.DrawPath(pen, p);
                    }
                }
            }
            if (ExtraPaint != null) ExtraPaint(g, new Rectangle(0, 0, Width, Height));
        }
    }

    /// <summary>圆角胶囊按钮：支持左侧图标、两行模式（标题+副标题）、右侧数字徽标</summary>
    internal class SoftButton : Button
    {
        public int Radius = 14;
        public string Glyph = "";
        public float GlyphSize = 11F;
        public int Badge = -1;
        public bool LeftAlign = false;
        public string SubText = "";
        public Color SubFore = Ui.Sub;
        public Color HoverBack = Color.Empty;
        public Color PressBack = Color.Empty;
        public bool DrawBorder = false;
        public Color BorderCol = Color.Empty;
        public int PadLeft = 0;
        public bool HideText = false;
        public Font TitleFont = null;
        public Font SubFont = null;
        public Action<Graphics, RectangleF> CustomIcon = null;
        public Color CornerBack = Color.Empty;

        private bool hover, down;

        public SoftButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = Ui.FBase;
            ForeColor = Ui.Text;
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        private Color BaseBack { get { return BackColor.A == 0 ? Color.Transparent : BackColor; } }
        private Color HoverOf(Color c) { return HoverBack != Color.Empty ? HoverBack : Ui.Blend(c, Color.FromArgb(120, 140, 180), 0.16); }
        private Color PressOf(Color c) { return PressBack != Color.Empty ? PressBack : Ui.Blend(c, Color.FromArgb(90, 110, 150), 0.22); }

        /// <summary>用控件身后的真实底色填满四角（卡片纯色 / 主窗体竖向渐变）</summary>
        private void PaintBehindFill(Graphics g)
        {
            if (CornerBack.A != 0)
            {
                using (SolidBrush sb = new SolidBrush(CornerBack)) g.FillRectangle(sb, ClientRectangle);
                return;
            }
            Control p = Parent;
            while (p != null)
            {
                CardPanel cp = p as CardPanel;
                if (cp != null)
                {
                    Color fill = cp.Fill;
                    if (fill.A == 255)
                    {
                        using (SolidBrush sb = new SolidBrush(fill)) g.FillRectangle(sb, ClientRectangle);
                        return;
                    }
                }
                if (p is Form)
                {
                    Form f = (Form)p;
                    try
                    {
                        Point sp = this.PointToScreen(Point.Empty);
                        Point fc = f.PointToClient(sp);
                        float h = Math.Max(1f, f.ClientSize.Height);
                        float t0 = Math.Max(0f, Math.Min(1f, fc.Y / h));
                        float t1 = Math.Max(0f, Math.Min(1f, (fc.Y + Height) / h));
                        Color c0 = Ui.Blend(Ui.PageTop, Ui.PageBottom, t0);
                        Color c1 = Ui.Blend(Ui.PageTop, Ui.PageBottom, t1);
                        using (LinearGradientBrush lb = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)), c0, c1, 90f))
                            g.FillRectangle(lb, ClientRectangle);
                        return;
                    }
                    catch
                    {
                        using (SolidBrush sb = new SolidBrush(Ui.PageBottom)) g.FillRectangle(sb, ClientRectangle);
                        return;
                    }
                }
                if (p.BackColor.A != 0)
                {
                    using (SolidBrush sb = new SolidBrush(p.BackColor)) g.FillRectangle(sb, ClientRectangle);
                    return;
                }
                p = p.Parent;
            }
            using (SolidBrush sb = new SolidBrush(Ui.PageBottom)) g.FillRectangle(sb, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs peven)
        {
            Graphics g = peven.Graphics;
            Color bg = BaseBack;
            bool transparent = bg.A == 0;
            if (transparent) base.OnPaintBackground(peven);
            else PaintBehindFill(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (!transparent)
            {
                if (!Enabled) bg = Ui.Blend(bg, Ui.Pick(Color.FromArgb(245, 247, 250), Color.FromArgb(0x2C, 0x33, 0x42)), 0.55);
                else if (down) bg = PressOf(bg);
                else if (hover) bg = HoverOf(bg);
            }
            RectangleF r = new RectangleF(0, 0, Width - 1, Height - 1);
            if (!transparent)
            {
                using (GraphicsPath p = Ui.Round(r, Radius))
                using (SolidBrush b = new SolidBrush(bg))
                {
                    g.FillPath(b, p);
                }
            }
            Color border = BorderCol != Color.Empty ? BorderCol : Color.Empty;
            if (DrawBorder && border != Color.Empty)
            {
                using (GraphicsPath p = Ui.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius))
                using (Pen pen = new Pen(border, 1f))
                {
                    g.DrawPath(pen, p);
                }
            }
            if (HideText) return;
            Color fg = Enabled ? ForeColor : Ui.Blend(ForeColor, Color.White, 0.45);
            Font gf = null;
            try { gf = GlyphSize == 11F ? Ui.FGlyph : new Font("Segoe MDL2 Assets", GlyphSize, GraphicsUnit.Point); } catch { gf = Ui.FGlyph; }

            if (!string.IsNullOrEmpty(SubText))
            {
                // 两行卡片按钮：大图标 + 粗标题 + 小副标题
                float iconW = 36f;
                float gx = 14f;
                if (CustomIcon != null)
                    CustomIcon(g, new RectangleF(gx, 0, iconW, Height));
                else if (!string.IsNullOrEmpty(Glyph))
                    Ui.DrawGlyph(g, Glyph, gf, fg, new RectangleF(gx, 0, iconW, Height));
                float tx = gx + iconW + 2f;
                float tw = Width - tx - 10f;
                float cy = Height / 2f;
                Ui.DrawText(g, Text, TitleFont ?? Ui.FCardTitle, fg, new RectangleF(tx, cy - 28f, tw, 32f), StringAlignment.Near, StringAlignment.Center, true);
                Ui.DrawText(g, SubText, SubFont ?? Ui.FSmall, Enabled ? SubFore : Ui.Blend(SubFore, Color.White, 0.45), new RectangleF(tx, cy + 5f, tw, 24f), StringAlignment.Near, StringAlignment.Center, true);
                return;
            }

            bool hasCustomIcon = CustomIcon != null;
            float gw = hasCustomIcon ? 30f : (string.IsNullOrEmpty(Glyph) ? 0f : (GlyphSize * 1.35f + 6f));
            float textW = TextRenderer.MeasureText(Text, Font).Width;
            float badgeW = Badge >= 0 ? 22f : 0f;
            float total = gw + textW + (Badge >= 0 ? (6f + badgeW) : 0f);
            float left;
            if (LeftAlign) left = PadLeft > 0 ? PadLeft : 18f;
            else left = Math.Max(4f, (Width - total) / 2f);
            float cyBtn = Height / 2f;
            if (hasCustomIcon)
            {
                CustomIcon(g, new RectangleF(left, 0, gw, Height));
                left += gw;
            }
            else if (!string.IsNullOrEmpty(Glyph))
            {
                Ui.DrawGlyph(g, Glyph, gf, fg, new RectangleF(left, 0, gw - 4f, Height));
                left += gw;
            }
            Ui.DrawText(g, Text, Font, fg, new RectangleF(left, 0, textW + 6f, Height), StringAlignment.Near, StringAlignment.Center);
            if (Badge >= 0)
            {
                float bx = left + textW + 8f;
                RectangleF br = new RectangleF(bx, (Height - 20f) / 2f, 20f, 20f);
                using (GraphicsPath bp = Ui.Round(br, 10f))
                using (SolidBrush bb = new SolidBrush(Enabled ? bg.A == 0 ? Ui.AccentSoft : Ui.BadgeBg : Ui.Soft))
                using (Pen pen = new Pen(Enabled ? Ui.Accent : Ui.Hint, 1.2f))
                {
                    g.FillPath(bb, bp);
                    g.DrawPath(pen, bp);
                }
                Ui.DrawText(g, Badge > 99 ? "99+" : Badge.ToString(), Ui.FSmallBold, Enabled ? Ui.Accent : Ui.Hint, br, StringAlignment.Center, StringAlignment.Center);
            }
        }
    }

    /// <summary>蓝色圆角进度条（替代系统绿色进度条）</summary>
    internal class SoftProgress : Control
    {
        public int Minimum = 0;
        public int Maximum = 100;
        private int val;
        public SoftProgress()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }
        public int Value
        {
            get { return val; }
            set { int v = value; if (v < Minimum) v = Minimum; if (v > Maximum) v = Maximum; if (v == val) return; val = v; Invalidate(); }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0, 0, Width, Height);
            using (GraphicsPath p = Ui.Round(r, Height / 2f))
            using (SolidBrush b = new SolidBrush(Ui.Pick(Color.FromArgb(0xE3, 0xE9, 0xF4), Color.FromArgb(0x2A, 0x31, 0x42))))
                g.FillPath(b, p);
            double t = Maximum > Minimum ? (val - Minimum) / (double)(Maximum - Minimum) : 0;
            float w = (float)(Width * t);
            if (w > 1f)
            {
                using (GraphicsPath p = Ui.Round(new RectangleF(0, 0, Math.Max(Height, w), Height), Height / 2f))
                using (SolidBrush b = new SolidBrush(Ui.Accent))
                    g.FillPath(b, p);
            }
        }
    }

    /// <summary>圆角滑动条：蓝色已选轨道 + 圆形滑块，可拖动 / 方向键微调</summary>
    internal class SliderBar : Control
    {
        public int Minimum = 0;
        public int Maximum = 1000;
        public event EventHandler ValueChanged;
        private int value;
        private bool dragging;

        public SliderBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public int Value
        {
            get { return value; }
            set
            {
                int v = value;
                if (v < Minimum) v = Minimum;
                if (v > Maximum) v = Maximum;
                if (v == this.value) return;
                this.value = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        private int ThumbX
        {
            get
            {
                int pad = 12;
                int span = Math.Max(1, Width - pad * 2);
                double t = Maximum > Minimum ? (value - Minimum) / (double)(Maximum - Minimum) : 0;
                return pad + (int)Math.Round(span * t);
            }
        }

        private void SetFromX(int x)
        {
            int pad = 12;
            double t = (x - pad) / (double)Math.Max(1, Width - pad * 2);
            if (t < 0) t = 0; if (t > 1) t = 1;
            Value = Minimum + (int)Math.Round((Maximum - Minimum) * t);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { dragging = true; Focus(); SetFromX(e.X); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) SetFromX(e.X);
            base.OnMouseMove(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            dragging = false;
            base.OnMouseUp(e);
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Value = value + (e.Delta > 0 ? 30 : -30);
            base.OnMouseWheel(e);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Value = value - 10;
            else if (e.KeyCode == Keys.Right) Value = value + 10;
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int cy = Height / 2;
            int pad = 12;
            RectangleF track = new RectangleF(pad, cy - 4.5f, Math.Max(4, Width - pad * 2), 9f);
            using (GraphicsPath tp = Ui.Round(track, 4.5f))
            using (SolidBrush tb = new SolidBrush(Ui.Pick(Color.FromArgb(0xE3, 0xE9, 0xF4), Color.FromArgb(0x2A, 0x31, 0x42))))
            {
                g.FillPath(tb, tp);
            }
            int tx = ThumbX;
            if (tx > pad + 1)
            {
                RectangleF fill = new RectangleF(pad, cy - 4.5f, tx - pad, 9f);
                using (GraphicsPath fp = Ui.Round(fill, 4.5f))
                using (SolidBrush fb = new SolidBrush(Ui.Accent))
                {
                    g.FillPath(fb, fp);
                }
            }
            // 滑块：白色外圈 + 蓝色圆心
            using (SolidBrush wb = new SolidBrush(Ui.Pick(Color.White, Color.FromArgb(0xE6, 0xEE, 0xFA))))
                g.FillEllipse(wb, tx - 11, cy - 11, 22, 22);
            using (SolidBrush bb = new SolidBrush(Ui.Accent))
                g.FillEllipse(bb, tx - 8, cy - 8, 16, 16);
            using (Pen pen = new Pen(Color.FromArgb(40, 0, 0, 0), 1f))
                g.DrawEllipse(pen, tx - 11, cy - 11, 22, 22);
        }
    }

    /// <summary>与主界面同风格的无边框圆角弹窗：浅蓝渐变底 + 柔和描边，可拖动顶部标题区</summary>
    internal class SoftDialog : Form
    {
        public int CornerRadius = 18;

        public SoftDialog()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Ui.PageBottom;
            Font = Ui.FBase;
            DoubleBuffered = true;
        }

        private void RoundRegion()
        {
            if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
            try
            {
                using (GraphicsPath gp = Ui.Round(new RectangleF(0, 0, Width, Height), CornerRadius))
                    Region = new Region(gp);
            }
            catch { }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); RoundRegion(); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); RoundRegion(); }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Ui.ApplyThemeToForm(this);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Rectangle r = ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;
            using (LinearGradientBrush lb = new LinearGradientBrush(r, Ui.PageTop, Ui.PageBottom, 90f))
                e.Graphics.FillRectangle(lb, r);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath gp = Ui.Round(new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1.5f), Math.Max(1f, Height - 1.5f)), CornerRadius))
            using (Pen p = new Pen(Ui.DialogBorder, 1f))
                g.DrawPath(p, gp);
        }
    }

    /// <summary>圆角弹窗顶部标题区：圆角色块图标 + 标题 + 右上角关闭圆钮；可按住拖动窗口</summary>
    internal class SoftDialogHeader : Control
    {
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 2;
        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        public string Title = "";
        public string Glyph = "";
        public Action<Graphics, RectangleF> CustomIcon;
        public Color TileColor = Ui.Accent;
        public readonly SoftButton CloseButton;

        public SoftDialogHeader()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 64;
            CloseButton = new SoftButton();
            CloseButton.Text = "×";
            CloseButton.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold);
            CloseButton.BackColor = Ui.CloseBg;
            CloseButton.HoverBack = Ui.CloseHover;
            CloseButton.ForeColor = Ui.Sub;
            CloseButton.Radius = 11;
            CloseButton.Size = new Size(32, 30);
            CloseButton.Cursor = Cursors.Hand;
            CloseButton.TabStop = false;
            CloseButton.Click += delegate { Form f = FindForm(); if (f != null) { f.DialogResult = DialogResult.Cancel; f.Close(); } };
            Controls.Add(CloseButton);
            MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                Form f = FindForm();
                if (f == null) return;
                ReleaseCapture();
                SendMessage(f.Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
            };
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (CloseButton != null) CloseButton.Bounds = new Rectangle(Math.Max(0, Width - 52), 17, 32, 30);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF tile = new RectangleF(22, 14, 38, 38);
            using (GraphicsPath tp = Ui.Round(tile, 12f))
            using (SolidBrush tb = new SolidBrush(TileColor))
                g.FillPath(tb, tp);
            if (CustomIcon != null)
            {
                CustomIcon(g, tile);
            }
            else
            {
                using (Font gf = new Font("Segoe MDL2 Assets", 17F))
                    Ui.DrawGlyph(g, Glyph, gf, Color.White, tile);
            }
            using (Font tf = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold))
                Ui.DrawText(g, Title, tf, Ui.Text, new RectangleF(72, 10, Math.Max(20, Width - 136), 46), StringAlignment.Near, StringAlignment.Center, true);
        }
    }

    /// <summary>圆角蓝色勾选框：替代系统灰白小方框，配合弹窗/设置卡片使用</summary>
    internal class SoftCheckBox : CheckBox
    {
        private bool hover;

        public SoftCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Ui.Text;
            Font = Ui.FBase;
            AutoSize = false;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cw = 18f;
            RectangleF cr = new RectangleF(1f, Math.Max(0f, (Height - cw) / 2f), cw, cw);
            using (GraphicsPath gp = Ui.Round(cr, 5f))
            {
                if (Checked)
                {
                    using (SolidBrush b = new SolidBrush(Enabled ? Ui.Accent : Ui.Hint)) g.FillPath(b, gp);
                    PointF p1 = new PointF(cr.Left + cw * 0.24f, cr.Top + cw * 0.52f);
                    PointF p2 = new PointF(cr.Left + cw * 0.43f, cr.Top + cw * 0.69f);
                    PointF p3 = new PointF(cr.Left + cw * 0.78f, cr.Top + cw * 0.31f);
                    using (Pen pen = new Pen(Color.White, 2.0f))
                    {
                        pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                        g.DrawLines(pen, new PointF[] { p1, p2, p3 });
                    }
                }
                else
                {
                    using (SolidBrush b = new SolidBrush(Ui.Pick(Color.White, Color.FromArgb(0x1B, 0x1F, 0x2A)))) g.FillPath(b, gp);
                    using (Pen p = new Pen(hover ? Ui.Accent : Ui.Pick(Color.FromArgb(0xC2, 0xD2, 0xE8), Color.FromArgb(0x46, 0x53, 0x6B)), 1.5f)) g.DrawPath(p, gp);
                }
            }
            Color fg = Enabled ? ForeColor : Ui.Hint;
            Ui.DrawText(g, Text, Font, fg, new RectangleF(29, 0, Math.Max(10, Width - 30), Height), StringAlignment.Near, StringAlignment.Center, true);
        }
    }

    internal class RoundedMenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Ui.Text : Ui.Hint;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            Rectangle r = new Rectangle(2, 1, Math.Max(1, e.Item.Width - 4), Math.Max(1, e.Item.Height - 2));
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Ui.Round(r, 7f))
            using (SolidBrush b = new SolidBrush(Ui.AccentSoft)) e.Graphics.FillPath(b, p);
        }
    }

    internal class RoundedMenuStrip : ContextMenuStrip
    {
        public RoundedMenuStrip()
        {
            BackColor = Ui.Card;
            ForeColor = Ui.Text;
            Renderer = new RoundedMenuRenderer();
            ShowImageMargin = false;
            ShowCheckMargin = true;
            Padding = new Padding(4);
            DropShadowEnabled = true;
        }
        protected override void OnOpening(System.ComponentModel.CancelEventArgs e)
        {
            base.OnOpening(e);
            BackColor = Ui.Card;
            ForeColor = Ui.Text;
            ApplyMenuForeColor(Items);
        }
        private void ApplyMenuForeColor(ToolStripItemCollection items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                items[i].ForeColor = Ui.Text;
                ToolStripMenuItem mi = items[i] as ToolStripMenuItem;
                if (mi != null) ApplyMenuForeColor(mi.DropDownItems);
            }
        }
        private void RoundRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            using (GraphicsPath p = Ui.Round(new RectangleF(0, 0, Width, Height), 12f)) Region = new Region(p);
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); RoundRegion(); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); RoundRegion(); }
    }

    /// <summary>主题化提示框：替代系统 MessageBox，浅色 / 深色跟随当前主题</summary>
    internal static class UiMessageBox
    {
        public static DialogResult Show(IWin32Window owner, string text, string caption = "")
        {
            return Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.None);
        }

        public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons)
        {
            return Show(owner, text, caption, buttons, MessageBoxIcon.None);
        }

        public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            bool yesNo = buttons == MessageBoxButtons.YesNo;
            bool okCancel = buttons == MessageBoxButtons.OKCancel;
            bool twoBtns = yesNo || okCancel;
            string title = string.IsNullOrEmpty(caption) ? Lang.T("提示") : caption;
            string body = text ?? "";
            int w = 440;
            Size sz = TextRenderer.MeasureText(body, Ui.FBase, new Size(w - 64, 2000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int textH = Math.Max(42, Math.Min(360, sz.Height + 6));
            int h = 64 + 12 + textH + 18 + 36 + 20;

            string glyph = Ui.GInfo;
            Color tile = Ui.Accent;
            if (icon == MessageBoxIcon.Warning) { glyph = "\uE7BA"; tile = Ui.Orange; }
            else if (icon == MessageBoxIcon.Error) { glyph = "\uE783"; tile = Ui.CloseFg; }
            else if (icon == MessageBoxIcon.Question) { glyph = "\uE897"; tile = Ui.Accent; }

            SoftDialog f = new SoftDialog();
            f.Text = title;
            f.ClientSize = new Size(w, h);

            SoftDialogHeader header = new SoftDialogHeader();
            header.Title = title;
            header.Glyph = glyph;
            header.TileColor = tile;
            header.Bounds = new Rectangle(0, 0, w, 64);
            f.Controls.Add(header);

            Label lbl = new Label();
            lbl.Text = body;
            lbl.Font = new Font("Microsoft YaHei UI", 9.5F);
            lbl.ForeColor = Ui.Text;
            lbl.BackColor = Color.Transparent;
            lbl.UseMnemonic = false;
            lbl.AutoSize = false;
            lbl.Location = new Point(32, 78);
            lbl.Size = new Size(w - 64, textH);
            lbl.TextAlign = ContentAlignment.MiddleLeft;
            f.Controls.Add(lbl);

            int by = h - 20 - 36;
            int bx = w - 24 - 96;
            SoftButton primary = MakeBoxBtn(yesNo ? Lang.T("是") : Lang.T("确定"), true);
            primary.Location = new Point(twoBtns ? bx - 104 : bx, by);
            primary.DialogResult = yesNo ? DialogResult.Yes : DialogResult.OK;
            f.Controls.Add(primary);

            if (twoBtns)
            {
                SoftButton second = MakeBoxBtn(yesNo ? Lang.T("否") : Lang.T("取消"), false);
                second.Location = new Point(bx, by);
                second.DialogResult = yesNo ? DialogResult.No : DialogResult.Cancel;
                f.Controls.Add(second);
                f.CancelButton = second;
            }
            f.AcceptButton = primary;

            DialogResult r = f.ShowDialog(owner);
            f.Dispose();
            if (yesNo) return r == DialogResult.Yes ? DialogResult.Yes : DialogResult.No;
            if (okCancel) return r == DialogResult.OK ? DialogResult.OK : DialogResult.Cancel;
            return r == DialogResult.OK ? DialogResult.OK : DialogResult.Cancel;
        }

        private static SoftButton MakeBoxBtn(string text, bool primary)
        {
            SoftButton b = new SoftButton();
            b.Text = text;
            b.Font = new Font("Microsoft YaHei UI", 9.5F, primary ? FontStyle.Bold : FontStyle.Regular);
            b.BackColor = primary ? Ui.Accent : Ui.Soft;
            b.HoverBack = primary ? Ui.AccentDark : Ui.SoftHover;
            b.ForeColor = primary ? Color.White : Ui.Text;
            b.Radius = 12;
            b.Size = new Size(96, 36);
            b.Cursor = Cursors.Hand;
            return b;
        }
    }
}