/*
 * speedhack.c —— MemEditor 的"游戏变速"组件（自研，无第三方代码）
 *
 * 原理：
 *   本 DLL 被 MemEditor 注入到目标进程后，遍历目标进程里"非系统目录"的模块（主程序 +
 *   游戏目录下的引擎 DLL 等），把它们导入表(IAT)里对下列计时 API 的引用替换成我们的函数：
 *       QueryPerformanceCounter / GetTickCount / GetTickCount64 / timeGetTime / Sleep
 *   我们的函数读取一块命名共享内存里的"倍率"（MemEditor 写入），把真实时间按倍率缩放后返回，
 *   从而让游戏觉得时间变快或变慢。倍率 = 1.0 时原样放行（相当于关闭变速）。
 *
 * 编译（zig cc，见项目里的 build_dll.ps1）：
 *   zig cc -target x86_64-windows-gnu -shared -O2 -o speedhack_x64.dll speedhack.c -lkernel32 -lwinmm
 */

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <tlhelp32.h>
#include <stdint.h>
#include <stdarg.h>
#include <stdio.h>
#include <string.h>
#include <wchar.h>

/* 调试日志（写到 %TEMP%\speedhack_log.txt，正常使用可忽略） */
static void shlog(const char* fmt, ...)
{
    WCHAR wpath[MAX_PATH];
    DWORD n = GetTempPathW(MAX_PATH - 24, wpath);
    HANDLE h;
    char buf[1024];
    int len;
    DWORD wr;
    va_list ap;
    if (n == 0 || n >= MAX_PATH - 24) return;
    wcscat(wpath, L"speedhack_log.txt");
    h = CreateFileW(wpath, FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
    if (h == INVALID_HANDLE_VALUE) return;
    va_start(ap, fmt);
    len = vsnprintf(buf, sizeof(buf), fmt, ap);
    va_end(ap);
    if (len > 0) {
        if (len > (int)sizeof(buf)) len = (int)sizeof(buf);
        SetFilePointer(h, 0, NULL, FILE_END);
        WriteFile(h, buf, (DWORD)len, &wr, NULL);
    }
    CloseHandle(h);
}

#define SHM_NAME     L"Local\\MemEditorSpeedHack"
#define SHM_SIZE     64
#define MIN_FACTOR   0.05
#define MAX_FACTOR   20.0

/* 与 MemEditor 约定的共享内存布局（8 字节对齐） */
typedef struct {
    LONG   magic;     /* 0x45455053 'SPEE' */
    LONG   reserved;
    double factor;    /* 偏移 8：倍率，1.0 = 正常 */
} SpeedShm;

static HINSTANCE  g_selfModule = NULL;
static SpeedShm*  g_shm = NULL;

static SRWLOCK    g_timeLock = SRWLOCK_INIT;
static double     g_factor = 1.0;

static LARGE_INTEGER g_qpcRealBase;
static double        g_qpcVirtBase = 0.0;

static ULONGLONG     g_msRealBase = 0;
static double        g_msVirtBase = 0.0;

typedef BOOL      (WINAPI *PFN_QPC)(LARGE_INTEGER*);
typedef ULONGLONG (WINAPI *PFN_GTC64)(void);
typedef DWORD     (WINAPI *PFN_GTC)(void);
typedef DWORD     (WINAPI *PFN_TGT)(void);
typedef VOID      (WINAPI *PFN_SLEEP)(DWORD);

static PFN_QPC   real_QPC = NULL;
static PFN_GTC64 real_GTC64 = NULL;
static PFN_GTC   real_GTC = NULL;
static PFN_TGT   real_TGT = NULL;
static PFN_SLEEP real_Sleep = NULL;

/* 前向声明 */
static BOOL      WINAPI Hook_QPC(LARGE_INTEGER* lp);
static ULONGLONG WINAPI Hook_GTC64(void);
static DWORD     WINAPI Hook_GTC(void);
static DWORD     WINAPI Hook_TGT(void);
static VOID      WINAPI Hook_Sleep(DWORD ms);

typedef struct {
    const char* name;
    void*       hook;
    int         ready;
} HookDef;

static HookDef g_hooks[5] = {
    { "QueryPerformanceCounter", (void*)Hook_QPC,   0 },
    { "GetTickCount64",          (void*)Hook_GTC64, 0 },
    { "GetTickCount",            (void*)Hook_GTC,   0 },
    { "timeGetTime",             (void*)Hook_TGT,   0 },
    { "Sleep",                   (void*)Hook_Sleep, 0 },
};

/* ------------------------------------------------------------------ */
/* 共享内存（倍率）                                                    */
/* ------------------------------------------------------------------ */

static void open_shm(void)
{
    if (g_shm) return;
    HANDLE h = OpenFileMappingW(FILE_MAP_READ | FILE_MAP_WRITE, FALSE, SHM_NAME);
    if (!h) h = OpenFileMappingW(FILE_MAP_READ | FILE_MAP_WRITE, FALSE, L"MemEditorSpeedHack");
    if (h) {
        g_shm = (SpeedShm*)MapViewOfFile(h, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0, SHM_SIZE);
        CloseHandle(h); /* 视图本身持有映射引用 */
    }
}

static double read_factor(void)
{
    double f;
    if (!g_shm) open_shm();
    if (!g_shm) return 1.0;
    f = g_shm->factor;                       /* 8 字节对齐读，x64 上原子 */
    if (!(f >= MIN_FACTOR && f <= MAX_FACTOR)) return 1.0; /* NaN / 越界保护 */
    return f;
}

/* ------------------------------------------------------------------ */
/* 时间缩放                                                            */
/* ------------------------------------------------------------------ */

/* 调用前必须持有 g_timeLock：倍率变化时把虚拟时间对齐到当前真实时间，避免跳变 */
static void rebase_locked(double new_factor)
{
    LARGE_INTEGER q;
    q.QuadPart = g_qpcRealBase.QuadPart;
    if (real_QPC) real_QPC(&q);
    g_qpcVirtBase += (double)(q.QuadPart - g_qpcRealBase.QuadPart) * g_factor;
    g_qpcRealBase = q;

    if (real_GTC64) {
        ULONGLONG m = real_GTC64();
        g_msVirtBase += (double)(m - g_msRealBase) * g_factor;
        g_msRealBase = m;
    }
    g_factor = new_factor;
}

/* 调用前必须持有 g_timeLock：同步共享内存里的倍率，返回当前生效的倍率 */
static double sync_factor_locked(void)
{
    double f = read_factor();
    if (f != g_factor) rebase_locked(f);
    return g_factor;
}

static BOOL WINAPI Hook_QPC(LARGE_INTEGER* lp)
{
    double f, v;
    static int logCount = 0;
    if (!real_QPC) return FALSE;
    if (!real_QPC(lp) || lp == NULL) return TRUE;

    AcquireSRWLockExclusive(&g_timeLock);
    f = sync_factor_locked();
    /* 始终用"虚拟基准 + 真实增量 × 倍率"计算：倍率切回 1.0 时也能保持时间连续、不跳变 */
    v = g_qpcVirtBase + (double)(lp->QuadPart - g_qpcRealBase.QuadPart) * f;
    lp->QuadPart = (LONGLONG)v;
    if (logCount < 3) {
        logCount++;
        shlog("[speedhack] Hook_QPC called factor=%.3f out=%lld\n", f, (long long)lp->QuadPart);
    }
    ReleaseSRWLockExclusive(&g_timeLock);
    return TRUE;
}

static ULONGLONG WINAPI Hook_GTC64(void)
{
    ULONGLONG now;
    double f, v;
    if (!real_GTC64) return 0;
    now = real_GTC64();

    AcquireSRWLockExclusive(&g_timeLock);
    f = sync_factor_locked();
    v = g_msVirtBase + (double)(now - g_msRealBase) * f;
    ReleaseSRWLockExclusive(&g_timeLock);
    if (v < 0.0) v = 0.0;
    return (ULONGLONG)v;
}

static DWORD WINAPI Hook_GTC(void)  { return (DWORD)Hook_GTC64(); }
static DWORD WINAPI Hook_TGT(void)  { return (DWORD)Hook_GTC64(); }

static VOID WINAPI Hook_Sleep(DWORD ms)
{
    if (!real_Sleep) return;
    if (ms != 0 && ms != INFINITE) {
        double f = read_factor();
        if (f != 1.0) {
            double s = (double)ms / f;
            if (s > 3600000.0) s = 3600000.0;
            ms = (DWORD)(s + 0.5);
        }
    }
    real_Sleep(ms);
}

/* ------------------------------------------------------------------ */
/* IAT 挂钩                                                            */
/* ------------------------------------------------------------------ */

static int is_under_windows_dir(const WCHAR* path)
{
    WCHAR winDir[MAX_PATH];
    UINT n = GetWindowsDirectoryW(winDir, MAX_PATH);
    if (n == 0 || n >= MAX_PATH || path == NULL) return 0;
    if (_wcsnicmp(path, winDir, n) != 0) return 0;
    return (path[n] == L'\\' || path[n] == 0);
}

/* 把模块导入表里命中的计时 API 指针换成我们的钩子 */
static void patch_module(HMODULE mod, const WCHAR* modPath)
{
    IMAGE_DOS_HEADER* dos;
    IMAGE_NT_HEADERS* nt;
    DWORD impRva;
    IMAGE_IMPORT_DESCRIPTOR* imp;
    int patched = 0;

    if (!mod || (HMODULE)g_selfModule == mod) return;
    if (is_under_windows_dir(modPath)) return;   /* 系统 DLL 不碰，避免影响系统自身计时 */

    dos = (IMAGE_DOS_HEADER*)mod;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) return;
    nt = (IMAGE_NT_HEADERS*)((BYTE*)mod + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE) return;

    impRva = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT].VirtualAddress;
    if (!impRva) return;

    imp = (IMAGE_IMPORT_DESCRIPTOR*)((BYTE*)mod + impRva);
    for (; imp->Name; imp++) {
        IMAGE_THUNK_DATA* iat;
        IMAGE_THUNK_DATA* oft;
        if (!imp->OriginalFirstThunk) continue;
        iat = (IMAGE_THUNK_DATA*)((BYTE*)mod + imp->FirstThunk);
        oft = (IMAGE_THUNK_DATA*)((BYTE*)mod + imp->OriginalFirstThunk);
        for (; oft->u1.AddressOfData; oft++, iat++) {
            IMAGE_IMPORT_BY_NAME* ibn;
            int i;
            if (IMAGE_SNAP_BY_ORDINAL(oft->u1.Ordinal)) continue;
            ibn = (IMAGE_IMPORT_BY_NAME*)((BYTE*)mod + (DWORD)oft->u1.AddressOfData);
            for (i = 0; i < 5; i++) {
                if (!g_hooks[i].ready) continue;
                if (strcmp((const char*)ibn->Name, g_hooks[i].name) != 0) continue;
                if ((void*)iat->u1.Function == g_hooks[i].hook) break; /* 已挂钩 */
                {
                    DWORD oldProt = 0;
                    if (VirtualProtect(&iat->u1.Function, sizeof(void*), PAGE_READWRITE, &oldProt)) {
                        void* oldPtr = (void*)iat->u1.Function;
                        iat->u1.Function = (ULONG_PTR)g_hooks[i].hook;
                        VirtualProtect(&iat->u1.Function, sizeof(void*), oldProt, &oldProt);
                        patched++;
                        shlog("[speedhack]   patch %s old=%p new=%p\n", g_hooks[i].name, oldPtr, g_hooks[i].hook);
                    }
                }
                break;
            }
        }
    }
    if (patched > 0) {
        shlog("[speedhack] module patched=%d path=%ls\n", patched, modPath ? modPath : L"?");
    }
}

static DWORD WINAPI patch_thread(LPVOID unused)
{
    HANDLE snap;
    HMODULE k32;
    HMODULE winmm;

    (void)unused;
    SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_LOWEST);

    k32 = GetModuleHandleW(L"kernel32.dll");
    winmm = LoadLibraryW(L"winmm.dll");

    real_QPC   = (PFN_QPC)GetProcAddress(k32, "QueryPerformanceCounter");
    real_GTC64 = (PFN_GTC64)GetProcAddress(k32, "GetTickCount64");
    real_GTC   = (PFN_GTC)GetProcAddress(k32, "GetTickCount");
    real_Sleep = (PFN_SLEEP)GetProcAddress(k32, "Sleep");
    real_TGT   = winmm ? (PFN_TGT)GetProcAddress(winmm, "timeGetTime") : NULL;

    g_hooks[0].ready = real_QPC != NULL;
    g_hooks[1].ready = real_GTC64 != NULL;
    g_hooks[2].ready = real_GTC != NULL;
    g_hooks[3].ready = real_TGT != NULL;
    g_hooks[4].ready = real_Sleep != NULL;

    shlog("[speedhack] pid=%lu reals qpc=%p gtc64=%p gtc=%p tgt=%p sleep=%p shm=%p\n",
          (unsigned long)GetCurrentProcessId(), (void*)real_QPC, (void*)real_GTC64, (void*)real_GTC, (void*)real_TGT, (void*)real_Sleep, (void*)g_shm);

    /* 初始化虚拟时间基准 */
    if (real_QPC) real_QPC(&g_qpcRealBase);
    else g_qpcRealBase.QuadPart = 0;
    g_qpcVirtBase = (double)g_qpcRealBase.QuadPart;

    if (real_GTC64) g_msRealBase = real_GTC64();
    g_msVirtBase = (double)g_msRealBase;
    g_factor = 1.0;

    snap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE, GetCurrentProcessId());
    if (snap == INVALID_HANDLE_VALUE) {
        shlog("[speedhack] snapshot failed err=%lu\n", (unsigned long)GetLastError());
    } else {
        MODULEENTRY32W me;
        int count = 0;
        me.dwSize = sizeof(me);
        if (Module32FirstW(snap, &me)) {
            do {
                patch_module((HMODULE)me.modBaseAddr, me.szExePath);
                count++;
            } while (Module32NextW(snap, &me));
        }
        shlog("[speedhack] modules scanned=%d\n", count);
        CloseHandle(snap);
    }

    /* 1 秒后复查主模块的导入表，看看补丁有没有被别的程序改回去 */
    {
        HMODULE mainMod = GetModuleHandleW(NULL);
        WCHAR mainPath[MAX_PATH];
        DWORD len = GetModuleFileNameW(mainMod, mainPath, MAX_PATH);
        if (len > 0) {
            Sleep(1000);
            patch_module(mainMod, mainPath);   /* 幂等：若被还原则会重新打上并记日志 */
        }
    }
    return 0;
}

BOOL WINAPI DllMain(HINSTANCE hinst, DWORD reason, LPVOID reserved)
{
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH) {
        g_selfModule = hinst;
        DisableThreadLibraryCalls(hinst);
        open_shm();
        shlog("[speedhack] attach self=%p shm=%p\n", (void*)hinst, (void*)g_shm);
        /* 挂钩放在独立线程里做：DllMain 里不碰模块枚举与 LoadLibrary */
        {
            HANDLE th = CreateThread(NULL, 0, patch_thread, NULL, 0, NULL);
            if (th) CloseHandle(th);
        }
    }
    return TRUE;
}