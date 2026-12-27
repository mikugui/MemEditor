using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MemEditor
{
    /// <summary>某个游戏保存下来的一条扫描标签设置（只存输入值 / 类型 / 筛选方式，不存海量扫描结果）</summary>
    internal sealed class ProfileSlot
    {
        public int BuiltinKey = -1;
        public string Name = "";
        public string Value = "100";
        public string Value2 = "200";
        public int TypeIndex = 2;
        public int ModeIndex = 0;
    }

    /// <summary>某个游戏保存下来的一条地址表记录</summary>
    internal sealed class ProfileEntry
    {
        public long Address;
        public string Name = "";
        public int BuiltinKey = -1;
        public ValueKind Kind = ValueKind.Int32;
        public string Note = "";
    }

    internal sealed class ProfileData
    {
        public string ExePath = "";
        public List<ProfileSlot> Slots = new List<ProfileSlot>();
        public List<ProfileEntry> Entries = new List<ProfileEntry>();
    }

    internal sealed class RecentGame
    {
        public string ExePath = "";
        public string ExeName = "";
        public DateTime LastUsed;
    }

    /// <summary>
    /// 扫描方案（按游戏保存）+ 最近玩过的游戏 + 地址表导出 / 导入。
    /// 文件都放在 exe 同目录的 profiles 文件夹；目录不可写时自动改用 %APPDATA%\MemEditor\profiles。
    /// 格式是简单的“竖线分隔”文本，方便人自己看，也不依赖任何第三方库。
    /// </summary>
    internal static class ProfileStore
    {
        public const string ProfileMagic = "MemEditorProfile v1";
        public const string TableMagic = "MemEditorTable v1";
        public const int MAX_RECENT = 6;

        private static string PrimaryDir()
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(dir)) return null;
                return Path.Combine(dir, "profiles");
            }
            catch { return null; }
        }

        private static string FallbackDir()
        {
            try
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MemEditor", "profiles");
            }
            catch { return null; }
        }

        private static bool WriteText(string file, string text)
        {
            string[] dirs = new string[] { PrimaryDir(), FallbackDir() };
            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i];
                if (string.IsNullOrEmpty(dir)) continue;
                try
                {
                    Directory.CreateDirectory(dir);
                    string p = Path.Combine(dir, file);
                    string tmp = p + ".tmp";
                    File.WriteAllText(tmp, text, new UTF8Encoding(false));
                    try
                    {
                        if (File.Exists(p)) File.Delete(p);
                        File.Move(tmp, p);
                    }
                    catch
                    {
                        File.WriteAllText(p, text, new UTF8Encoding(false));
                        try { File.Delete(tmp); } catch { }
                    }
                    return true;
                }
                catch { }
            }
            return false;
        }

        private static string ReadText(string file)
        {
            string[] dirs = new string[] { PrimaryDir(), FallbackDir() };
            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i];
                if (string.IsNullOrEmpty(dir)) continue;
                try
                {
                    string p = Path.Combine(dir, file);
                    if (File.Exists(p)) return File.ReadAllText(p, Encoding.UTF8);
                }
                catch { }
            }
            return null;
        }

        /// <summary>把名字 / 备注里的分隔符和换行去掉，保证一行一条</summary>
        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("|", "｜").Replace("\r", " ").Replace("\n", " ").Trim();
        }

        private static string ToHex(long addr)
        {
            return "0x" + addr.ToString("X");
        }

        private static bool TryParseAddr(string s, out long addr)
        {
            addr = 0;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s.Substring(2);
            long v;
            if (!long.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return false;
            addr = v;
            return true;
        }

        private static string KeyOf(string exePath)
        {
            try { return Path.GetFileName(exePath).ToLowerInvariant(); }
            catch { return "unknown"; }
        }

        private static string SafeFileName(string key)
        {
            char[] bad = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(key.Length);
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                bool ok = true;
                for (int k = 0; k < bad.Length; k++) if (bad[k] == c) { ok = false; break; }
                sb.Append(ok ? c : '_');
            }
            string r = sb.ToString().Trim();
            return r.Length == 0 ? "unknown" : r;
        }

        // =====================================================================
        // 扫描方案：按 exe 文件名（不区分大小写）保存 / 读取
        // =====================================================================

        public static ProfileData LoadProfile(string exePath)
        {
            if (string.IsNullOrEmpty(exePath)) return null;
            string text = ReadText(SafeFileName(KeyOf(exePath)) + ".prof");
            if (string.IsNullOrEmpty(text)) return null;
            try
            {
                string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                if (lines.Length == 0 || lines[0].Trim() != ProfileMagic) return null;
                ProfileData pd = new ProfileData();
                pd.ExePath = exePath;
                for (int i = 1; i < lines.Length; i++)
                {
                    string ln = lines[i];
                    if (ln.Length == 0) continue;
                    int eq = ln.IndexOf('=');
                    if (eq <= 0) continue;
                    string kind = ln.Substring(0, eq);
                    string body = ln.Substring(eq + 1);
                    string[] f = body.Split('|');
                    if (kind == "exe" && f.Length >= 1) pd.ExePath = body;
                    else if (kind == "slot" && f.Length >= 6)
                    {
                        ProfileSlot s = new ProfileSlot();
                        int.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out s.BuiltinKey);
                        s.Name = f[1];
                        s.Value = f[2];
                        s.Value2 = f[3];
                        int.TryParse(f[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out s.TypeIndex);
                        int.TryParse(f[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out s.ModeIndex);
                        pd.Slots.Add(s);
                    }
                    else if (kind == "entry" && f.Length >= 5)
                    {
                        long addr;
                        if (!TryParseAddr(f[0], out addr)) continue;
                        ProfileEntry e = new ProfileEntry();
                        e.Address = addr;
                        e.Name = f[1];
                        int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out e.BuiltinKey);
                        int ki;
                        if (int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out ki)) e.Kind = (ValueKind)ki;
                        e.Note = f[4];
                        pd.Entries.Add(e);
                    }
                }
                return pd;
            }
            catch { return null; }
        }

        public static bool SaveProfile(ProfileData pd)
        {
            if (pd == null || string.IsNullOrEmpty(pd.ExePath)) return false;
            StringBuilder sb = new StringBuilder();
            sb.Append(ProfileMagic).Append("\r\n");
            sb.Append("exe=").Append(Clean(pd.ExePath)).Append("\r\n");
            for (int i = 0; i < pd.Slots.Count; i++)
            {
                ProfileSlot s = pd.Slots[i];
                sb.Append("slot=").Append(s.BuiltinKey.ToString(CultureInfo.InvariantCulture))
                  .Append("|").Append(Clean(s.Name))
                  .Append("|").Append(Clean(s.Value))
                  .Append("|").Append(Clean(s.Value2))
                  .Append("|").Append(s.TypeIndex.ToString(CultureInfo.InvariantCulture))
                  .Append("|").Append(s.ModeIndex.ToString(CultureInfo.InvariantCulture))
                  .Append("\r\n");
            }
            for (int i = 0; i < pd.Entries.Count; i++)
            {
                ProfileEntry e = pd.Entries[i];
                sb.Append("entry=").Append(ToHex(e.Address))
                  .Append("|").Append(Clean(e.Name))
                  .Append("|").Append(e.BuiltinKey.ToString(CultureInfo.InvariantCulture))
                  .Append("|").Append(((int)e.Kind).ToString(CultureInfo.InvariantCulture))
                  .Append("|").Append(Clean(e.Note))
                  .Append("\r\n");
            }
            return WriteText(SafeFileName(KeyOf(pd.ExePath)) + ".prof", sb.ToString());
        }

        // =====================================================================
        // 最近玩过的游戏（最多 6 个，最新的在最前）
        // =====================================================================

        public static void AddRecent(string exePath)
        {
            if (string.IsNullOrEmpty(exePath)) return;
            List<RecentGame> list = GetRecent();
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (string.Equals(list[i].ExePath, exePath, StringComparison.OrdinalIgnoreCase)) list.RemoveAt(i);
            }
            RecentGame rg = new RecentGame();
            rg.ExePath = exePath;
            try { rg.ExeName = Path.GetFileName(exePath); } catch { rg.ExeName = exePath; }
            rg.LastUsed = DateTime.Now;
            list.Insert(0, rg);
            if (list.Count > MAX_RECENT) list.RemoveRange(MAX_RECENT, list.Count - MAX_RECENT);

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                sb.Append(list[i].LastUsed.Ticks.ToString(CultureInfo.InvariantCulture))
                  .Append("|").Append(Clean(list[i].ExePath)).Append("\r\n");
            }
            WriteText("recent.txt", sb.ToString());
        }

        public static List<RecentGame> GetRecent()
        {
            List<RecentGame> list = new List<RecentGame>();
            string text = ReadText("recent.txt");
            if (string.IsNullOrEmpty(text)) return list;
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string ln = lines[i];
                if (ln.Length == 0) continue;
                int bar = ln.IndexOf('|');
                if (bar <= 0) continue;
                long ticks;
                if (!long.TryParse(ln.Substring(0, bar), NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks)) continue;
                RecentGame rg = new RecentGame();
                rg.ExePath = ln.Substring(bar + 1);
                try { rg.ExeName = Path.GetFileName(rg.ExePath); } catch { rg.ExeName = rg.ExePath; }
                try { rg.LastUsed = new DateTime(ticks); } catch { rg.LastUsed = DateTime.MinValue; }
                list.Add(rg);
            }
            return list;
        }

        // =====================================================================
        // 地址表导出 / 导入（独立文件，默认放桌面）
        // =====================================================================

        public static string BuildTableFile(List<ProfileEntry> entries)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(TableMagic).Append("\r\n");
            for (int i = 0; i < entries.Count; i++)
            {
                ProfileEntry e = entries[i];
                sb.Append(ToHex(e.Address)).Append("|")
                  .Append(Clean(e.Name)).Append("|")
                  .Append(((int)e.Kind).ToString(CultureInfo.InvariantCulture)).Append("|")
                  .Append(e.BuiltinKey.ToString(CultureInfo.InvariantCulture)).Append("|")
                  .Append(Clean(e.Note)).Append("\r\n");
            }
            return sb.ToString();
        }

        public static bool SaveTableFile(string path, List<ProfileEntry> entries)
        {
            try
            {
                File.WriteAllText(path, BuildTableFile(entries), new UTF8Encoding(false));
                return true;
            }
            catch { return false; }
        }

        /// <summary>解析地址表文件；格式不对返回 null</summary>
        public static List<ProfileEntry> ParseTableFile(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            int start = 0;
            while (start < lines.Length && lines[start].Trim().Length == 0) start++;
            if (start >= lines.Length) return null;
            string head = lines[start].Trim();
            if (head != TableMagic && head != "MemEditorTable" && !head.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && head != "MemEditorTable v1")
            {
                // 允许用户手写的纯列表（没有文件头），但第一行必须像一个地址
                long tmpAddr;
                if (!TryParseAddr(head.Split('|')[0], out tmpAddr)) return null;
            }
            else start++;

            List<ProfileEntry> list = new List<ProfileEntry>();
            for (int i = start; i < lines.Length; i++)
            {
                string ln = lines[i];
                if (ln.Length == 0 || ln.StartsWith("#") || ln.StartsWith("//")) continue;
                string[] f = ln.Split('|');
                long addr;
                if (!TryParseAddr(f[0], out addr)) continue;
                ProfileEntry e = new ProfileEntry();
                e.Address = addr;
                e.Name = f.Length > 1 ? f[1] : "";
                int ki;
                if (f.Length > 2 && int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out ki) && ki >= 0 && ki <= 5) e.Kind = (ValueKind)ki;
                int bk;
                if (f.Length > 3 && int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out bk)) e.BuiltinKey = bk;
                e.Note = f.Length > 4 ? f[4] : "";
                list.Add(e);
            }
            return list;
        }
    }

    /// <summary>一次写入操作的记录（修改前旧值 → 新值），用来撤销 / 安全恢复</summary>
    internal sealed class UndoRecord
    {
        public long Address;
        public ValueKind Kind;
        public ulong OldBits;
        public ulong NewBits;
        public string Name = "";
    }

    /// <summary>修改历史（内存里保留最近 50 条，供「撤销上一次修改」逐步退回）</summary>
    internal static class UndoHistory
    {
        private const int MAX = 50;
        private static readonly List<UndoRecord> stack = new List<UndoRecord>();

        public static int Count
        {
            get { lock (stack) { return stack.Count; } }
        }

        public static void Push(UndoRecord r)
        {
            if (r == null) return;
            lock (stack)
            {
                stack.Add(r);
                if (stack.Count > MAX) stack.RemoveAt(0);
            }
        }

        public static UndoRecord Pop()
        {
            lock (stack)
            {
                if (stack.Count == 0) return null;
                UndoRecord r = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                return r;
            }
        }

        public static UndoRecord Peek()
        {
            lock (stack)
            {
                if (stack.Count == 0) return null;
                return stack[stack.Count - 1];
            }
        }

        public static void Clear()
        {
            lock (stack) { stack.Clear(); }
        }
    }
}