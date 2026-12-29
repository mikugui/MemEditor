using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MemEditor
{
    /// <summary>找到的一个存档候选位置</summary>
    internal sealed class SaveHit
    {
        public string Path;
        public DateTime Modified;
        public int Score;
    }

    internal sealed class RootSpec
    {
        public string Path;
        public int Depth;
        public int Weight;
        public RootSpec(string p, int d, int w) { Path = p; Depth = d; Weight = w; }
    }

    /// <summary>存档搜索用的名字信息：关键词 + 完整名（用于整名匹配）+ 界面显示名</summary>
    internal sealed class SaveSearchTerms
    {
        public List<string> Keys = new List<string>();
        public List<string> FullNames = new List<string>();
        public string DisplayName = "";
    }

    /// <summary>
    /// 查找游戏存档位置：综合 exe 文件名、文件属性（ProductName / FileDescription）、
    /// 有意义的父文件夹名、Steam appmanifest 里的游戏名来提取关键词，
    /// 解决 game.exe / launcher.exe 这类通用启动名搜不到存档的问题。
    /// 过滤掉 the / off / is 这类小词和 bin / win64 等通用目录，排除游戏安装目录本身，
    /// 再按「像不像存档」打分排序。
    /// </summary>
    internal static class SaveFinder
    {
        private const int MaxInspected = 40000;
        private const int MaxResults = 8;

        private static readonly string[] SkipNames = new string[] {
            "cache", "caches", "code cache", "gpucache", "temp", "tmp", "logs", "log", "crashdumps", "crashpad",
            "node_modules", "microsoft", "google", "mozilla", "packages", "windowsapps", "nuget", "npm", "pip",
            "installer", "assembly", "shadercache", "webcache", "webcache2", "inetcache", "history", "backups",
            "steamapps", "workshop", "downloads", "onedrive", "wps", "office", "microsoftedge", "windows",
            "nvidia", "amd", "d3dscache", "connecteddevicesplatform", "comms", "publishers", "tiledatalayer",
            "virtualstore", "winget", "squirreltemp", "squirreltempcache", "vscode", "code", "adobe", "android",
            "jetbrains", "docker", "programs", "placeholdertilelogofolder", "crashreports", "diagnostics", "telemetry"
        };

        // 太常见、带不出游戏名的词，全部忽略
        private static readonly string[] StopWords = new string[] {
            "the", "and", "for", "with", "from", "your", "this", "that", "into", "onto", "over", "under",
            "off", "out", "all", "are", "was", "were", "has", "have", "had", "not", "but", "its", "his", "her",
            "our", "you", "they", "them", "their", "there", "here", "who", "how", "why", "what", "when",
            "game", "games", "client", "launcher", "launch", "play", "player", "main", "app", "application",
            "setup", "install", "installer", "update", "updater", "patcher", "version", "edition",
            "remastered", "remaster", "definitive", "deluxe", "complete", "ultimate", "collection", "bundle",
            "gold", "goty", "beta", "alpha", "demo", "trial", "test", "portable", "repack", "green", "crack",
            "fix", "patch", "mod", "data", "content", "assets", "unity", "unreal", "steam", "windows", "win32",
            "win64", "x64", "x86", "x32", "pc", "mac", "linux", "android", "ios", "mobile", "online", "offline",
            "single", "multi", "start", "run", "bin", "exe", "dll", "config", "shipping",
            "save", "saves", "saved", "sav", "savegame", "savegames", "savedata", "storage", "profile", "profiles",
            "settings", "setting", "userdata", "user", "users", "local", "file", "files", "folder", "backup", "backups",
            "record", "records", "temp", "cache", "documents", "document"
        };

        // 路径里常见的“容器目录”，不是游戏名，不能拿来当关键词
        private static readonly string[] ContainerNames = new string[] {
            "steamapps", "common", "binaries", "win64", "win32", "bin", "build", "builds", "release", "debug",
            "data", "content", "engine", "monobleedingedge", "managed", "plugins", "redist", "redistributable",
            "redistributables", "support", "tools", "installer", "installers", "unins", "crack", "portable",
            "repack", "pc", "windows", "win", "programfiles", "programfilesx86", "programdata", "users", "user", "local",
            "roaming", "locallow", "appdata", "documents", "desktop", "downloads", "steamlibrary", "steam",
            "gog", "goggames", "epic", "epicgames", "games", "windowsapps", "xboxgames", "packages", "temp", "tmp",
            "gamefolder", "gamedata"
        };

        public static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        private static bool IsStopWord(string n)
        {
            for (int i = 0; i < StopWords.Length; i++) if (n == StopWords[i]) return true;
            return false;
        }

        private static bool IsAllDigits(string s)
        {
            if (s.Length == 0) return true;
            for (int i = 0; i < s.Length; i++) if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        private static bool ValidToken(string n)
        {
            if (n.Length < 4) return false;
            if (IsAllDigits(n)) return false;
            if (IsStopWord(n)) return false;
            // 版本号 v1041 / 2024 之类
            if (n[0] == 'v' && IsAllDigits(n.Substring(1))) return false;
            return true;
        }

        /// <summary>把一段名字按空格/符号拆开，再把驼峰（如 SlayTheSpire）继续拆成小词</summary>
        private static void SplitRaw(List<string> outp, string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            StringBuilder cur = new StringBuilder();
            char prev = '\0';
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (!char.IsLetterOrDigit(c))
                {
                    if (cur.Length > 0) { outp.Add(cur.ToString()); cur.Length = 0; }
                    prev = '\0';
                    continue;
                }
                if (char.IsUpper(c) && cur.Length > 0 && (char.IsLower(prev) || char.IsDigit(prev)))
                {
                    outp.Add(cur.ToString());
                    cur.Length = 0;
                }
                cur.Append(c);
                prev = c;
            }
            if (cur.Length > 0) outp.Add(cur.ToString());
        }

        private static bool IsContainerName(string n)
        {
            for (int i = 0; i < ContainerNames.Length; i++) if (n == ContainerNames[i]) return true;
            return false;
        }

        private static bool IsEngineOrShippingName(string whole)
        {
            if (string.IsNullOrEmpty(whole)) return false;
            if (whole.StartsWith("unitygame") || whole.StartsWith("unityengine")) return true;
            if (whole.StartsWith("unrealengine")) return true;
            if (whole.EndsWith("win64shipping") || whole.EndsWith("winshipping")) return true;
            return false;
        }

        private static void AddUnique(List<string> list, string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase)) return;
            list.Add(value);
        }

        /// <summary>把一个名字拆成有效关键词，并记录完整名；通用名（game、launcher、bin 等）会被忽略</summary>
        private static void AddSearchName(SaveSearchTerms terms, string raw)
        {
            if (terms == null || string.IsNullOrWhiteSpace(raw)) return;
            raw = raw.Trim();
            if (raw.Length == 0) return;
            string rawLower = raw.ToLowerInvariant();
            if (rawLower.Contains("crashhandler") || rawLower.Contains("crashreport")
                || rawLower.Contains("unins") || rawLower.Contains("updater")
                || rawLower.Contains("vcredist") || rawLower.Contains("dxsetup"))
                return;

            string whole = Normalize(raw);
            if (whole.Length < 2) return;
            bool wholeOk = whole.Length >= 4 && !IsAllDigits(whole) && !IsStopWord(whole)
                && !IsContainerName(whole) && !IsEngineOrShippingName(whole);
            if (whole.Length >= 4 && whole[0] == 'v' && IsAllDigits(whole.Substring(1))) wholeOk = false;

            List<string> rawParts = new List<string>();
            SplitRaw(rawParts, raw);
            List<string> validParts = new List<string>();
            for (int i = 0; i < rawParts.Count; i++)
            {
                string n = Normalize(rawParts[i]);
                if (!ValidToken(n)) continue;
                if (IsContainerName(n)) continue;
                if (IsEngineOrShippingName(n)) continue;
                AddUnique(validParts, n);
            }

            if (!wholeOk && validParts.Count == 0) return;

            if (terms.DisplayName.Length == 0 && raw.Length <= 80) terms.DisplayName = raw;
            if (wholeOk) AddUnique(terms.FullNames, whole);
            if (validParts.Count > 0)
            {
                for (int i = 0; i < validParts.Count; i++) AddUnique(terms.Keys, validParts[i]);
            }
            else if (wholeOk)
            {
                AddUnique(terms.Keys, whole);
            }
        }

        private static void AddFileMetadataNames(SaveSearchTerms terms, string exePath)
        {
            try
            {
                FileVersionInfo vi = FileVersionInfo.GetVersionInfo(exePath);
                AddSearchName(terms, vi.ProductName);
                AddSearchName(terms, vi.FileDescription);
            }
            catch { }
        }

        private static void AddFolderSearchNames(SaveSearchTerms terms, string exeDir)
        {
            if (string.IsNullOrEmpty(exeDir)) return;
            string userProfile = "";
            try { userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\'); } catch { }
            string cur = exeDir.TrimEnd('\\');
            int added = 0;
            for (int depth = 0; depth < 7 && !string.IsNullOrEmpty(cur); depth++)
            {
                if (userProfile.Length > 0 && string.Equals(cur, userProfile, StringComparison.OrdinalIgnoreCase)) break;
                string parent = "";
                try { parent = Path.GetDirectoryName(cur); } catch { break; }
                string name = "";
                try { name = Path.GetFileName(cur); } catch { }
                if (!string.IsNullOrEmpty(name))
                {
                    string norm = Normalize(name);
                    int digits = 0;
                    for (int k = 0; k < norm.Length; k++) if (norm[k] >= '0' && norm[k] <= '9') digits++;
                    // 跳过临时目录 / GUID 这类随机名，以及太长或全是通用词的目录
                    if (norm.Length >= 4 && norm.Length <= 36 && digits < 8 && !IsAllDigits(norm) && !IsStopWord(norm)
                        && !IsContainerName(norm) && !IsEngineOrShippingName(norm) && !IsSkipped(name))
                    {
                        AddSearchName(terms, name);
                        if (terms.DisplayName.Length == 0 || terms.DisplayName.ToLowerInvariant().Contains("shipping")
                            || terms.DisplayName.ToLowerInvariant().Contains("win64"))
                            terms.DisplayName = name;
                        added++;
                        if (added >= 3) break;
                    }
                }
                if (string.IsNullOrEmpty(parent) || string.Equals(parent.TrimEnd('\\'), cur, StringComparison.OrdinalIgnoreCase)) break;
                cur = parent.TrimEnd('\\');
                // 到达盘符根目录就停
                string root = "";
                try { root = Path.GetPathRoot(cur); } catch { }
                if (root.Length > 0 && string.Equals(root.TrimEnd('\\'), cur, StringComparison.OrdinalIgnoreCase)) break;
            }
        }

        /// <summary>综合多个来源生成搜索名，解决 game.exe 这类通用名没有关键词的问题</summary>
        public static SaveSearchTerms BuildSearchTerms(string exePath, string extra)
        {
            SaveSearchTerms terms = new SaveSearchTerms();
            if (!string.IsNullOrEmpty(extra)) AddSearchName(terms, extra);

            string stem = "";
            string exeDir = "";
            if (!string.IsNullOrEmpty(exePath))
            {
                try { stem = Path.GetFileNameWithoutExtension(exePath); } catch { }
                try { exeDir = Path.GetDirectoryName(exePath); } catch { }
                AddSearchName(terms, stem);
                AddFileMetadataNames(terms, exePath);
                AddFolderSearchNames(terms, exeDir);
                try
                {
                    string steamPath = GetSteamPath();
                    if (!string.IsNullOrEmpty(steamPath))
                    {
                        string steamName;
                        FindSteamAppData(exePath, steamPath, out steamName);
                        AddSearchName(terms, steamName);
                    }
                }
                catch { }
            }
            return terms;
        }

        public static List<string> BuildKeywords(string exePath, string extra)
        {
            return BuildSearchTerms(exePath, extra).Keys;
        }

        /// <summary>界面标题用：猜一个更像游戏名的名字（exe 名普通时改用产品名 / 文件夹名 / Steam 名称）</summary>
        public static string GuessGameName(string exePath)
        {
            try { return BuildSearchTerms(exePath, "").DisplayName; }
            catch { return ""; }
        }

        private static bool IsSkipped(string dirName)
        {
            string n = dirName.ToLowerInvariant();
            for (int i = 0; i < SkipNames.Length; i++) if (n == SkipNames[i]) return true;
            return false;
        }

        /// <summary>
        /// 目录名和游戏名有多像：0 = 不像，越大越像。
        /// 只有两种情况算「像」：
        ///  1) 整个目录名基本就是游戏名（或带有版本号），如 "The Saintess in the Dungeon Is Slacking Off"；
        ///  2) 目录名拆成词后，每个有意义的词都能对上游戏名里的词（允许前缀/后缀，如 HadesSave、Save_Hades），
        ///     像 princess-knight-steam 这种只碰到一个词的不算，避免把无关文件夹混进来。
        /// </summary>
        private static int MatchScore(string dirName, List<string> keys, List<string> cores)
        {
            string n = Normalize(dirName);
            if (n.Length < 4 || keys.Count == 0) return 0;
            bool phrase = false;
            if (cores != null)
            {
                for (int c = 0; c < cores.Count && !phrase; c++)
                {
                    string coreNorm = cores[c];
                    if (coreNorm.Length < 5) continue;
                    if (n.Contains(coreNorm)) phrase = true;
                    else if (coreNorm.Contains(n) && n.Length >= coreNorm.Length * 0.55) phrase = true;
                }
            }
            List<string> raw = new List<string>();
            SplitRaw(raw, dirName);
            int sig = 0, matched = 0;
            for (int i = 0; i < raw.Count; i++)
            {
                string w = Normalize(raw[i]);
                if (w.Length < 3) continue;
                if (IsStopWord(w)) continue;
                sig++;
                bool hit = false;
                for (int k = 0; k < keys.Count && !hit; k++)
                {
                    string key = keys[k];
                    if (w == key) hit = true;
                    else if (w.Length <= key.Length * 2 + 2 && (w.StartsWith(key) || w.EndsWith(key))) hit = true;
                }
                if (hit) matched++;
            }
            bool wordsOk = sig > 0 && matched == sig;
            if (!phrase && !wordsOk) return 0;
            int score = matched * 10 + (phrase ? 32 : 0);
            return score;
        }

        private static List<RootSpec> GetRoots()
        {
            List<RootSpec> roots = new List<RootSpec>();
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            AddRoot(roots, Path.Combine(profile, "AppData", "LocalLow"), 3, 20);
            AddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), 3, 14);
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (docs.Length > 0) AddRoot(roots, Path.Combine(docs, "My Games"), 2, 16);
            AddRoot(roots, docs, 3, 12);
            AddRoot(roots, Path.Combine(profile, "Saved Games"), 3, 14);
            AddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), 3, 8);
            return roots;
        }

        private static void AddRoot(List<RootSpec> roots, string p, int depth, int weight)
        {
            if (string.IsNullOrEmpty(p)) return;
            for (int i = 0; i < roots.Count; i++) if (string.Equals(roots[i].Path, p, StringComparison.OrdinalIgnoreCase)) return;
            roots.Add(new RootSpec(p, depth, weight));
        }

        private sealed class TempHit
        {
            public string Path;
            public int Score;
        }

        private static List<TempHit> ScanRoot(RootSpec root, List<string> keys, List<string> cores, int[] inspected, Action<int, string> progress, Func<bool> cancelled)
        {
            List<TempHit> found = new List<TempHit>();
            if (!Directory.Exists(root.Path)) return found;
            Queue<KeyValuePair<string, int>> queue = new Queue<KeyValuePair<string, int>>();
            queue.Enqueue(new KeyValuePair<string, int>(root.Path, 0));
            while (queue.Count > 0)
            {
                if (cancelled != null && cancelled()) break;
                KeyValuePair<string, int> cur = queue.Dequeue();
                string[] sub;
                try { sub = Directory.GetDirectories(cur.Key); }
                catch { continue; }
                int n = Interlocked.Increment(ref inspected[0]);
                if (n > MaxInspected) break;
                if (progress != null && (n % 24) == 0) progress(n, cur.Key);
                for (int i = 0; i < sub.Length; i++)
                {
                    string d = sub[i];
                    string nm;
                    try { nm = Path.GetFileName(d); } catch { continue; }
                    if (nm.Length == 0 || IsSkipped(nm)) continue;
                    int ms = MatchScore(nm, keys, cores);
                    if (ms > 0)
                    {
                        TempHit th = new TempHit();
                        th.Path = d;
                        th.Score = ms + root.Weight;
                        found.Add(th);
                    }
                    if (cur.Value + 1 < root.Depth)
                    {
                        try
                        {
                            FileAttributes attr = File.GetAttributes(d);
                            if ((attr & FileAttributes.ReparsePoint) != 0) continue;
                        }
                        catch { continue; }
                        queue.Enqueue(new KeyValuePair<string, int>(d, cur.Value + 1));
                    }
                }
            }
            return found;
        }

        private static void AddHit(string path, int score, Dictionary<string, SaveHit> seen, List<SaveHit> hits)
        {
            try
            {
                path = path.TrimEnd('\\');
                if (seen.ContainsKey(path)) return;
                string pfx = path + "\\";
                for (int i = hits.Count - 1; i >= 0; i--)
                {
                    string h = hits[i].Path;
                    if (h.StartsWith(pfx, StringComparison.OrdinalIgnoreCase)) { seen.Remove(h); hits.RemoveAt(i); continue; }
                    if (path.StartsWith(h + "\\", StringComparison.OrdinalIgnoreCase)) return;
                }
                DateTime mt = DateTime.MinValue;
                try { mt = Directory.GetLastWriteTime(path); } catch { }
                // 最近改过的文件夹更像存档
                if (mt > DateTime.MinValue)
                {
                    double days = (DateTime.Now - mt).TotalDays;
                    if (days <= 3 && days >= -1) score += 12;
                    else if (days <= 14) score += 6;
                }
                SaveHit hit = new SaveHit();
                hit.Path = path;
                hit.Modified = mt;
                hit.Score = score;
                seen[path] = hit;
                hits.Add(hit);
            }
            catch { }
        }

        public static List<SaveHit> Find(string exePath, string extra, Action<int, string> progress, Func<bool> cancelled)
        {
            MarkSlot5.Touch();
            List<SaveHit> hits = new List<SaveHit>();
            Dictionary<string, SaveHit> seen = new Dictionary<string, SaveHit>(StringComparer.OrdinalIgnoreCase);
            SaveSearchTerms terms = BuildSearchTerms(exePath, extra);
            List<string> keys = terms.Keys;
            if (keys.Count == 0) return hits;
            List<string> cores = terms.FullNames;

            int[] inspected = new int[1];
            List<RootSpec> roots = GetRoots();
            List<TempHit>[] perRoot = new List<TempHit>[roots.Count];
            List<Thread> workers = new List<Thread>();
            for (int r = 0; r < roots.Count; r++)
            {
                RootSpec rs = roots[r];
                int slot = r;
                Thread th = new Thread(delegate()
                {
                    try { perRoot[slot] = ScanRoot(rs, keys, cores, inspected, progress, cancelled); }
                    catch { }
                });
                th.IsBackground = true;
                workers.Add(th);
                th.Start();
            }
            for (int i = 0; i < workers.Count; i++)
            {
                try { workers[i].Join(); } catch { }
            }
            for (int r = 0; r < perRoot.Length; r++)
            {
                if (perRoot[r] == null) continue;
                for (int i = 0; i < perRoot[r].Count; i++) AddHit(perRoot[r][i].Path, perRoot[r][i].Score, seen, hits);
            }

            // Steam 云存档：userdata\<账号>\<AppID>\remote
            try
            {
                string steamPath = GetSteamPath();
                if (!string.IsNullOrEmpty(steamPath))
                {
                    string steamName;
                    string appId = FindSteamAppData(exePath, steamPath, out steamName);
                    if (!string.IsNullOrEmpty(appId))
                    {
                        string ud = Path.Combine(steamPath, "userdata");
                        if (Directory.Exists(ud))
                        {
                            string[] accs = Directory.GetDirectories(ud);
                            for (int i = 0; i < accs.Length; i++)
                            {
                                string remote = Path.Combine(accs[i], appId, "remote");
                                if (Directory.Exists(remote)) AddHit(remote, 30, seen, hits);
                            }
                        }
                    }
                }
            }
            catch { }

            hits.Sort(delegate(SaveHit a, SaveHit b)
            {
                int c = b.Score.CompareTo(a.Score);
                if (c != 0) return c;
                return b.Modified.CompareTo(a.Modified);
            });
            if (hits.Count > MaxResults) hits.RemoveRange(MaxResults, hits.Count - MaxResults);
            return hits;
        }

        private static string GetSteamPath()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey("Software\\Valve\\Steam"))
                {
                    if (k == null) return null;
                    string p = k.GetValue("SteamPath") as string;
                    if (string.IsNullOrEmpty(p)) return null;
                    p = p.Replace('/', '\\');
                    return Directory.Exists(p) ? p : null;
                }
            }
            catch { return null; }
        }

        private static string ExtractVdfValue(string content, string key, int start)
        {
            string pat = "\"" + key + "\"";
            int idx = content.IndexOf(pat, start, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;
            int q1 = content.IndexOf('"', idx + pat.Length);
            if (q1 < 0) return null;
            int q2 = content.IndexOf('"', q1 + 1);
            if (q2 < 0) return null;
            return content.Substring(q1 + 1, q2 - q1 - 1).Replace("\\\\", "\\");
        }

        private static List<string> GetSteamLibraries(string steamPath)
        {
            List<string> libs = new List<string>();
            libs.Add(steamPath);
            try
            {
                string[] candidates = new string[] {
                    Path.Combine(steamPath, "steamapps", "libraryfolders.vdf"),
                    Path.Combine(steamPath, "config", "libraryfolders.vdf")
                };
                for (int c = 0; c < candidates.Length; c++)
                {
                    if (!File.Exists(candidates[c])) continue;
                    string text = File.ReadAllText(candidates[c]);
                    int pos = 0;
                    string pat = "\"path\"";
                    while (pos < text.Length)
                    {
                        int idx = text.IndexOf(pat, pos, StringComparison.OrdinalIgnoreCase);
                        if (idx < 0) break;
                        int q1 = text.IndexOf('"', idx + pat.Length);
                        if (q1 < 0) break;
                        int q2 = text.IndexOf('"', q1 + 1);
                        if (q2 < 0) break;
                        string p = text.Substring(q1 + 1, q2 - q1 - 1).Replace("\\\\", "\\");
                        pos = q2 + 1;
                        if (string.IsNullOrEmpty(p)) continue;
                        bool dup = false;
                        for (int i = 0; i < libs.Count; i++) if (string.Equals(libs[i].TrimEnd('\\'), p.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) dup = true;
                        if (!dup) libs.Add(p);
                    }
                    break;
                }
            }
            catch { }
            return libs;
        }

        private static string FindSteamAppData(string exePath, string steamPath, out string gameName)
        {
            gameName = null;
            if (string.IsNullOrEmpty(exePath)) return null;
            try
            {
                string exeDir = Path.GetDirectoryName(exePath);
                if (string.IsNullOrEmpty(exeDir)) return null;
                exeDir = exeDir.TrimEnd('\\') + "\\";
                List<string> libs = GetSteamLibraries(steamPath);
                for (int l = 0; l < libs.Count; l++)
                {
                    string apps = Path.Combine(libs[l], "steamapps");
                    if (!Directory.Exists(apps)) continue;
                    string[] acfs;
                    try { acfs = Directory.GetFiles(apps, "appmanifest_*.acf"); }
                    catch { continue; }
                    for (int a = 0; a < acfs.Length; a++)
                    {
                        string txt;
                        try { txt = File.ReadAllText(acfs[a]); }
                        catch { continue; }
                        string installDir = ExtractVdfValue(txt, "installdir", 0);
                        if (string.IsNullOrEmpty(installDir)) continue;
                        string gameDir = Path.Combine(apps, "common", installDir).TrimEnd('\\') + "\\";
                        if (exeDir.StartsWith(gameDir, StringComparison.OrdinalIgnoreCase))
                        {
                            string fn = Path.GetFileNameWithoutExtension(acfs[a]);
                            string digits = fn.Replace("appmanifest_", "");
                            if (digits.Length > 0)
                            {
                                gameName = ExtractVdfValue(txt, "name", 0);
                                return digits;
                            }
                        }
                    }
                }
            }
            catch { }
            return null;
        }
    }

    /// <summary>“找游戏存档”窗口：傻瓜式，打开就自动找，找到后点一个按钮打开文件夹</summary>
    internal static class SaveFinderDialog
    {
        private static Color Accent { get { return Ui.Accent; } }
        private static Color AccentDark { get { return Ui.AccentDark; } }
        private static Color SoftBtn { get { return Ui.Soft; } }
        private static Color SoftHover { get { return Ui.SoftHover; } }
        private static Color TextColor { get { return Ui.Text; } }
        private static Color SubText { get { return Ui.Sub; } }
        private static Color Green { get { return Ui.Green; } }
        private static Color Orange { get { return Ui.OrangeText; } }

        private static SoftButton MakeBtn(string text, Color back, Color hover, Color fore, int x, int y, int w, int h, float fontSize, bool bold)
        {
            SoftButton b = new SoftButton();
            b.Text = text;
            b.Font = new Font("Microsoft YaHei UI", fontSize, bold ? FontStyle.Bold : FontStyle.Regular);
            b.BackColor = back;
            b.HoverBack = hover;
            b.ForeColor = fore;
            b.Radius = 14;
            b.Cursor = Cursors.Hand;
            b.Bounds = new Rectangle(x, y, w, h);
            b.TabStop = false;
            return b;
        }

        public static void Show(IWin32Window owner, string defaultExePath)
        {
            Font fBase = new Font("Microsoft YaHei UI", 9.5F);

            SoftDialog f = new SoftDialog();
            f.Text = Lang.T("找游戏存档");
            f.ClientSize = new Size(740, 588);
            f.Font = fBase;

            SoftDialogHeader header = new SoftDialogHeader();
            header.Title = Lang.T("找游戏存档");
            header.Glyph = "";
            header.TileColor = Ui.OrangeBg;
            header.CustomIcon = delegate(Graphics g, RectangleF box)
            {
                Ui.DrawSaveFolder(g, box, Color.FromArgb(0xF5, 0x9A, 0x22), Color.FromArgb(255, 244, 226));
            };
            header.Bounds = new Rectangle(0, 0, 740, 64);
            f.Controls.Add(header);

            CardPanel statusCard = new CardPanel();
            statusCard.Radius = 14;
            statusCard.Shadow = false;
            statusCard.Fill = Color.White;
            statusCard.Border = Ui.CardBorder;
            statusCard.Bounds = new Rectangle(20, 68, 700, 54);
            f.Controls.Add(statusCard);

            Label lblStatus = new Label();
            lblStatus.Font = new Font("Microsoft YaHei UI", 9.5F);
            lblStatus.ForeColor = SubText;
            lblStatus.BackColor = Color.Transparent;
            lblStatus.AutoEllipsis = true;
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            lblStatus.Bounds = new Rectangle(16, 5, 668, 44);
            lblStatus.Text = Lang.T("准备中…");
            statusCard.Controls.Add(lblStatus);

            Action<string, Color> setStatus = delegate(string text, Color fore)
            {
                lblStatus.Text = text;
                lblStatus.ForeColor = fore;
                if (fore == Green) { statusCard.Fill = Ui.GreenBg; statusCard.Border = Ui.GreenBorder; }
                else if (fore == Orange) { statusCard.Fill = Ui.OrangeBg; statusCard.Border = Ui.OrangeBorder; }
                else if (fore == SubText) { statusCard.Fill = Ui.CardAlt; statusCard.Border = Ui.CardBorder; }
                else { statusCard.Fill = Ui.Card; statusCard.Border = Ui.CardBorder; }
                statusCard.Invalidate();
            };

            CardPanel listCard = new CardPanel();
            listCard.Radius = 16;
            listCard.Shadow = false;
            listCard.Fill = Color.White;
            listCard.Border = Ui.CardBorder;
            listCard.Bounds = new Rectangle(20, 134, 700, 374);
            f.Controls.Add(listCard);

            BufferedListView lv = new BufferedListView();
            lv.View = View.Details;
            lv.FullRowSelect = true;
            lv.HideSelection = false;
            lv.MultiSelect = false;
            lv.BorderStyle = BorderStyle.None;
            lv.BackColor = Color.White;
            lv.ForeColor = TextColor;
            lv.Font = new Font("Microsoft YaHei UI", 9.5F);
            lv.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            lv.ShowItemToolTips = true;
            lv.OwnerDraw = true;
            lv.SmallImageList = new ImageList();
            lv.SmallImageList.ImageSize = new Size(1, 34);
            lv.Bounds = new Rectangle(10, 8, 680, 358);
            lv.Columns.Add(Lang.T("存档最可能在这些文件夹（第一个最像）"), 518);
            lv.Columns.Add(Lang.T("最近修改"), 142);
            listCard.Controls.Add(lv);

            int headerH = 26;
            Panel headerPatch = new Panel();
            headerPatch.BackColor = Ui.TableHeaderBg;
            headerPatch.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(Ui.TableHeaderLine, 1f))
                    pe.Graphics.DrawLine(p, 0, headerPatch.Height - 1, headerPatch.Width, headerPatch.Height - 1);
            };
            listCard.Controls.Add(headerPatch);
            headerPatch.BringToFront();

            Action layoutLv = delegate
            {
                int w = lv.ClientSize.Width;
                if (w < 120 || lv.Columns.Count != 2) return;
                int c1 = 142;
                lv.Columns[0].Width = Math.Max(120, w - c1 - 22);
                lv.Columns[1].Width = c1;
                int total = lv.Columns[0].Width + lv.Columns[1].Width;
                int x = lv.Left + total;
                int rw = lv.Right - x;
                if (rw > 0)
                {
                    headerPatch.Bounds = new Rectangle(x, lv.Top, rw, headerH);
                    headerPatch.Visible = true;
                    headerPatch.BringToFront();
                }
                else headerPatch.Visible = false;
            };
            lv.Resize += delegate { layoutLv(); };
            layoutLv();
            lv.DrawColumnHeader += delegate(object s, DrawListViewColumnHeaderEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                headerH = e.Bounds.Height;
                using (SolidBrush b = new SolidBrush(Ui.TableHeaderBg)) g.FillRectangle(b, e.Bounds);
                using (Pen p = new Pen(Ui.TableHeaderLine, 1f))
                    g.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                using (Font hf = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold))
                    Ui.DrawText(g, e.Header.Text, hf, TextColor, new RectangleF(e.Bounds.Left + 12, e.Bounds.Top, Math.Max(10, e.Bounds.Width - 16), e.Bounds.Height), StringAlignment.Near, StringAlignment.Center, true);
            };
            lv.DrawItem += delegate(object s, DrawListViewItemEventArgs e) { /* 底色交给每个 DrawSubItem，避免局部刷新擦白 */ };
            lv.DrawSubItem += delegate(object s, DrawListViewSubItemEventArgs e)
            {
                if (e.Item == null || e.SubItem == null) return;
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color bg = e.Item.Selected ? Ui.TableRowSel : (e.Item.Index % 2 == 0 ? Ui.Card : Ui.TableRowAlt);
                using (SolidBrush b = new SolidBrush(bg)) g.FillRectangle(b, e.Bounds);
                if (e.ColumnIndex == 0)
                {
                    // 小号橙色文件夹图标（与主界面「存档管理」卡片同一套语言）
                    RectangleF ib = new RectangleF(e.Bounds.Left + 10, e.Bounds.Top + (e.Bounds.Height - 15) / 2f, 18f, 15f);
                    Color fo = e.Item.Selected ? Color.FromArgb(0xEE, 0x8A, 0x1A) : Color.FromArgb(0xF0, 0x9A, 0x2E);
                    using (SolidBrush fb = new SolidBrush(fo))
                    {
                        using (GraphicsPath tab = Ui.Round(new RectangleF(ib.X, ib.Y - 2.5f, 9f, 6f), 1.8f)) g.FillPath(fb, tab);
                        using (GraphicsPath body = Ui.Round(new RectangleF(ib.X, ib.Y + 0.5f, ib.Width, ib.Height - 0.5f), 2.6f)) g.FillPath(fb, body);
                    }
                    using (Pen hp = new Pen(Color.FromArgb(255, 244, 226), 1.5f))
                    {
                        hp.StartCap = LineCap.Round; hp.EndCap = LineCap.Round;
                        g.DrawLine(hp, ib.X + 4f, ib.Y + 4.5f, ib.Right - 4f, ib.Y + 4.5f);
                    }
                    Ui.DrawText(g, e.SubItem.Text, lv.Font, TextColor, new RectangleF(e.Bounds.Left + 36, e.Bounds.Top, Math.Max(10, e.Bounds.Width - 42), e.Bounds.Height), StringAlignment.Near, StringAlignment.Center, true);
                }
                else
                {
                    Ui.DrawText(g, e.SubItem.Text, lv.Font, SubText, new RectangleF(e.Bounds.Left + 12, e.Bounds.Top, Math.Max(10, e.Bounds.Width - 16), e.Bounds.Height), StringAlignment.Near, StringAlignment.Center, true);
                }
            };

            SoftButton btnOpen = MakeBtn(Lang.T("打开文件夹"), Accent, AccentDark, Color.White, 20, 526, 160, 40, 10F, true);
            btnOpen.Enabled = false;
            f.Controls.Add(btnOpen);
            SoftButton btnFind = MakeBtn(Lang.T("重新找一次"), SoftBtn, SoftHover, TextColor, 192, 526, 150, 40, 10F, false);
            f.Controls.Add(btnFind);
            SoftButton btnManual = MakeBtn(Lang.T("手动输入游戏名"), SoftBtn, SoftHover, TextColor, 354, 526, 168, 40, 10F, false);
            f.Controls.Add(btnManual);
            SoftButton btnClose = MakeBtn(Lang.T("关闭"), SoftBtn, SoftHover, TextColor, 610, 526, 110, 40, 10F, false);
            btnClose.DialogResult = DialogResult.Cancel;
            f.Controls.Add(btnClose);
            f.CancelButton = btnClose;

            string exePath = defaultExePath ?? "";
            string manualName = "";
            bool searching = false;
            bool cancelled = false;

            Action refreshButtons = delegate
            {
                bool has = lv.SelectedItems.Count > 0;
                btnOpen.Enabled = !searching && has;
                btnOpen.BackColor = btnOpen.Enabled ? Accent : Ui.DisabledBtn;
                btnFind.Enabled = !searching;
                btnManual.Enabled = !searching;
            };

            Action setTitleForExe = delegate
            {
                string name = manualName;
                if (string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(exePath))
                {
                    try { name = SaveFinder.GuessGameName(exePath); } catch { }
                    if (string.IsNullOrEmpty(name))
                    {
                        try { name = Path.GetFileNameWithoutExtension(exePath); } catch { }
                    }
                }
                if (name.Length > 30) name = name.Substring(0, 29) + "…";
                header.Title = name.Length > 0 ? Lang.F("为《{0}》找存档", name) : Lang.T("找游戏存档");
                header.Invalidate();
            };
            setTitleForExe();

            Action pickExe = null;
            Action doSearch = null;

            doSearch = delegate
            {
                if (searching) return;
                if (string.IsNullOrEmpty(exePath) && string.IsNullOrWhiteSpace(manualName))
                {
                    if (pickExe != null) pickExe();
                    return;
                }
                SaveSearchTerms terms = SaveFinder.BuildSearchTerms(exePath, manualName);
                if (terms.Keys.Count == 0)
                {
                    lv.Items.Clear();
                    searching = false;
                    setStatus(Lang.T("名字太普通，自动猜不到游戏名。\r\n请点下面「手动输入游戏名」，输入游戏名后再找。"), Orange);
                    refreshButtons();
                    return;
                }
                string shownName = terms.DisplayName ?? "";
                if (shownName.Length > 30) shownName = shownName.Substring(0, 29) + "…";
                searching = true;
                cancelled = false;
                lv.Items.Clear();
                setStatus(shownName.Length > 0
                    ? Lang.F("正在按《{0}》查找，请稍等几秒…", shownName)
                    : Lang.T("正在找，请稍等几秒…"), SubText);
                refreshButtons();
                string exeArg = exePath;
                string extraArg = manualName;
                Thread t = new Thread(delegate()
                {
                    List<SaveHit> hits = SaveFinder.Find(exeArg, extraArg, delegate(int n, string cur) { }, delegate { return cancelled; });
                    try
                    {
                        if (!f.IsHandleCreated || f.IsDisposed) return;
                        f.BeginInvoke((MethodInvoker)delegate
                        {
                            searching = false;
                            lv.BeginUpdate();
                            lv.Items.Clear();
                            for (int i = 0; i < hits.Count; i++)
                            {
                                ListViewItem it = new ListViewItem(hits[i].Path);
                                it.SubItems.Add(hits[i].Modified > new DateTime(1900, 1, 1) ? hits[i].Modified.ToString("yyyy-MM-dd HH:mm") : "-");
                                lv.Items.Add(it);
                            }
                            lv.EndUpdate();
                            if (hits.Count > 0)
                            {
                                lv.Items[0].Selected = true;
                                lv.Items[0].Focused = true;
                                setStatus(hits.Count == 1
                                    ? Lang.T("找到了！点下面蓝色的「打开文件夹」就能看到。")
                                    : Lang.F("找到了 {0} 个可能的位置，第一个最可能是存档（已选中）。\r\n直接点下面蓝色的「打开文件夹」即可；不对的话再点列表里别的试试。", hits.Count), Green);
                            }
                            else
                            {
                                setStatus(Lang.T("没找到存档文件夹。\r\n小提示：先进游戏存一次档，再点「重新找一次」试试。"), Orange);
                            }
                            refreshButtons();
                        });
                    }
                    catch { }
                });
                t.IsBackground = true;
                t.Start();
            };

            pickExe = delegate
            {
                using (OpenFileDialog dlg = new OpenFileDialog())
                {
                    dlg.Title = Lang.T("选择游戏程序（.exe）");
                    dlg.Filter = Lang.T("游戏程序 (*.exe)|*.exe");
                    dlg.CheckFileExists = true;
                    if (dlg.ShowDialog(f) == DialogResult.OK)
                    {
                        exePath = dlg.FileName;
                        manualName = "";
                        setTitleForExe();
                        doSearch();
                    }
                }
            };

            btnManual.Click += delegate
            {
                string curName = manualName;
                if (string.IsNullOrEmpty(curName) && !string.IsNullOrEmpty(exePath))
                {
                    try { curName = SaveFinder.GuessGameName(exePath); } catch { }
                }
                string input = InputDialog.Show(f,
                    Lang.T("手动输入游戏名"),
                    Lang.T("输入游戏名（例如 Hollow Knight），会按这个名字重新找存档。"),
                    curName ?? "", 60, false);
                if (string.IsNullOrEmpty(input)) return;
                manualName = input.Trim();
                setTitleForExe();
                doSearch();
            };

            lv.SelectedIndexChanged += delegate { refreshButtons(); };
            btnFind.Click += delegate
            {
                if (string.IsNullOrEmpty(exePath) && string.IsNullOrWhiteSpace(manualName)) pickExe();
                else doSearch();
            };
            btnOpen.Click += delegate
            {
                if (lv.SelectedItems.Count == 0) return;
                try
                {
                    Process.Start("explorer.exe", "\"" + lv.SelectedItems[0].Text + "\"");
                    setStatus(Lang.T("已在资源管理器里打开了这个文件夹。"), Green);
                }
                catch { }
            };
            lv.DoubleClick += delegate
            {
                if (lv.SelectedItems.Count == 0) return;
                try { Process.Start("explorer.exe", "\"" + lv.SelectedItems[0].Text + "\""); }
                catch { }
            };
            f.FormClosed += delegate { cancelled = true; };
            f.Shown += delegate
            {
                if (!string.IsNullOrEmpty(exePath))
                {
                    doSearch();
                }
                else
                {
                    setStatus(Lang.T("还没选定游戏：点「选择游戏程序」选 exe，或点「手动输入游戏名」直接找。"), TextColor);
                    btnFind.Text = Lang.T("选择游戏程序");
                    refreshButtons();
                }
            };

            f.ShowDialog(owner);
        }
    }
}