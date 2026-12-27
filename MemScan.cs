using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace MemEditor
{
    /// <summary>支持的数据类型</summary>
    public enum ValueKind
    {
        Byte = 0,
        Int16 = 1,
        Int32 = 2,
        Int64 = 3,
        Float = 4,
        Double = 5
    }

    /// <summary>再次扫描的匹配模式</summary>
    public enum NextScanMode
    {
        Equal = 0,       // 等于输入值
        Changed = 1,     // 和上一轮相比变了
        Unchanged = 2,   // 和上一轮相比没变
        Increased = 3,   // 和上一轮相比增加了
        Decreased = 4,   // 和上一轮相比减少了
        Greater = 5,     // 大于输入值
        Less = 6,        // 小于输入值
        Between = 7      // 在输入的两个值之间（含两端）
    }

    /// <summary>数值与字节之间的转换工具</summary>
    public static class ValueUtil
    {
        public static readonly ValueKind[] AllKinds = new ValueKind[]
        {
            ValueKind.Byte, ValueKind.Int16, ValueKind.Int32, ValueKind.Int64, ValueKind.Float, ValueKind.Double
        };

        public static int SizeOf(ValueKind k)
        {
            switch (k)
            {
                case ValueKind.Byte: return 1;
                case ValueKind.Int16: return 2;
                case ValueKind.Int32: return 4;
                case ValueKind.Int64: return 8;
                case ValueKind.Float: return 4;
                default: return 8;
            }
        }

        public static string DisplayName(ValueKind k)
        {
            switch (k)
            {
                case ValueKind.Byte: return "字节 (1 字节)";
                case ValueKind.Int16: return "2 字节整数";
                case ValueKind.Int32: return "4 字节整数";
                case ValueKind.Int64: return "8 字节整数";
                case ValueKind.Float: return "浮点数 (float)";
                default: return "双精度 (double)";
            }
        }

        /// <summary>把用户输入的文本解析成数值的原始位模式；支持 0x 开头的十六进制</summary>
        public static bool TryParse(ValueKind k, string text, out ulong bits)
        {
            bits = 0;
            if (text == null) return false;
            string s = text.Trim();
            if (s.Length == 0) return false;

            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                ulong hv;
                if (!ulong.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out hv)) return false;
                bits = hv;
                return true;
            }

            switch (k)
            {
                case ValueKind.Byte:
                    {
                        byte v;
                        if (!byte.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return false;
                        bits = v;
                        return true;
                    }
                case ValueKind.Int16:
                    {
                        short v;
                        if (!short.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return false;
                        bits = unchecked((ushort)v);
                        return true;
                    }
                case ValueKind.Int32:
                    {
                        int v;
                        if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return false;
                        bits = unchecked((uint)v);
                        return true;
                    }
                case ValueKind.Int64:
                    {
                        long v;
                        if (!long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return false;
                        bits = unchecked((ulong)v);
                        return true;
                    }
                case ValueKind.Float:
                    {
                        float v;
                        if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return false;
                        bits = BitConverter.ToUInt32(BitConverter.GetBytes(v), 0);
                        return true;
                    }
                default:
                    {
                        double v;
                        if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return false;
                        bits = unchecked((ulong)BitConverter.DoubleToInt64Bits(v));
                        return true;
                    }
            }
        }

        public static string BitsToString(ValueKind k, ulong bits)
        {
            switch (k)
            {
                case ValueKind.Byte: return ((byte)bits).ToString();
                case ValueKind.Int16: return ((short)(ushort)bits).ToString();
                case ValueKind.Int32: return ((int)(uint)bits).ToString();
                case ValueKind.Int64: return ((long)bits).ToString();
                case ValueKind.Float:
                    {
                        float f = BitConverter.ToSingle(BitConverter.GetBytes((uint)bits), 0);
                        return f.ToString("0.#####", CultureInfo.InvariantCulture);
                    }
                default:
                    {
                        double d = BitConverter.Int64BitsToDouble((long)bits);
                        return d.ToString("0.########", CultureInfo.InvariantCulture);
                    }
            }
        }

        /// <summary>
        /// 按数值大小比较两个位模式：返回 -1 / 0 / 1。
        /// 整数类型按有符号数比较（Byte 按无符号 0~255），float / double 按浮点值比较。
        /// </summary>
        public static int Compare(ValueKind k, ulong a, ulong b)
        {
            switch (k)
            {
                case ValueKind.Byte:
                    {
                        byte x = (byte)a, y = (byte)b;
                        return x < y ? -1 : (x > y ? 1 : 0);
                    }
                case ValueKind.Int16:
                    {
                        short x = (short)(ushort)a, y = (short)(ushort)b;
                        return x < y ? -1 : (x > y ? 1 : 0);
                    }
                case ValueKind.Int32:
                    {
                        int x = (int)(uint)a, y = (int)(uint)b;
                        return x < y ? -1 : (x > y ? 1 : 0);
                    }
                case ValueKind.Int64:
                    {
                        long x = (long)a, y = (long)b;
                        return x < y ? -1 : (x > y ? 1 : 0);
                    }
                case ValueKind.Float:
                    {
                        float x = BitConverter.ToSingle(BitConverter.GetBytes((uint)a), 0);
                        float y = BitConverter.ToSingle(BitConverter.GetBytes((uint)b), 0);
                        if (float.IsNaN(x) || float.IsNaN(y)) return 0;
                        return x < y ? -1 : (x > y ? 1 : 0);
                    }
                default:
                    {
                        double x = BitConverter.Int64BitsToDouble((long)a);
                        double y = BitConverter.Int64BitsToDouble((long)b);
                        if (double.IsNaN(x) || double.IsNaN(y)) return 0;
                        return x < y ? -1 : (x > y ? 1 : 0);
                    }
            }
        }

        /// <summary>把位模式写入缓冲区（小端）</summary>
        public static void WriteBits(ValueKind k, ulong bits, byte[] buffer, int offset)
        {
            switch (k)
            {
                case ValueKind.Byte:
                    buffer[offset] = (byte)bits;
                    break;
                case ValueKind.Int16:
                    {
                        ushort v = (ushort)bits;
                        buffer[offset] = (byte)v;
                        buffer[offset + 1] = (byte)(v >> 8);
                        break;
                    }
                case ValueKind.Int32:
                case ValueKind.Float:
                    {
                        uint v = (uint)bits;
                        buffer[offset] = (byte)v;
                        buffer[offset + 1] = (byte)(v >> 8);
                        buffer[offset + 2] = (byte)(v >> 16);
                        buffer[offset + 3] = (byte)(v >> 24);
                        break;
                    }
                default:
                    {
                        ulong v = bits;
                        for (int i = 0; i < 8; i++) buffer[offset + i] = (byte)(v >> (8 * i));
                        break;
                    }
            }
        }

        /// <summary>从缓冲区读出位模式（小端）</summary>
        public static ulong BitsFromBytes(ValueKind k, byte[] buffer, int offset)
        {
            switch (k)
            {
                case ValueKind.Byte:
                    return buffer[offset];
                case ValueKind.Int16:
                    return (ulong)(ushort)(buffer[offset] | (buffer[offset + 1] << 8));
                case ValueKind.Int32:
                case ValueKind.Float:
                    {
                        uint v = (uint)(buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16) | (buffer[offset + 3] << 24));
                        return v;
                    }
                default:
                    {
                        ulong v = 0;
                        for (int i = 0; i < 8; i++) v |= ((ulong)buffer[offset + i]) << (8 * i);
                        return v;
                    }
            }
        }

        public static byte[] BitsToBytes(ValueKind k, ulong bits)
        {
            byte[] b = new byte[SizeOf(k)];
            WriteBits(k, bits, b, 0);
            return b;
        }
    }

    /// <summary>目标进程的内存读写封装（Windows API）</summary>
    public sealed class ProcessMemory : IDisposable
    {
        private IntPtr _handle;
        private bool _canCreateThread;
        private readonly byte[] _io = new byte[8];

        public int Pid { get; private set; }
        public string ProcessName { get; private set; }
        public bool IsOpen { get { return _handle != IntPtr.Zero; } }
        public IntPtr Handle { get { return _handle; } }

        private const uint PROCESS_QUERY_INFORMATION = 0x0400;
        private const uint PROCESS_VM_OPERATION = 0x0008;
        private const uint PROCESS_VM_READ = 0x0010;
        private const uint PROCESS_VM_WRITE = 0x0020;
        private const uint PROCESS_CREATE_THREAD = 0x0002;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        [StructLayout(LayoutKind.Sequential)]
        internal struct MEMORY_BASIC_INFORMATION
        {
            public IntPtr BaseAddress;
            public IntPtr AllocationBase;
            public uint AllocationProtect;
            public UIntPtr RegionSize;
            public uint State;
            public uint Protect;
            public uint Type;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SYSTEM_INFO
        {
            public ushort wProcessorArchitecture;
            public ushort wReserved;
            public uint dwPageSize;
            public IntPtr lpMinimumApplicationAddress;
            public IntPtr lpMaximumApplicationAddress;
            public IntPtr dwActiveProcessorMask;
            public uint dwNumberOfProcessors;
            public uint dwProcessorType;
            public uint dwAllocationGranularity;
            public ushort wProcessorLevel;
            public ushort wProcessorRevision;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inheritHandle, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadProcessMemory(IntPtr handle, IntPtr baseAddress, byte[] buffer, IntPtr size, out IntPtr bytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteProcessMemory(IntPtr handle, IntPtr baseAddress, byte[] buffer, IntPtr size, out IntPtr bytesWritten);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern IntPtr VirtualQueryEx(IntPtr handle, IntPtr address, out MEMORY_BASIC_INFORMATION info, IntPtr length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool IsWow64Process(IntPtr handle, out bool wow64);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetExitCodeProcess(IntPtr handle, out uint exitCode);

        private const uint STILL_ACTIVE = 259;

        /// <summary>目标进程是否还活着（已退出 / 句柄失效返回 false）</summary>
        public bool IsAlive
        {
            get
            {
                if (_handle == IntPtr.Zero) return false;
                uint code;
                try
                {
                    if (!GetExitCodeProcess(_handle, out code)) return false;
                    return code == STILL_ACTIVE;
                }
                catch { return false; }
            }
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageNameW(IntPtr handle, uint flags, StringBuilder exeName, ref uint size);

        [DllImport("kernel32.dll")]
        internal static extern void GetSystemInfo(out SYSTEM_INFO info);

        public static int LastOpenError;

        public static ProcessMemory Open(int pid)
        {
            LastOpenError = 0;
            uint fullAccess = PROCESS_QUERY_INFORMATION | PROCESS_VM_OPERATION | PROCESS_VM_READ | PROCESS_VM_WRITE | PROCESS_CREATE_THREAD;
            IntPtr h = OpenProcess(fullAccess, false, pid);
            bool canThread = true;
            if (h == IntPtr.Zero)
            {
                // 去掉"创建线程"权限再试一次：读写内存和附加优先，变速之类需要注入的功能再单独提示
                h = OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_OPERATION | PROCESS_VM_READ | PROCESS_VM_WRITE, false, pid);
                canThread = false;
            }
            if (h == IntPtr.Zero)
            {
                LastOpenError = Marshal.GetLastWin32Error();
                return null;
            }
            ProcessMemory pm = new ProcessMemory();
            pm._handle = h;
            pm._canCreateThread = canThread;
            pm.Pid = pid;
            try { pm.ProcessName = Process.GetProcessById(pid).ProcessName; }
            catch { pm.ProcessName = "PID " + pid; }
            return pm;
        }

        public bool CanCreateThread { get { return _handle != IntPtr.Zero && _canCreateThread; } }

        /// <summary>取指定进程的完整 exe 路径；取不到（受保护/已退出/系统进程）返回 null</summary>
        public static string GetProcessPath(int pid)
        {
            if (pid <= 0) return null;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                uint size = (uint)sb.Capacity;
                if (QueryFullProcessImageNameW(h, 0, sb, ref size) && size > 0) return sb.ToString(0, (int)size);
                return null;
            }
            catch { return null; }
            finally { CloseHandle(h); }
        }

        public bool IsTarget64Bit
        {
            get
            {
                if (IntPtr.Size != 8) return false;
                bool wow;
                if (IsWow64Process(_handle, out wow)) return !wow;
                return true;
            }
        }

        /// <summary>读取任意字节数组，返回实际读到的字节数</summary>
        public bool ReadRaw(long address, byte[] buffer, int size, out int bytesRead)
        {
            IntPtr read;
            bool ok = ReadProcessMemory(_handle, new IntPtr(address), buffer, new IntPtr(size), out read);
            bytesRead = read.ToInt32();
            return ok;
        }

        public bool WriteRaw(long address, byte[] data)
        {
            IntPtr written;
            return WriteProcessMemory(_handle, new IntPtr(address), data, new IntPtr(data.Length), out written);
        }

        public bool ReadValue(long address, ValueKind kind, out ulong bits)
        {
            bits = 0;
            int size = ValueUtil.SizeOf(kind);
            int read;
            if (!ReadRaw(address, _io, size, out read) || read != size) return false;
            bits = ValueUtil.BitsFromBytes(kind, _io, 0);
            return true;
        }

        public bool WriteValue(long address, ValueKind kind, ulong bits)
        {
            byte[] data = ValueUtil.BitsToBytes(kind, bits);
            return WriteRaw(address, data);
        }

        public void Dispose()
        {
            if (_handle != IntPtr.Zero)
            {
                CloseHandle(_handle);
                _handle = IntPtr.Zero;
            }
        }
    }

    /// <summary>一次扫描的进度 / 取消标记（由扫描线程写，界面线程读）</summary>
    public sealed class ScanProgress
    {
        // 64 位进程里对齐的 long 读写是原子的，界面线程轮询读取即可
        public long BytesDone;
        public long BytesTotal;
        public volatile bool Cancel;
    }

    /// <summary>内存扫描核心：首次扫描 + 再次扫描</summary>
    public static class MemoryScanner
    {
        public class Region
        {
            public long Base;
            public long Size;
        }

        public const int MAX_RESULTS = 5000000;

        internal static bool IsWritableProtect(uint p)
        {
            if ((p & 0x100) != 0) return false; // PAGE_GUARD
            uint basic = p & 0xFF;
            return basic == 0x04 || basic == 0x08 || basic == 0x40 || basic == 0x80;
        }

        /// <summary>枚举目标进程中所有"已提交且可写"的内存区域</summary>
        public static List<Region> GetWritableRegions(ProcessMemory pm)
        {
            List<Region> list = new List<Region>();
            ProcessMemory.SYSTEM_INFO si;
            ProcessMemory.GetSystemInfo(out si);
            long min = si.lpMinimumApplicationAddress.ToInt64();
            long max = si.lpMaximumApplicationAddress.ToInt64();
            if (min < 0x10000) min = 0x10000;

            IntPtr mbiSize = new IntPtr(Marshal.SizeOf(typeof(ProcessMemory.MEMORY_BASIC_INFORMATION)));
            long addr = min;
            int guard = 0;
            while (addr < max && guard++ < 2000000)
            {
                ProcessMemory.MEMORY_BASIC_INFORMATION mbi;
                IntPtr r = ProcessMemory.VirtualQueryEx(pm.Handle, new IntPtr(addr), out mbi, mbiSize);
                if (r == IntPtr.Zero) break;
                long baseAddr = mbi.BaseAddress.ToInt64();
                long regionSize = (long)mbi.RegionSize.ToUInt64();
                if (regionSize <= 0) break;

                if (mbi.State == 0x1000 && IsWritableProtect(mbi.Protect))
                {
                    Region reg = new Region();
                    reg.Base = baseAddr;
                    reg.Size = regionSize;
                    list.Add(reg);
                }
                long next = baseAddr + regionSize;
                if (next <= addr) break;
                addr = next;
            }
            return list;
        }

        /// <summary>
        /// 首次扫描：在可写内存中查找与 pattern 完全一致的字节序列。
        /// alignment 为数值的对齐步长（1/2/4/8），与数值宽度一致。
        /// </summary>
        public static long[] FirstScan(ProcessMemory pm, byte[] pattern, int alignment, ScanProgress progress, out bool truncated)
        {
            truncated = false;
            if (alignment < 1) alignment = 1;

            List<Region> regions = GetWritableRegions(pm);
            long total = 0;
            for (int i = 0; i < regions.Count; i++) total += regions[i].Size;
            progress.BytesTotal = total;
            progress.BytesDone = 0;

            List<long> found = new List<long>();
            int plen = pattern.Length;
            const int CHUNK = 4 * 1024 * 1024;
            byte[] buf = new byte[CHUNK + 16];
            long done = 0;
            bool full = false;

            for (int ri = 0; ri < regions.Count && !full; ri++)
            {
                if (progress.Cancel) break;
                Region reg = regions[ri];
                long regionEnd = reg.Base + reg.Size;
                long pos = reg.Base;

                while (pos < regionEnd && !full)
                {
                    if (progress.Cancel) break;
                    long scanStart = pos;
                    long scanEnd = Math.Min(pos + CHUNK, regionEnd);
                    int toRead = (int)Math.Min((long)(CHUNK + plen - 1), regionEnd - pos);
                    int read;
                    if (!pm.ReadRaw(pos, buf, toRead, out read)) read = 0;

                    int limit = (int)(scanEnd - scanStart);
                    // 允许的最大起始偏移：既不能越过本块扫描区间，也不能超出实际读到的字节
                    int maxStart = Math.Min(limit - plen, read - plen);
                    // 绝对地址对齐
                    int start = (int)((alignment - (scanStart % alignment)) % alignment);

                    for (int i = start; i <= maxStart; i += alignment)
                    {
                        if (buf[i] != pattern[0]) continue;
                        bool ok = true;
                        for (int k = 1; k < plen; k++)
                        {
                            if (buf[i + k] != pattern[k]) { ok = false; break; }
                        }
                        if (ok)
                        {
                            found.Add(scanStart + i);
                            if (found.Count >= MAX_RESULTS) { truncated = true; full = true; break; }
                        }
                    }

                    done += scanEnd - scanStart;
                    if (done > total) done = total;
                    progress.BytesDone = done;
                    pos = scanEnd;
                }
            }

            progress.BytesDone = total;
            return found.ToArray();
        }

        /// <summary>
        /// 再次扫描：对上一轮留下的每个地址重新读取数值并筛选。
        /// Equal / Greater / Less 与输入值 targetBits 比较，Between 判断是否在 [targetBits, targetBits2] 之间；
        /// Changed / Unchanged / Increased / Decreased 与上一轮记录值比较。
        /// </summary>
        public static void NextScan(ProcessMemory pm, long[] addrs, ulong[] prevVals, ValueKind kind, NextScanMode mode, ulong targetBits, ulong targetBits2,
            ScanProgress progress, out long[] outAddrs, out ulong[] outVals)
        {
            int size = ValueUtil.SizeOf(kind);
            byte[] buf = new byte[8];
            List<long> na = new List<long>();
            List<ulong> nv = new List<ulong>();
            bool hasPrev = prevVals != null;
            if (addrs != null)
            {
                progress.BytesTotal = addrs.Length;
                progress.BytesDone = 0;
                int n = addrs.Length;
                for (int i = 0; i < n; i++)
                {
                    if (progress.Cancel) break;
                    int read;
                    if (pm.ReadRaw(addrs[i], buf, size, out read) && read == size)
                    {
                        ulong cur = ValueUtil.BitsFromBytes(kind, buf, 0);
                        ulong prev = (hasPrev && i < prevVals.Length) ? prevVals[i] : 0;
                        bool keep;
                        switch (mode)
                        {
                            case NextScanMode.Equal: keep = (cur == targetBits); break;
                            case NextScanMode.Changed: keep = (cur != prev); break;
                            case NextScanMode.Unchanged: keep = (cur == prev); break;
                            case NextScanMode.Increased: keep = ValueUtil.Compare(kind, cur, prev) > 0; break;
                            case NextScanMode.Decreased: keep = ValueUtil.Compare(kind, cur, prev) < 0; break;
                            case NextScanMode.Greater: keep = ValueUtil.Compare(kind, cur, targetBits) > 0; break;
                            case NextScanMode.Less: keep = ValueUtil.Compare(kind, cur, targetBits) < 0; break;
                            default:
                                {
                                    int c1 = ValueUtil.Compare(kind, cur, targetBits);
                                    int c2 = ValueUtil.Compare(kind, cur, targetBits2);
                                    keep = c1 >= 0 && c2 <= 0;
                                    break;
                                }
                        }

                        if (keep)
                        {
                            na.Add(addrs[i]);
                            nv.Add(cur);
                        }
                    }
                    if ((i & 0x3FF) == 0) progress.BytesDone = i;
                    if (na.Count >= MAX_RESULTS) break;
                }
            }
            progress.BytesDone = progress.BytesTotal;
            outAddrs = na.ToArray();
            outVals = nv.ToArray();
        }
    }
}