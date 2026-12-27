using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace MemEditor
{
    /// <summary>
    /// 游戏变速：把自研的 speedhack_x64.dll 注入目标进程，并通过命名共享内存写入倍率。
    /// 布局与 speedhack/speedhack.c 里的 SpeedShm 一致：magic(4) + reserved(4) + factor(8) @ 偏移 8。
    /// </summary>
    public static class SpeedHack
    {
        private const string ShmName = "MemEditorSpeedHack";
        private const int SHM_SIZE = 64;
        private const int FACTOR_OFFSET = 8;
        private const int MAGIC = 0x45455053; // 'SPEE'

        private const string EmbeddedDllResource = "MemEditor.speedhack_x64.dll";

        private static MemoryMappedFile _mmf;
        private static MemoryMappedViewAccessor _view;
        private static int _injectedPid = -1;
        private static string _embeddedDllPath;

        public static bool IsInjected { get { return _injectedPid != -1; } }
        public static int InjectedPid { get { return _injectedPid; } }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateRemoteThread(IntPtr hProcess, IntPtr lpThreadAttributes, IntPtr dwStackSize,
            IntPtr lpStartAddress, IntPtr lpParameter, uint dwCreationFlags, out uint lpThreadId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr VirtualAllocEx(IntPtr hProcess, IntPtr lpAddress, IntPtr dwSize, uint flAllocationType, uint flProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualFreeEx(IntPtr hProcess, IntPtr lpAddress, IntPtr dwSize, uint dwFreeType);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, IntPtr nSize, out IntPtr lpNumberOfBytesWritten);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetExitCodeThread(IntPtr hThread, out uint lpExitCode);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string lpModuleName);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Ansi)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        public static string DefaultDllPath()
        {
            // 优先使用打包进 exe 的变速组件，单文件分发即可使用；释放失败时再找同目录外部 DLL。
            string embedded = ExtractEmbeddedDll();
            if (!string.IsNullOrEmpty(embedded)) return embedded;

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string external = Path.Combine(baseDir, "speedhack_x64.dll");
            return File.Exists(external) ? external : null;
        }

        /// <summary>
        /// 从 exe 内嵌资源释放变速组件到临时目录（文件名带内容哈希，旧文件被占用也不会冲突）。
        /// 返回释放后的路径；失败返回 null。
        /// </summary>
        private static string ExtractEmbeddedDll()
        {
            if (_embeddedDllPath != null && File.Exists(_embeddedDllPath)) return _embeddedDllPath;
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream(EmbeddedDllResource))
                {
                    if (s == null) return null;
                    byte[] data;
                    using (MemoryStream ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        data = ms.ToArray();
                    }
                    if (data.Length == 0) return null;

                    uint hash = 2166136261u;
                    unchecked
                    {
                        for (int i = 0; i < data.Length; i++) { hash ^= data[i]; hash *= 16777619u; }
                    }
                    string dir = Path.Combine(Path.GetTempPath(), "MemEditor");
                    Directory.CreateDirectory(dir);
                    string target = Path.Combine(dir, "speedhack_x64_" + hash.ToString("X8") + ".dll");

                    bool ok = File.Exists(target) && new FileInfo(target).Length == data.Length;
                    if (!ok)
                    {
                        string tmp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        try
                        {
                            File.WriteAllBytes(tmp, data);
                            if (File.Exists(target))
                            {
                                try { File.Delete(target); } catch { }
                            }
                            try { File.Move(tmp, target); }
                            catch
                            {
                                if (!File.Exists(target)) throw;
                                try { File.Delete(tmp); } catch { }
                            }
                        }
                        catch
                        {
                            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                        }
                        ok = File.Exists(target) && new FileInfo(target).Length == data.Length;
                    }

                    if (!ok) return null;
                    _embeddedDllPath = target;
                    return target;
                }
            }
            catch { return null; }
        }

        private static string EnsureSharedMemory()
        {
            try
            {
                if (_mmf == null)
                {
                    _mmf = MemoryMappedFile.CreateOrOpen(ShmName, SHM_SIZE);
                    _view = _mmf.CreateViewAccessor(0, SHM_SIZE);
                    _view.Write(0, MAGIC);
                    _view.Write(FACTOR_OFFSET, 1.0);
                }
                return null;
            }
            catch (Exception ex)
            {
                return Lang.F("创建共享内存失败：{0}", ex.Message);
            }
        }

        /// <summary>写入当前倍率（1.0 表示正常速度）</summary>
        public static void SetFactor(double factor)
        {
            try
            {
                if (_view == null) EnsureSharedMemory();
                if (_view != null) _view.Write(FACTOR_OFFSET, factor);
            }
            catch { }
        }

        /// <summary>
        /// 对目标进程开启变速：若还没注入过则注入 DLL，然后把倍率写入共享内存。
        /// 返回 null 表示成功，否则返回错误描述。
        /// </summary>
        public static string Apply(ProcessMemory pm, string dllPath, double factor)
        {
            if (pm == null) return Lang.T("请先附加目标进程。");

            string err = EnsureSharedMemory();
            if (err != null) return err;

            if (_injectedPid != pm.Pid)
            {
                if (!pm.IsTarget64Bit) return Lang.T("目标进程是 32 位，当前变速组件只支持 64 位进程。");
                if (string.IsNullOrEmpty(dllPath)) return Lang.T("无法释放内置变速组件，请检查临时目录权限，或以管理员身份运行。");
                if (!File.Exists(dllPath)) return Lang.F("找不到变速组件：{0}\r\n请确认 speedhack_x64.dll 和 MemEditor.exe 在同一个文件夹。", dllPath);
                if (!pm.CanCreateThread) return Lang.T("当前进程句柄没有创建线程的权限。");

                SetFactor(1.0); // 先在正常速度待命

                byte[] pathBytes = Encoding.Unicode.GetBytes(dllPath + "\0");
                IntPtr remoteMem = VirtualAllocEx(pm.Handle, IntPtr.Zero, new IntPtr(pathBytes.Length), 0x3000, 0x04);
                if (remoteMem == IntPtr.Zero) return Lang.F("在目标进程中分配内存失败，错误码 {0}", Marshal.GetLastWin32Error());

                try
                {
                    IntPtr written;
                    if (!WriteProcessMemory(pm.Handle, remoteMem, pathBytes, new IntPtr(pathBytes.Length), out written))
                        return Lang.F("写入 DLL 路径失败，错误码 {0}", Marshal.GetLastWin32Error());

                    IntPtr loadLib = GetProcAddress(GetModuleHandleW("kernel32.dll"), "LoadLibraryW");
                    if (loadLib == IntPtr.Zero) return Lang.T("无法定位 LoadLibraryW。");

                    uint tid;
                    IntPtr hThread = CreateRemoteThread(pm.Handle, IntPtr.Zero, IntPtr.Zero, loadLib, remoteMem, 0, out tid);
                    if (hThread == IntPtr.Zero) return Lang.F("创建远程线程失败，错误码 {0}", Marshal.GetLastWin32Error());

                    uint wait = WaitForSingleObject(hThread, 5000);
                    uint exitCode = 259; // STILL_ACTIVE
                    GetExitCodeThread(hThread, out exitCode);
                    CloseHandle(hThread);

                    if (wait != 0) return Lang.T("注入超时：目标进程没有响应。");
                    if (exitCode == 0 || exitCode == 259) return Lang.T("注入失败：目标进程未能加载变速组件（可能位数不符或被安全软件拦截）。");
                }
                finally
                {
                    VirtualFreeEx(pm.Handle, remoteMem, IntPtr.Zero, 0x8000);
                }

                // 给 DLL 的挂钩线程一点时间把导入表替换完
                Thread.Sleep(350);
                _injectedPid = pm.Pid;
            }

            SetFactor(factor);
            return null;
        }

        /// <summary>恢复正常速度（DLL 仍留在目标进程里，但倍率回到 1.0 后完全放行）</summary>
        public static void Disable()
        {
            SetFactor(1.0);
        }

        /// <summary>切换/关闭目标进程时调用：先让旧目标恢复正常速度，再清掉注入记录</summary>
        public static void Detach()
        {
            SetFactor(1.0);
            _injectedPid = -1;
        }
    }
}