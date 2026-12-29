using System;
using System.Collections.Generic;
using System.Globalization;

namespace MemEditor
{
    /// <summary>
    /// 界面多语言（简体中文 / 日本語 / English）。
    /// 字典的 key 是简体中文原文（含格式化占位符），value = [日语, 英语]。
    /// 找不到译文时直接回退到中文原文。
    /// </summary>
    public static class Lang
    {
        public static string Code = "zh"; // zh / ja / en
        private static readonly Dictionary<string, string[]> Map = new Dictionary<string, string[]>();

        static Lang() { Build(); AddV7(); AddV8(); }

        public static bool IsZh { get { return Code == "zh"; } }

        public static string T(string zh)
        {
            if (string.IsNullOrEmpty(zh)) return zh;
            if (Code == "zh") return zh;
            string[] v;
            if (!Map.TryGetValue(zh, out v)) return zh;
            string s = (Code == "ja") ? v[0] : v[1];
            return string.IsNullOrEmpty(s) ? zh : s;
        }

        public static string F(string zhFormat, params object[] args)
        {
            string fmt = T(zhFormat);
            try { return string.Format(CultureInfo.CurrentCulture, fmt, args); }
            catch { return zhFormat; }
        }

        /// <summary>只接受 zh / ja / en，其余一律按中文处理</summary>
        public static void Set(string code)
        {
            if (code != "ja" && code != "en") code = "zh";
            Code = code;
        }

        public static string DisplayNameOf(string code)
        {
            if (code == "ja") return "日本語";
            if (code == "en") return "English";
            return "简体中文";
        }

        private static void Add(string zh, string ja, string en)
        {
            Map[zh] = new string[] { ja, en };
        }

        private static void Build()
        {
            // ---------- 主窗口框架 / 顶栏 ----------
            Add("简易内存修改器 · MemEditor", "かんたんメモリ改造ツール · MemEditor", "Simple Memory Editor · MemEditor");
            Add("目标进程", "対象プロセス", "Target process");
            Add("刷新列表", "更新", "Refresh");
            Add("选择游戏 exe…", "ゲーム exe を選択…", "Pick game exe…");
            Add("仅显示有窗口的进程", "ウィンドウのあるプロセスのみ", "Windowed processes only");
            Add("一键找存档", "セーブ場所を探す", "Find saves");
            Add("置顶", "最前面", "Pin");
            Add("设置", "設定", "Settings");

            // ---------- 变速卡片 ----------
            Add("游戏变速", "ゲーム速度変更", "Game speed");
            Add("注入 speedhack_x64.dll，让目标进程的计时变快 / 变慢（仅 64 位单机游戏，0.25x ～ 20x，拖动滑块调节）",
                "speedhack_x64.dll を注入して対象プロセスの時間を速く／遅くします（64 ビット単機ゲーム専用、0.25x ～ 20x、スライダーで調整）",
                "Injects speedhack_x64.dll to speed up / slow down the target's clock (64-bit single-player games only, 0.25x – 20x, drag the slider)");
            Add("倍率", "倍率", "Speed");
            Add("开启 / 应用", "適用", "Apply");
            Add("恢复正常", "通常速度に戻す", "Normal speed");
            Add("未开启（附加进程后可用）", "未適用（プロセス接続後に使用可能）", "Off (attach a process first)");
            Add("已开启：{0:0.##}x（PID {1}）", "適用中：{0:0.##}x（PID {1}）", "On: {0:0.##}x (PID {1})");
            Add("开启失败", "適用失敗", "Apply failed");
            Add("变速失败", "速度変更失敗", "Speed change failed");
            Add("尚未开启变速", "速度変更は未適用です", "Speed change not active yet");
            Add("已恢复正常速度（1.0x）", "通常速度に戻しました（1.0x）", "Back to normal speed (1.0x)");

            // ---------- 左侧：数值扫描 ----------
            Add("数值扫描", "数値スキャン", "Value scan");
            Add("＋ 自定义", "＋ 追加", "＋ Custom");
            Add("数值", "数値", "Value");
            Add("类型", "型", "Type");
            Add("首 次 扫 描", "最 初 の ス キ ャ ン", "F I R S T   S C A N");
            Add("再 次 扫 描", "再 ス キ ャ ン", "S C A N   A G A I N");
            Add("再次扫描方式（只筛选当前标签的结果）", "再スキャン方法（現在のタブの結果だけ絞り込み）", "Next scan mode (current tab only)");
            Add("等于输入的值", "入力した値に等しい", "Equals entered value");
            Add("数值变化了", "数値が変化した", "Value changed");
            Add("数值没变化", "数値が変化していない", "Value unchanged");
            Add("重置扫描", "リセット", "Reset");
            Add("输入数值后点击「首次扫描」。", "数値を入力して「最初のスキャン」を押してください。", "Enter a value, then click “First scan”.");
            Add("用法：选好标签并填入数值，点「首次扫描」；之后按钮会变成「再次扫描」，回游戏让数值变化后填新值再点它。点「重置扫描」会清空当前标签结果并变回「首次扫描」。各标签的搜索互不干扰。",
                "使い方：タブを選んで数値を入れ、「最初のスキャン」を押します。ボタンは「再スキャン」に変わるので、ゲームで数値が変わったら新しい値を入れて押します。「リセット」で現在のタブの結果を消して「最初のスキャン」に戻ります。タブごとの検索は互いに影響しません。",
                "How to: pick a tab, enter the value and click “First scan”. The button then becomes “Scan again”: change the value in-game, type the new value and click it. “Reset” clears this tab and returns to “First scan”. Tabs never interfere with each other.");

            // ---------- 中间 / 右侧卡片 ----------
            Add("扫描结果", "スキャン結果", "Scan results");
            Add("扫描结果 · {0}", "スキャン結果 · {0}", "Scan results · {0}");
            Add("共 {0:N0} 个", "計 {0:N0} 件", "{0:N0} found");
            Add("地址", "アドレス", "Address");
            Add("当前值", "現在値", "Value");
            Add("加入地址表（选中行）", "アドレス表に追加（選択行）", "Add to list (selected)");
            Add("双击结果行也可以加入地址表", "結果をダブルクリックでも追加できます", "Double-click a result to add it too");
            Add("地址表", "アドレス表", "Address list");
            Add("双击改值 · 点小锁冻结 · 右键更多", "ダブルクリック編集・ロック固定・右クリックその他", "Dbl-click: edit · lock: freeze · right-click: more");
            Add("名称", "名前", "Name");
            Add("锁", "ロック", "Lock");
            Add("从地址表移除", "アドレス表から削除", "Remove from list");
            Add("冻结 / 解冻选中行", "選択行を固定 / 解除", "Freeze / unfreeze selected");

            // ---------- 状态栏 ----------
            Add("未附加进程 —— 在上方下拉框选择目标进程即可附加（按需自动以管理员权限运行）。",
                "プロセス未接続 —— 上のリストから対象プロセスを選ぶと接続します（必要に応じて管理者権限で実行）。",
                "No process attached — pick a target process in the top drop-down to attach (runs as administrator when needed).");
            Add("已附加，输入数值后点击「首次扫描」。", "接続済み。数値を入力して「最初のスキャン」を押してください。", "Attached. Enter a value and click “First scan”.");
            Add("已附加：{0}   PID {1}   目标位数：{2} 位   模式：读写内存",
                "接続済み：{0}   PID {1}   ターゲット：{2} ビット   モード：メモリ読み書き",
                "Attached: {0}   PID {1}   Target: {2}-bit   Mode: read/write memory");
            Add("附加失败：无法打开 {0} (PID {1})，错误码 {2}",
                "接続失敗：{0} (PID {1}) を開けません、エラーコード {2}",
                "Attach failed: cannot open {0} (PID {1}), error code {2}");
            Add("无法附加到「{0}」(PID {1})。\r\n\r\n可能原因：\r\n· 目标进程以更高权限运行（本程序已请求管理员权限，仍失败则说明该进程受保护）\r\n· 目标进程已退出\r\n· 目标为受保护/反作弊进程\r\n\r\nWindows 错误码：{2}",
                "「{0}」(PID {1}) に接続できません。\r\n\r\n考えられる原因：\r\n· 対象がより高い権限で動作している（本ツールは管理者権限を要求済み。それでも失敗する場合は保護されたプロセスです）\r\n· 対象プロセスが終了した\r\n· 保護された／アンチチートのプロセス\r\n\r\nWindows エラーコード：{2}",
                "Cannot attach to “{0}” (PID {1}).\r\n\r\nPossible reasons:\r\n· The target runs with higher privileges (this tool already requests admin rights; if it still fails the process is protected)\r\n· The target has exited\r\n· The target is protected / anti-cheat\r\n\r\nWindows error code: {2}");
            Add("附加失败", "接続失敗", "Attach failed");
            Add("提示", "ヒント", "Notice");
            Add("正在扫描，请等扫描结束或点击「重置扫描」后再切换进程。",
                "スキャン中です。終了するか「リセット」を押してからプロセスを切り替えてください。",
                "Scanning — wait for it to finish or click “Reset” before switching process.");

            // ---------- 标签 ----------
            Add("金币", "金貨", "Gold");
            Add("血量", "HP", "HP");
            Add("攻击力", "攻撃力", "Attack");
            Add("其他", "その他", "Other");
            Add("重命名…", "名前を変更…", "Rename…");
            Add("删除此标签", "このタブを削除", "Delete this tab");
            Add("{0}（右键可重命名）", "{0}（右クリックで名前変更）", "{0} (right-click to rename)");
            Add("{0}（右键可重命名 / 删除）", "{0}（右クリックで名前変更 / 削除）", "{0} (right-click to rename / delete)");
            Add("标签最多 {0} 个，先把不用的自定义标签删掉再添加吧。",
                "タブは最大 {0} 個です。使わない追加タブを削除してから追加してください。",
                "Up to {0} tabs — delete unused custom tabs first.");
            Add("添加自定义标签", "カスタムタブを追加", "Add custom tab");
            Add("给新标签起个名字（例如：经验、蓝量、能量、金币2，最多 8 个字）：",
                "新しいタブの名前（例：経験値、MP、エネルギー、金貨2、最大 8 文字）：",
                "Name for the new tab (e.g. EXP, Mana, Energy, Gold2, max 8 chars):");
            Add("已经有叫「{0}」的标签了，换个名字吧。", "「{0}」というタブは既にあります。別の名前にしてください。", "A tab named “{0}” already exists — pick another name.");
            Add("已添加自定义标签「{0}」，它会独立保存自己的搜索结果。",
                "カスタムタブ「{0}」を追加しました。独自に検索結果を保存します。",
                "Custom tab “{0}” added; it keeps its own scan results.");
            Add("重命名标签", "タブ名を変更", "Rename tab");
            Add("标签名称（最多 8 个字）：", "タブ名（最大 8 文字）：", "Tab name (max 8 chars):");

            // ---------- 扫描过程 ----------
            Add("请先在上方选择目标进程并完成附加。", "先に上のリストから対象プロセスを選んで接続してください。", "Select and attach a target process at the top first.");
            Add("数值格式不正确，请检查输入（当前类型：{0}）。", "数値の形式が正しくありません（現在の型：{0}）。", "Invalid number format (current type: {0}).");
            Add("正在扫描…", "スキャン中…", "Scanning…");
            Add("请先附加目标进程。", "先に対象プロセスに接続してください。", "Attach a target process first.");
            Add("「{0}」还没有扫描结果，请先执行一次「首次扫描」。",
                "「{0}」にはまだ結果がありません。先に「最初のスキャン」を実行してください。",
                "“{0}” has no scan results yet — run “First scan” first.");
            Add("请输入当前的新数值（用于和内存里的值比较）。",
                "現在の新しい数値を入力してください（メモリ内の値と比較します）。",
                "Enter the current new value (compared with memory).");
            Add("正在筛选…", "絞り込み中…", "Filtering…");
            Add("已重置扫描结果，点「首次扫描」重新开始。", "スキャン結果をリセットしました。「最初のスキャン」から再開してください。", "Scan results cleared — click “First scan” to start over.");
            Add("正在扫描内存…  {0:0.0} / {1:0.0} MB", "メモリをスキャン中…  {0:0.0} / {1:0.0} MB", "Scanning memory…  {0:0.0} / {1:0.0} MB");
            Add("正在筛选地址…  {0:N0} / {1:N0}", "アドレスを絞り込み中…  {0:N0} / {1:N0}", "Filtering addresses…  {0:N0} / {1:N0}");
            Add("扫描出错：{0}", "スキャンエラー：{0}", "Scan error: {0}");
            Add("找到 {0:N0} 个地址（用时 {1:0.00} 秒）", "{0:N0} 件のアドレスが見つかりました（{1:0.00} 秒）", "Found {0:N0} addresses ({1:0.00} s)");
            Add("\n没有匹配的结果，可以重置后换一个数值或类型再试。", "\n一致する結果がありません。リセットして別の数値や型で試してください。", "\nNo match — reset and try another value or type.");
            Add("\n结果太多，列表只显示前 {0:N0} 条；请继续「再次扫描」缩小范围。", "\n結果が多すぎます。一覧は先頭 {0:N0} 件のみ表示。「再スキャン」で絞り込んでください。", "\nToo many results — showing the first {0:N0}; keep clicking “Scan again” to narrow down.");
            Add("\n结果数量达到上限已截断，请换更有特征的数值。", "\n結果が上限に達したため打ち切りました。より特徴的な数値に変えてください。", "\nResult limit reached and truncated — try a more distinctive value.");

            // ---------- 数据类型 ----------
            Add("字节 (1 字节)", "バイト (1 バイト)", "Byte (1 byte)");
            Add("2 字节整数", "2 バイト整数", "2-byte integer");
            Add("4 字节整数", "4 バイト整数", "4-byte integer");
            Add("8 字节整数", "8 バイト整数", "8-byte integer");
            Add("浮点数 (float)", "浮動小数 (float)", "Float (float)");
            Add("双精度 (double)", "倍精度 (double)", "Double (double)");
            Add("字节", "バイト", "byte");
            Add("2字节", "2バイト", "2-byte");
            Add("4字节", "4バイト", "4-byte");
            Add("8字节", "8バイト", "8-byte");

            // ---------- 地址表编辑 ----------
            Add("数值格式不正确（「{0}」的类型是 {1}），未修改。", "数値の形式が正しくありません（「{0}」の型は {1}）。変更していません。", "Invalid number (“{0}” is {1}) — not changed.");
            Add("已把「{0}」(@{1}) 改写为 {2}。", "「{0}」(@{1}) を {2} に書き換えました。", "Changed “{0}” (@{1}) to {2}.");
            Add("写入失败（目标进程可能已退出，或目标内存不可写）。", "書き込み失敗（対象プロセスが終了したか、メモリが書き込み不可です）。", "Write failed (target may have exited or memory is not writable).");

            // ---------- 拖入 / 启动 / 选择 ----------
            Add("请先附加目标进程（拖入游戏 exe / 文件夹，或在上方下拉框选择）。",
                "先に対象プロセスに接続してください（ゲーム exe / フォルダーをドロップ、または上のリストから選択）。",
                "Attach a target process first (drop a game exe / folder, or pick one above).");
            Add("请拖入游戏 exe 文件，或游戏所在的文件夹。", "ゲームの exe ファイル、またはゲームのあるフォルダーをドロップしてください。", "Drop the game's exe file or its folder.");
            Add("找不到这个路径：\r\n{0}", "このパスが見つかりません：\r\n{0}", "Path not found:\r\n{0}");
            Add("处理路径时出错：{0}", "パスの処理中にエラー：{0}", "Error handling path: {0}");
            Add("没有发现正在运行的进程：\r\n{0}\r\n\r\n现在启动它并自动附加吗？",
                "実行中のプロセスが見つかりません：\r\n{0}\r\n\r\n今起動して自動で接続しますか？",
                "No running process found:\r\n{0}\r\n\r\nStart it now and attach automatically?");
            Add("启动并附加", "起動して接続", "Start & attach");
            Add("启动失败：{0}", "起動失敗：{0}", "Failed to start: {0}");
            Add("已尝试启动，但 12 秒内没等到对应进程。\r\n请等游戏完全启动后在顶部下拉框里选择它。",
                "起動を試みましたが、12 秒以内にプロセスが現れませんでした。\r\nゲームが完全に起動してから上のリストで選択してください。",
                "Tried to start it, but the process did not appear within 12 s.\r\nWait until the game finishes loading and pick it in the top list.");
            Add("这个文件夹下没有发现正在运行的进程：\r\n{0}\r\n\r\n请先启动文件夹里的游戏再拖进来；也可以直接拖入游戏的 exe 文件，我可以帮你启动并附加。",
                "このフォルダー内に実行中のプロセスはありません：\r\n{0}\r\n\r\n先にフォルダー内のゲームを起動してからドロップしてください。ゲームの exe を直接ドロップすれば起動して接続もできます。",
                "No running process in this folder:\r\n{0}\r\n\r\nStart the game in it first, then drop the folder again — or drop the game exe and I will start and attach it for you.");
            Add("选择要附加的进程", "接続するプロセスを選択", "Choose a process to attach");
            Add("附加选中", "選択に接続", "Attach selected");
            Add("取消", "キャンセル", "Cancel");
            Add("确定", "OK", "OK");
            Add("名字不能为空，请输入 1～8 个字。", "名前は空にできません。1～8 文字で入力してください。", "Name cannot be empty — enter 1 to 8 characters.");

            // ---------- 变速组件报错（SpeedHack.cs） ----------
            Add("创建共享内存失败：{0}", "共有メモリの作成に失敗：{0}", "Failed to create shared memory: {0}");
            Add("目标进程是 32 位，当前变速组件只支持 64 位进程。", "対象プロセスは 32 ビットです。速度変更コンポーネントは 64 ビットのみ対応しています。", "The target is 32-bit; the speed component supports 64-bit only.");
            Add("找不到变速组件：{0}\r\n请确认 speedhack_x64.dll 和 MemEditor.exe 在同一个文件夹。",
                "速度変更コンポーネントが見つかりません：{0}\r\nspeedhack_x64.dll が MemEditor.exe と同じフォルダーにあるか確認してください。",
                "Speed component not found: {0}\r\nMake sure speedhack_x64.dll is in the same folder as MemEditor.exe.");
            Add("无法释放内置变速组件，请检查临时目录权限，或以管理员身份运行。",
                "内蔵の速度変更コンポーネントを展開できません。一時フォルダの権限を確認するか、管理者として実行してください。",
                "Could not extract the built-in speed component. Check temp folder permissions or run as administrator.");
            Add("当前进程句柄没有创建线程的权限。", "プロセスハンドルにスレッド作成の権限がありません。", "The process handle lacks permission to create threads.");
            Add("在目标进程中分配内存失败，错误码 {0}", "対象プロセス内のメモリ確保に失敗、エラーコード {0}", "Failed to allocate memory in target, error code {0}");
            Add("写入 DLL 路径失败，错误码 {0}", "DLL パスの書き込みに失敗、エラーコード {0}", "Failed to write DLL path, error code {0}");
            Add("无法定位 LoadLibraryW。", "LoadLibraryW を取得できません。", "Cannot locate LoadLibraryW.");
            Add("创建远程线程失败，错误码 {0}", "リモートスレッドの作成に失敗、エラーコード {0}", "Failed to create remote thread, error code {0}");
            Add("注入超时：目标进程没有响应。", "注入タイムアウト：対象プロセスが応答しません。", "Injection timed out: target not responding.");
            Add("注入失败：目标进程未能加载变速组件（可能位数不符或被安全软件拦截）。",
                "注入失敗：対象プロセスがコンポーネントを読み込めませんでした（ビット数不一致かセキュリティソフトに阻止された可能性）。",
                "Injection failed: target could not load the speed component (bitness mismatch or blocked by security software).");

            // ---------- 找存档窗口（SaveFinder.cs） ----------
            Add("找游戏存档", "ゲームのセーブ場所を探す", "Find game saves");
            Add("为《{0}》找存档", "「{0}」のセーブ場所を探す", "Find saves for “{0}”");
            Add("准备中…", "準備中…", "Preparing…");
            Add("存档最可能在这些文件夹（第一个最像）", "セーブがある可能性が高いフォルダー（先頭が最も有力）", "Most likely save folders (first one fits best)");
            Add("最近修改", "最近の更新", "Modified");
            Add("打开文件夹", "フォルダーを開く", "Open folder");
            Add("重新找一次", "もう一度探す", "Search again");
            Add("选择游戏程序", "ゲームを選択", "Choose game");
            Add("关闭", "閉じる", "Close");
            Add("这个游戏程序的名字太短或太普通，没法按名字自动找。\r\n小提示：先进游戏存一次档，再点「重新找一次」试试。",
                "このゲームの名前が短すぎるか一般的すぎるため、名前で自動検索できません。\r\nヒント：ゲーム内で一度セーブしてから「もう一度探す」を押してください。",
                "This game's name is too short or too generic to search by name.\r\nTip: save once in the game, then click “Search again”.");
            Add("正在找，请稍等几秒…", "検索中です。数秒お待ちください…", "Searching, please wait a few seconds…");
            Add("找到了！点下面蓝色的「打开文件夹」就能看到。", "見つかりました！下の青い「フォルダーを開く」を押してください。", "Found it! Click the blue “Open folder” button below.");
            Add("找到了 {0} 个可能的位置，第一个最可能是存档（已选中）。\r\n直接点下面蓝色的「打开文件夹」即可；不对的话再点列表里别的试试。",
                "{0} か所の候補が見つかりました。先頭がセーブの可能性が最も高いです（選択済み）。\r\n下の青い「フォルダーを開く」を押してください。違う場合は一覧の別の項目を選んでみてください。",
                "Found {0} possible locations; the first is most likely the save folder (already selected).\r\nClick the blue “Open folder” button below — if wrong, try another item in the list.");
            Add("没找到存档文件夹。\r\n小提示：先进游戏存一次档，再点「重新找一次」试试。",
                "セーブフォルダーが見つかりませんでした。\r\nヒント：ゲーム内で一度セーブしてから「もう一度探す」を押してください。",
                "No save folder found.\r\nTip: save once in the game, then click “Search again”.");
            Add("已在资源管理器里打开了这个文件夹。", "エクスプローラーでこのフォルダーを開きました。", "Opened this folder in Explorer.");
            Add("还没选定游戏：请点下面「选择游戏程序」，选游戏的 exe 文件，选完会自动开始找。",
                "ゲームが未選択です：下の「ゲームを選択」を押してゲームの exe を選ぶと自動で検索します。",
                "No game chosen yet: click “Choose game” below and pick the game's exe — the search starts automatically.");
            Add("选择游戏程序（.exe）", "ゲームの exe を選択", "Choose the game exe");
            Add("游戏程序 (*.exe)|*.exe", "ゲーム (*.exe)|*.exe", "Game program (*.exe)|*.exe");
            Add("可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*", "実行ファイル (*.exe)|*.exe|すべてのファイル (*.*)|*.*", "Programs (*.exe)|*.exe|All files (*.*)|*.*");

            // ---------- 设置窗口 / 迷你小条 ----------
            Add("语言", "言語", "Language");
            Add("进程列表", "プロセス一覧", "Process list");
            Add("悬浮小条", "ミニバー", "Mini bar");
            Add("隐藏明显不是游戏的程序（微信、QQ、N 卡、浏览器等）",
                "明らかにゲームではないプログラムを隠す（WeChat、QQ、NVIDIA、ブラウザーなど）",
                "Hide programs that are clearly not games (WeChat, QQ, NVIDIA, browsers…)");
            Add("关闭后进程列表会显示全部进程（仍会排除本程序自己）。",
                "オフにすると全プロセスが表示されます（本ツール自身は除く）。",
                "Turn off to list every process (this tool itself is still excluded).");
            Add("启用悬浮小条（把主窗口缩成小条浮在游戏上，可改速度、查数值、置顶）",
                "ミニバーを有効にする（ゲームの上に浮く小さなバー。速度変更・数値検索・最前面）",
                "Enable mini bar (small bar over the game: speed, scan, pin)");
            Add("勾选后主窗口会缩成一条小工具条，浮在游戏上面；里面的「展开」按钮可以随时恢复主窗口。",
                "オンにするとメイン画面が小さなバーに縮んでゲームの上に浮きます。「展開」ボタンでいつでも戻せます。",
                "When enabled, the main window shrinks to a small bar floating over the game; press “Expand” to restore it anytime.");
            Add("查数值", "数値検索", "Scan");
            Add("请先在主窗口选择并附加游戏", "先にメイン画面でゲームを選んで接続してください", "Pick and attach a game in the main window first");
            Add("展开", "展開", "Expand");
            Add("恢复", "通常", "1x");
            Add("简体中文", "简体中文", "简体中文");
            Add("日本語", "日本語", "日本語");
            Add("English", "English", "English");

            // ---------- v6：增强扫描条件 ----------
            Add("至", "～", "to");
            Add("数值增加了", "数値が増えた", "Value increased");
            Add("数值减少了", "数値が減った", "Value decreased");
            Add("大于输入的值", "入力値より大きい", "Greater than entered");
            Add("小于输入的值", "入力値より小さい", "Less than entered");
            Add("在输入范围内", "入力範囲内", "Within entered range");
            Add("请输入要比较的数值（当前值或筛选条件）。", "比較する数値を入力してください（現在値または条件）。", "Enter the value to compare (current value or condition).");
            Add("「在输入范围内」需要两个数值：左边填最小值，右边填最大值。", "「入力範囲内」は数値が 2 つ必要です：左に最小値、右に最大値を入力してください。", "“Within entered range” needs two values: the minimum on the left and the maximum on the right.");
            Add("扫描出错：{0}", "スキャンエラー：{0}", "Scan error: {0}");
            Add("\n（已保留上一次的扫描结果）", "\n（前回のスキャン結果は保持されています）", "\n(Previous scan results were kept)");

            // ---------- v6：地址表批量 / 备注 / 撤销 / 导入导出 ----------
            Add("修改选中值…", "選択した値を変更…", "Edit selected values…");
            Add("冻结选中行", "選択行を固定", "Freeze selected");
            Add("解冻选中行", "選択行の固定を解除", "Unfreeze selected");
            Add("设置名称…", "名前を設定…", "Set name…");
            Add("设置备注…", "メモを設定…", "Set note…");
            Add("撤销上一次修改", "直前の変更を元に戻す", "Undo last change");
            Add("导出地址表…", "アドレス表をエクスポート…", "Export address list…");
            Add("导入地址表…", "アドレス表をインポート…", "Import address list…");
            Add("修改选中值", "選択した値を変更", "Edit selected values");
            Add("输入新的数值，将写入选中的 {0} 行：", "新しい数値を入力（選択中の {0} 行に書き込みます）：", "Enter the new value to write into {0} selected rows:");
            Add("请先在地址表里选中要修改的行（按住 Ctrl 或 Shift 可以多选）。", "アドレス表で変更したい行を選択してください（Ctrl / Shift で複数選択）。", "Select the rows to edit in the address list first (hold Ctrl or Shift to select several).");
            Add("批量修改完成：成功 {0} 行，失败 {1} 行（格式不对或内存不可写）。", "一括変更完了：成功 {0} 行、失敗 {1} 行（形式エラーまたは書き込み不可）。", "Batch edit done: {0} succeeded, {1} failed (bad format or memory not writable).");
            Add("请先在地址表里选中要操作的行（按住 Ctrl 或 Shift 可以多选）。", "アドレス表で操作したい行を選択してください（Ctrl / Shift で複数選択）。", "Select the rows to work on in the address list first (hold Ctrl or Shift).");
            Add("已冻结 {0} 行。", "{0} 行を固定しました。", "Frozen {0} rows.");
            Add("已解冻 {0} 行。", "{0} 行の固定を解除しました。", "Unfrozen {0} rows.");
            Add("设置名称", "名前を設定", "Set name");
            Add("给这条地址起个好认的名字（1～8 个字）：", "このアドレスに分かりやすい名前を付けてください（1～8 文字）：", "Give this address a short, easy name (1–8 characters):");
            Add("请只选中一行再设置名称。", "名前の設定は 1 行だけ選んでください。", "Select exactly one row to set a name.");
            Add("设置备注", "メモを設定", "Set note");
            Add("写点备注方便以后认出来（可留空，最多 80 个字）：", "後で分かるようにメモを書いてください（空欄可、最大 80 文字）：", "Add a note to recognize it later (optional, up to 80 characters):");
            Add("请只选中一行再设置备注。", "メモの設定は 1 行だけ選んでください。", "Select exactly one row to set a note.");
            Add("已清除备注。", "メモを消しました。", "Note cleared.");
            Add("已保存备注：{0}", "メモを保存しました：{0}", "Note saved: {0}");
            Add("没有可以撤销的修改。", "元に戻せる変更はありません。", "Nothing to undo.");
            Add("已撤销：@{0}（{1}）恢复为 {2}。", "元に戻しました：@{0}（{1}）→ {2}。", "Undone: @{0} ({1}) restored to {2}.");
            Add("撤销失败：目标内存不可写（游戏可能已退出）。", "元に戻せません：対象メモリに書き込めません（ゲームが終了した可能性）。", "Undo failed: target memory is not writable (the game may have exited).");
            Add("地址表是空的，没有可导出的内容。", "アドレス表が空のため、エクスポートする内容がありません。", "The address list is empty; nothing to export.");
            Add("导出地址表", "アドレス表をエクスポート", "Export address list");
            Add("地址表文件 (*.txt)|*.txt|所有文件 (*.*)|*.*", "アドレス表ファイル (*.txt)|*.txt|すべてのファイル (*.*)|*.*", "Address list file (*.txt)|*.txt|All files (*.*)|*.*");
            Add("已导出 {0} 条地址到：\r\n{1}", "{0} 件のアドレスをエクスポートしました：\r\n{1}", "Exported {0} addresses to:\r\n{1}");
            Add("导出失败：无法写入这个位置，请换一个文件夹再试。", "エクスポート失敗：この場所に書き込めません。別のフォルダーでお試しください。", "Export failed: cannot write here. Please pick another folder.");
            Add("请先附加游戏，再导入地址表（需要读取每条地址当前的值）。", "先にゲームへ接続してからアドレス表をインポートしてください（各アドレスの現在値を読み取ります）。", "Attach a game first, then import the address list (it needs to read each address).");
            Add("导入地址表", "アドレス表をインポート", "Import address list");
            Add("导入失败：{0}", "インポート失敗：{0}", "Import failed: {0}");
            Add("导入失败：这不是 MemEditor 导出的地址表文件。", "インポート失敗：MemEditor がエクスポートしたアドレス表ファイルではありません。", "Import failed: this is not an address list exported by MemEditor.");
            Add("其他", "その他", "Other");
            Add("已导入 {0} 条地址（跳过 {1} 条重复）。", "{0} 件のアドレスをインポートしました（重複 {1} 件はスキップ）。", "Imported {0} addresses (skipped {1} duplicates).");
            Add("已导入 {0} 条地址（跳过 {1} 条重复）；其中 {2} 条当前读不到，显示为 ?，重新扫描一次即可。", "{0} 件のアドレスをインポートしました（重複 {1} 件をスキップ）。うち {2} 件は現在読み取れないため「?」と表示されます。再スキャンすれば使えます。", "Imported {0} addresses (skipped {1} duplicates); {2} cannot be read right now and show as ?. Scan once again to refresh them.");

            // ---------- v6：扫描方案 / 最近游戏 / 退出保护 ----------
            Add("★ 最近：{0}", "★ 最近：{0}", "★ Recent: {0}");
            Add("找不到这个游戏文件（可能被移动或删除了）：\r\n{0}\r\n\r\n请重新点「选择游戏 exe…」或把新的 exe 拖进来。", "ゲームのファイルが見つかりません（移動または削除された可能性）：\r\n{0}\r\n\r\n「ゲーム exe を選択…」を押すか、新しい exe をドラッグしてください。", "Cannot find this game file (it may have been moved or deleted):\r\n{0}\r\n\r\nPlease pick the exe again or drag the new exe in.");
            Add("已恢复上次的方案：{0} 条地址。", "前回のプランを復元しました：アドレス {0} 件。", "Restored your last setup: {0} addresses.");
            Add("已恢复上次的方案：{0} 条地址可用，{1} 条旧地址可能已失效（显示为 ?，重新扫描一次即可）。", "前回のプランを復元しました：アドレス {0} 件が使用可能、{1} 件は古いアドレスで無効の可能性（「?」表示、再スキャンで更新）。", "Restored your last setup: {0} addresses work, {1} old addresses may be stale (shown as ?; scan again to refresh).");
            Add("游戏已退出", "ゲームが終了しました", "Game closed");
            Add("游戏「{0}」已退出：已自动停止变速和冻结，并保存了方案。重新打开后重新选择它即可恢复。", "ゲーム「{0}」が終了しました：速度変更と固定を自動停止し、プランを保存しました。再度開いて選び直せば復元されます。", "Game “{0}” has closed: speed change and freezes were stopped and your setup was saved. Reopen it and select it again to restore.");
            Add("检测到游戏「{0}」已经退出：\r\n\r\n· 已自动停止变速和数值冻结\r\n· 刚才的标签设置和地址表已经保存好\r\n\r\n重新打开游戏后，在顶部下拉框里选择它（或选「★ 最近」），就会自动恢复上次的方案。", "ゲーム「{0}」が終了したことを検知しました：\r\n\r\n· 速度変更と数値の固定を自動的に停止しました\r\n· タブ設定とアドレス表は保存済みです\r\n\r\nゲームを再度開いたら、上のドロップダウンで選ぶ（または「★ 最近」）と前回のプランが自動で復元されます。", "Game “{0}” has exited:\r\n\r\n· Speed change and value freezes were stopped automatically\r\n· Your tab settings and address list were saved\r\n\r\nAfter reopening the game, pick it in the top dropdown (or “★ Recent”) to restore your setup.");
        }

        /// <summary>v7 新界面专用词条</summary>
        private static void AddV7()
        {
            Add("全部", "すべて", "All");
            Add("首页", "ホーム", "Home");
            Add("关于", "情報", "About");
            Add("关于 MemEditor", "MemEditor について", "About MemEditor");
            Add("准备就绪", "準備完了", "Ready");
            Add("等待你的操作", "操作待ち", "Waiting for your input");
            Add("修改成功！", "変更成功！", "Changed!");
            Add("修改失败", "変更失敗", "Edit failed");
            Add("全部锁定", "すべて固定", "Freeze all");
            Add("查找结果", "検索結果", "Search results");
            Add("已回到查找结果。", "検索結果に戻りました。", "Back to search results.");
            Add("已把名称改为 {0}。", "名前を {0} に変更しました。", "Name changed to {0}.");
            Add("已清空名称。", "名前を空にしました。", "Name cleared.");
            Add("清空列表", "リストを空に", "Clear list");
            Add("已改数据", "変更済みデータ", "Edited data");
            Add("已改数据（双击可再次修改）", "変更済みデータ（ダブルクリックで再変更）", "Edited data (double-click to edit again)");
            Add("存档管理", "セーブ管理", "Save manager");
            Add("查找游戏存档", "セーブ場所を探す", "Find game saves");
            Add("游戏已连接", "ゲーム接続済み", "Game connected");
            Add("未连接游戏", "未接続", "Not connected");
            Add("请在上方选择游戏进程", "上の枠でゲームを選んでください", "Choose a game above");
            Add("让游戏修改更简单", "ゲーム改造をもっと簡単", "Game editing made simple");
            Add("再次扫描方式", "再検索の方法", "Next scan mode");
            Add("数据类型", "データ型", "Data type");
            Add("至", "～", "to");
            Add("全部锁定成功！", "すべて固定しました", "All frozen!");
            Add("所有地址都已冻结", "すべてのアドレスを固定しました", "All addresses frozen");
            Add("目标内存不可写或游戏已退出", "メモリに書き込めません（ゲーム終了の可能性）", "Memory not writable or game exited");
            Add("已连接游戏！", "ゲームに接続しました！", "Game connected!");
            Add("仅显示有窗口", "ウィンドウありのみ", "Windowed only");
            Add("加入地址表", "アドレス表へ追加", "Add to address list");
            Add("双击改值 · 点小锁冻结 · 勾选后会收进「已改数据」", "ダブルクリックで変更 · 鍵で固定 · チェックで「変更済みデータ」に入る", "Double-click to edit · click lock to freeze · tick to collect into Edited data");
            Add("用法：选好分类并填入数值，点「再次扫描」；回游戏让数值变化后填新值再点它。双击结果加入地址表。", "使い方：分類を選んで数値を入力し「再検索」を押す。ゲーム内で数値が変わったら新しい値を入れて再び押す。結果をダブルクリックでアドレス表へ。", "How to: pick a tab, type the value, click Scan. After the value changes in game, enter the new value and click again. Double-click a result to add it to the address list.");
            Add("「全部」= 汇总查看所有分类已找到的地址；要扫描请点选具体分类（金币 / 血量 / 攻击力 / 其他）。", "「すべて」= 各分類で見つけたアドレスの一覧です。検索するには分類（所持金 / HP / 攻撃力 / その他）を選んでください。", "All = shows addresses found in every tab. To scan, pick a tab (Gold / HP / Attack / Other) first.");
            Add("「全部」只能查看，请先点选具体分类（金币 / 血量 / 攻击力 / 其他）再扫描。", "「すべて」は閲覧専用です。先に分類（所持金 / HP / 攻撃力 / その他）を選んでから検索してください。", "All is view-only. Pick a tab (Gold / HP / Attack / Other) before scanning.");
            Add("勾选或修改过的地址会自动收进这里；双击一行即可再次修改数值。", "チェックした／変更したアドレスはここに自動で入ります。行をダブルクリックで再変更できます。", "Ticked or edited addresses are collected here automatically. Double-click a row to edit again.");
            Add("修改数值…", "数値を変更…", "Edit value…");
            Add("修改数值", "数値を変更", "Edit value");
            Add("从列表移除", "リストから削除", "Remove from list");
            Add("关闭", "閉じる", "Close");
            Add("输入「{0}」的新数值（{1}）：", "「{0}」の新しい数値（{1}）を入力：", "Enter the new value for “{0}” ({1}):");
            Add("「{0}」已改为 {1}", "「{0}」を {1} に変更しました", "“{0}” changed to {1}");
            Add("已批量修改 {0} 条数据", "{0} 件をまとめて変更しました", "Changed {0} addresses in batch");
            Add("当前速度：", "現在の速度：", "Speed:");
            Add("地址表是空的，先把找到的地址加入地址表。", "アドレス表が空です。見つけたアドレスを追加してください。", "Address list is empty. Add found addresses first.");
            Add("地址表已经是空的了。", "アドレス表はすでに空です。", "The address list is already empty.");
            Add("地址表已清空。", "アドレス表を空にしました。", "Address list cleared.");
            Add("确定要清空地址表的全部内容吗？\r\n\r\n（已经收进「已改数据」的地址仍会保留，之后还能继续修改）", "アドレス表をすべて空にしますか？\r\n\r\n（「変更済みデータ」に入ったアドレスは残り、後で再変更できます）", "Clear the whole address list?\r\n\r\n(Addresses collected in Edited data will be kept for later edits)");
            Add("已连接游戏！", "ゲームに接続しました！", "Game connected!");
            Add("仅显示有窗口", "ウィンドウありのみ", "Windowed only");
            Add("加入地址表", "アドレス表へ追加", "Add to address list");
            Add("选择游戏进程", "ゲームを選択", "Pick a game");
            Add("点击选择游戏", "クリックしてゲームを選択", "Click to pick a game");
            Add("选择要修改的游戏（刷新列表或选择 exe）", "変更するゲームを選択（更新または exe 選択）", "Choose a game to edit (Refresh or pick exe)");
            Add("请输入要查找的数值（如：123456）", "検索する数値を入力（例：123456）", "Enter the value to find (e.g. 123456)");
            Add("收起", "閉じる", "Hide");
            Add("首次扫描", "最初のスキャン", "First scan");
            Add("再次扫描", "再スキャン", "Scan again");
            Add("未附加进程 —— 点击横幅右侧的「未连接游戏」选择要修改的游戏（也可把游戏拖进窗口）。", "未接続 —— バナー右側の「未接続」をクリックしてゲームを選択（ドラッグでも可）。", "Not attached — click “Not connected” at the right of the banner to pick a game (or drag it in).");
        }

        private static void AddV8()
        {
            // ---------- v8.1：关于页 / 更新检查 ----------
            Add("简单的游戏内存修改小工具", "かんたんなゲームメモリ改造ツール", "A simple game memory editor");
            Add("GitHub 仓库", "GitHub リポジトリ", "GitHub repository");
            Add("更新日志", "更新履歴", "Changelog");
            Add("查看 Releases 发布页", "Releases リリースページを見る", "View Releases page");
            Add("问题反馈", "問題報告", "Feedback");
            Add("在 GitHub 提交 Issue", "GitHub で Issue を作成", "Open an Issue on GitHub");
            Add("★ 去 GitHub 点个 Star", "★ GitHub で Star を付ける", "★ Star on GitHub");
            Add("点「检查更新」查看是否有新版本。", "「更新を確認」を押して新しいバージョンがあるか確認します。", "Click “Check for updates” to see if a new version is available.");
            Add("无法打开浏览器，请手动访问 GitHub 仓库。", "ブラウザを開けません。GitHub リポジトリを手動で開いてください。", "Could not open the browser. Please visit the GitHub repository manually.");
            Add("免责声明", "免責事項", "Disclaimer");
            Add("本工具仅用于单机游戏 / 自己的程序的调试与学习，请勿用于网络游戏或绕过游戏规则。\r\n使用本软件产生的任何后果由使用者自行承担，作者不承担相关责任。",
                "本ツールはオフラインゲーム／自作プログラムのデバッグと学習専用です。オンラインゲームやゲームのルール回避には使用しないでください。\r\n本ソフトの使用によって生じるいかなる結果も利用者の責任であり、作者は責任を負いません。",
                "This tool is only for debugging and learning with single-player games or your own programs. Do not use it in online games or to bypass game rules.\r\nYou are responsible for any consequences of using this software; the author accepts no liability.");
            Add("检查更新", "更新を確認", "Check for updates");
            Add("正在检查更新…", "更新を確認しています…", "Checking for updates…");
            Add("检查更新失败，请检查网络后重试。", "更新の確認に失敗しました。ネットワークを確認して再試行してください。", "Update check failed. Check your network and try again.");
            Add("当前已是最新版本（v{0}）。", "最新バージョンです（v{0}）。", "You are up to date (v{0}).");
            Add("发现新版本 v{0}", "新しいバージョン v{0} があります", "New version v{0} available");
            Add("需要更新", "更新が必要です", "Update required");
            Add("发现新版本", "新しいバージョンがあります", "New version available");
            Add("当前版本 v{0} → 最新版本 v{1}", "現在のバージョン v{0} → 最新バージョン v{1}", "Current v{0} → Latest v{1}");
            Add("更新内容", "更新内容", "What's new");
            Add("本次更新没有填写更新说明，请前往发布页查看。", "この更新の説明はありません。リリースページで確認してください。", "No release notes were provided. Check the release page for details.");
            Add("当前版本已停止使用，请先更新到最新版本。", "このバージョンは使用できなくなりました。最新バージョンに更新してください。", "This version is no longer supported. Please update to the latest version first.");
            Add("更新不会自动下载，请前往发布页手动下载最新版本。", "更新は自動ではダウンロードされません。リリースページから最新バージョンを手動でダウンロードしてください。", "Updates are not downloaded automatically. Please download the latest version manually from the release page.");
            Add("打开发布页", "リリースページを開く", "Open release page");
            Add("暂不更新", "後で更新", "Not now");
            Add("退出", "終了", "Exit");
            // ---------- v8.2：分享软件按钮 / 二次元图标 ----------
            Add("分享软件", "ソフトを共有", "Share app");
            Add("链接已复制", "リンクをコピーしました", "Link copied");
            Add("复制失败，请手动复制链接。", "コピーに失敗しました。リンクを手動でコピーしてください。", "Copy failed. Please copy the link manually.");
            // ---------- v8.3：浅色 / 深色主题 ----------
            Add("主题", "テーマ", "Theme");
            Add("浅色", "ライト", "Light");
            Add("深色", "ダーク", "Dark");
            Add("确定后立即生效，并记住选择", "確定後すぐに反映され、選択を記憶します", "Applies after OK and is remembered");
            Add("是", "はい", "Yes");
            Add("否", "いいえ", "No");
            // ---------- 拖入文件夹识别主程序 / 通用 exe 名找存档兜底 ----------
            Add("选择要修改的游戏（刷新，或拖入 exe / 文件夹）", "変更するゲームを選択（更新、または exe / フォルダーをドロップ）", "Choose a game to edit (Refresh, or drop an exe / folder)");
            Add("选择要修改的游戏（刷新列表或选择 exe）", "変更するゲームを選択（更新または exe 選択）", "Choose a game to edit (Refresh or pick exe)");
            Add("请拖入游戏所在的文件夹，不要拖入整个磁盘。", "ゲームのフォルダーをドロップしてください（ドライブ全体は不可）。", "Drop the folder that contains the game, not a whole drive.");
            Add("这个文件夹里没有发现正在运行的进程，也没有找到可以启动的游戏程序：\r\n{0}\r\n\r\n请先启动游戏再拖文件夹，或者直接把游戏的 exe 文件拖进来。",
                "このフォルダーに実行中のプロセスも、起動できるゲームプログラムも見つかりませんでした：\r\n{0}\r\n\r\n先にゲームを起動してからフォルダーをドロップするか、ゲームの exe を直接ドロップしてください。",
                "No running process and no launchable game program were found in this folder:\r\n{0}\r\n\r\nStart the game first and drop the folder again, or drop the game's exe file directly.");
            Add("选择游戏主程序", "ゲームのメインプログラムを選択", "Choose the game's main program");
            Add("已自动识别到游戏主程序：\r\n{0}\r\n\r\n现在启动它并自动附加吗？", "ゲームのメインプログラムを自動で見つけました：\r\n{0}\r\n\r\n今すぐ起動して自動で接続しますか？", "Detected the game's main program:\r\n{0}\r\n\r\nLaunch it now and attach automatically?");
            Add("手动输入游戏名", "ゲーム名を手入力", "Type game name");
            Add("输入游戏名（例如 Hollow Knight），会按这个名字重新找存档。", "ゲーム名を入力してください（例：Hollow Knight）。その名前でセーブ場所を再検索します。", "Enter the game name (e.g. Hollow Knight); saves will be searched by this name.");
            Add("名字太普通，自动猜不到游戏名。\r\n请点下面「手动输入游戏名」，输入游戏名后再找。",
                "名前が一般的すぎてゲーム名を自動で判別できません。\r\n下の「ゲーム名を手入力」を押してゲーム名を入力してから検索してください。",
                "The name is too generic to guess the game name.\r\nClick “Type game name” below, enter the game name, and search again.");
            Add("正在按《{0}》查找，请稍等几秒…", "「{0}」で検索中です。数秒お待ちください…", "Searching for “{0}”, please wait a few seconds…");
            Add("还没选定游戏：点「选择游戏程序」选 exe，或点「手动输入游戏名」直接找。",
                "ゲームが未選択です：下の「ゲームを選択」で exe を選ぶか、「ゲーム名を手入力」で直接検索してください。",
                "No game chosen yet: click “Choose game” to pick an exe, or “Type game name” to search directly.");
            // ---------- 百度网盘 / GitHub 链接联网同步 ----------
            Add("百度网盘", "百度網盤", "Baidu Netdisk");
            Add("点击打开百度网盘（提取码：{0}）", "百度網盤を開く（抽出コード：{0}）", "Open Baidu Netdisk (code: {0})");
        }
    }
}