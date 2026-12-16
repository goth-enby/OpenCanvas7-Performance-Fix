// SPDX-License-Identifier: MIT
// Copyright (c) 2026 goth-enby
// OpenCanvas 7 Performance Companion — Refined Experimental Release Candidate (v0.2.0-rc2)
// Developer & Project Maintainer: goth-enby
// Official Repository: https://github.com/goth-enby/OpenCanvas7-Performance-Fix
// Support Development: https://ko-fi.com/goth_enby
//
// Unofficial community project, unaffiliated with PGN Inc. (portalgraphics) or the developers of openCanvas.
// Strictly non-invasive Windows desktop utility (.NET Framework 4.x WinForms + documented Win32 APIs only):
//   - Zero third-party or paid dependencies; non-administrator operation supported.
//   - Zero binary/memory/driver modification, zero DLL injection, zero runtime priority switching
//     (SetPriorityClass is intentionally absent from this binary), zero affinity reduction,
//     zero input hooks (no SetWindowsHookEx / no stylus or WM_POINTER interception),
//     zero automatic termination of user artwork.
//   - Background non-blocking Win32 polling with strict overlap prevention targeting < 0.05% host CPU.
//   - Dynamic multi-topology processor & affinity verification (no hardcoded 16-LP / 0xFFFF assumptions).
//   - System sleep/resume wall-clock jump guard, High-Contrast theme compliance, WCAG-AA contrast,
//     explicit non-color status prefixes, and DPI-scaled scrollable layout (100%–200%).
//   - Configurable openCanvas installation path stored locally in %LOCALAPPDATA%\OpenCanvas7PerformanceCompanion\.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("OpenCanvas 7 Performance Companion")]
[assembly: AssemblyDescription("Unofficial read-only performance monitor and safe launch-profile companion for openCanvas 7.")]
[assembly: AssemblyCompany("goth-enby")]
[assembly: AssemblyProduct("OpenCanvas 7 Performance Companion")]
[assembly: AssemblyCopyright("Copyright (c) 2026 goth-enby. Unaffiliated with PGN Inc. (portalgraphics).")]
[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.2")]
[assembly: AssemblyInformationalVersion("0.2.0-rc2")]

namespace OC7CompanionRefined
{
    static class Win32
    {
        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        public const uint NORMAL_PRIORITY_CLASS = 0x00000020;
        public const uint BELOW_NORMAL_PRIORITY_CLASS = 0x00004000;
        public const uint TH32CS_SNAPPROCESS = 0x00000002;
        public const ushort ALL_PROCESSOR_GROUPS = 0xFFFF;
        public const int VK_LBUTTON = 0x01;
        public const uint SMTO_ABORTIFHUNG = 0x0002;
        public static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct STARTUPINFO
        {
            public int cb; public string lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESS_INFORMATION
        {
            public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESS_MEMORY_COUNTERS_EX
        {
            public uint cb;
            public uint PageFaultCount;
            public UIntPtr PeakWorkingSetSize;
            public UIntPtr WorkingSetSize;
            public UIntPtr QuotaPeakPagedPoolUsage;
            public UIntPtr QuotaPagedPoolUsage;
            public UIntPtr QuotaPeakNonPagedPoolUsage;
            public UIntPtr QuotaNonPagedPoolUsage;
            public UIntPtr PagefileUsage;
            public UIntPtr PeakPagefileUsage;
            public UIntPtr PrivateUsage;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct PROCESSENTRY32W
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        public delegate bool EnumProc(IntPtr h, IntPtr l);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool CreateProcessW(string app, string cmd, IntPtr pa, IntPtr ta, bool inh, uint flags, IntPtr env, string cwd, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
        [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr OpenProcess(uint access, bool inh, int pid);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetProcessTimes(IntPtr h, out long ct, out long et, out long kt, out long ut);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern uint GetPriorityClass(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetProcessAffinityMask(IntPtr h, out UIntPtr procMask, out UIntPtr sysMask);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetProcessHandleCount(IntPtr h, out uint count);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool QueryFullProcessImageNameW(IntPtr h, uint flags, StringBuilder sb, ref uint size);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool K32GetProcessMemoryInfo(IntPtr h, out PROCESS_MEMORY_COUNTERS_EX counters, uint cb);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint th32ProcessID);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool Process32FirstW(IntPtr snap, ref PROCESSENTRY32W pe);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool Process32NextW(IntPtr snap, ref PROCESSENTRY32W pe);
        [DllImport("kernel32.dll")] public static extern uint GetActiveProcessorCount(ushort groupNumber);
        [DllImport("kernel32.dll")] public static extern ushort GetActiveProcessorGroupCount();

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SendMessageTimeoutW(IntPtr h, uint msg, UIntPtr w, IntPtr l, uint flags, uint timeoutMs, out UIntPtr res);

        public static void EnableHighDpi()
        {
            try { if (SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2)) return; }
            catch { }
            try { SetProcessDPIAware(); } catch { }
        }

        public static bool CheckOsEnvironment(out string osNote)
        {
            osNote = "";
            try
            {
                if (!Environment.Is64BitOperatingSystem)
                {
                    osNote = "[WARNING] 32-bit Windows detected; this companion is validated for 64-bit Windows 10/11.";
                    return false;
                }
                Version v = Environment.OSVersion.Version;
                if (v.Major < 6 || (v.Major == 6 && v.Minor < 2))
                {
                    osNote = string.Format(CultureInfo.InvariantCulture,
                        "[WARNING] Legacy Windows version ({0}.{1}) detected; validated target is 64-bit Windows 10/11.",
                        v.Major, v.Minor);
                    return false;
                }
            }
            catch { }
            return true;
        }

        public static int QueryHostLogicalProcessors(out int groupCount)
        {
            groupCount = 1;
            try
            {
                groupCount = Math.Max(1, (int)GetActiveProcessorGroupCount());
                int all = (int)GetActiveProcessorCount(ALL_PROCESSOR_GROUPS);
                if (all > 0) return all;
            }
            catch { }
            return Math.Max(1, Environment.ProcessorCount);
        }

        public static int PopCount(ulong v)
        {
            int c = 0;
            while (v != 0) { v &= (v - 1); c++; }
            return c;
        }

        public static string FormatAffinityStatus(ulong procMask, ulong sysMask, int totalHostLps, int groupCount, out bool isFull)
        {
            int procLps = PopCount(procMask);
            int sysLps = PopCount(sysMask);
            isFull = (procMask != 0 && procMask == sysMask);
            int hexDigits = sysMask > 0xFFFFFFFFUL ? 16 : (sysMask > 0xFFFFUL ? 8 : 4);
            string fmt = "0x{0:X" + hexDigits + "}";
            string maskStr = string.Format(CultureInfo.InvariantCulture, fmt, procMask);
            if (groupCount > 1)
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "{0} ({1}/{2} LPs in group; {3} total host LPs across {4} groups — {5})",
                    maskStr, procLps, sysLps, totalHostLps, groupCount,
                    isFull ? "[OK] Full Group Affinity" : "[WARNING] REDUCED AFFINITY");
            }
            return string.Format(CultureInfo.InvariantCulture,
                "{0} ({1}/{2} LPs — {3})",
                maskStr, procLps, sysLps,
                isFull ? "[OK] Full System Affinity" : "[WARNING] REDUCED AFFINITY");
        }

        public struct ProcMatch
        {
            public int Pid;
            public int ThreadCount;
        }

        // Ultra-lightweight native process scan (zero managed Process[] allocations)
        public static List<ProcMatch> FindProcessesByExeName(string exeFileName)
        {
            var list = new List<ProcMatch>();
            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return list;
            try
            {
                var pe = new PROCESSENTRY32W();
                pe.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32W));
                if (Process32FirstW(snap, ref pe))
                {
                    do
                    {
                        if (string.Equals(pe.szExeFile, exeFileName, StringComparison.OrdinalIgnoreCase))
                        {
                            list.Add(new ProcMatch { Pid = (int)pe.th32ProcessID, ThreadCount = (int)pe.cntThreads });
                        }
                    } while (Process32NextW(snap, ref pe));
                }
            }
            finally { CloseHandle(snap); }
            return list;
        }

        public static IntPtr FindMainWindow(int pid, string preferredClass)
        {
            IntPtr preferred = IntPtr.Zero;
            IntPtr fallback = IntPtr.Zero;
            EnumWindows((h, l) =>
            {
                uint p; GetWindowThreadProcessId(h, out p);
                if (p == (uint)pid && IsWindowVisible(h))
                {
                    if (fallback == IntPtr.Zero) fallback = h;
                    if (!string.IsNullOrEmpty(preferredClass))
                    {
                        var sb = new StringBuilder(64);
                        GetClassNameW(h, sb, 64);
                        if (sb.ToString() == preferredClass) { preferred = h; return false; }
                    }
                }
                return true;
            }, IntPtr.Zero);
            return preferred != IntPtr.Zero ? preferred : fallback;
        }

        public static double PingWindowMs(IntPtr hwnd, uint timeoutMs)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return -2.0;
            Stopwatch sw = Stopwatch.StartNew();
            UIntPtr res;
            IntPtr ok = SendMessageTimeoutW(hwnd, 0x0000, UIntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, timeoutMs, out res);
            sw.Stop();
            return ok == IntPtr.Zero ? -1.0 : sw.Elapsed.TotalMilliseconds;
        }

        public static string QueryExePath(IntPtr hProc)
        {
            try
            {
                uint sz = 1024;
                var sb = new StringBuilder((int)sz);
                return QueryFullProcessImageNameW(hProc, 0, sb, ref sz) ? sb.ToString() : "";
            }
            catch { return ""; }
        }

        public static bool QueryMemoryMB(IntPtr hProc, out double wsMB, out double privMB)
        {
            wsMB = 0; privMB = 0;
            try
            {
                var mc = new PROCESS_MEMORY_COUNTERS_EX();
                mc.cb = (uint)Marshal.SizeOf(typeof(PROCESS_MEMORY_COUNTERS_EX));
                if (!K32GetProcessMemoryInfo(hProc, out mc, mc.cb)) return false;
                wsMB = mc.WorkingSetSize.ToUInt64() / (1024.0 * 1024.0);
                privMB = mc.PrivateUsage.ToUInt64() / (1024.0 * 1024.0);
                return true;
            }
            catch { return false; }
        }

        public static uint QueryHandleCount(IntPtr hProc)
        {
            try
            {
                uint c;
                return GetProcessHandleCount(hProc, out c) ? c : 0u;
            }
            catch { return 0u; }
        }
    }

    public class CompanionSettings
    {
        public string OpenCanvasExePath;
        public string DiagnosticsDir;
        public int PollIntervalMs;

        public CompanionSettings()
        {
            OpenCanvasExePath = "";
            DiagnosticsDir = "";
            PollIntervalMs = 1000;
        }

        public static string DefaultConfigDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenCanvas7PerformanceCompanion"); }
        }

        public static string DefaultSettingsFile
        {
            get { return Path.Combine(DefaultConfigDir, "settings.json"); }
        }

        public static string AutoDetectOpenCanvasPath()
        {
            string[] candidates = new string[]
            {
                @"C:\Program Files\PGN\openCanvas7\oC7.exe",
                @"C:\Program Files (x86)\Steam\steamapps\common\openCanvas 7\oC7.exe",
                @"C:\Program Files\openCanvas7\oC7.exe"
            };
            foreach (string c in candidates)
                if (File.Exists(c)) return c;
            return candidates[0];
        }

        static string EscapeJson(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        static string ExtractJsonString(string json, string key)
        {
            string pat = "\"" + key + "\"";
            int idx = json.IndexOf(pat, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return "";
            int colon = json.IndexOf(':', idx + pat.Length);
            if (colon < 0) return "";
            int q1 = json.IndexOf('"', colon + 1);
            if (q1 < 0) return "";
            var sb = new StringBuilder();
            for (int i = q1 + 1; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '\\' && i + 1 < json.Length) { sb.Append(json[++i]); }
                else if (ch == '"') break;
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        public static CompanionSettings Load(string path)
        {
            var cfg = new CompanionSettings();
            cfg.OpenCanvasExePath = AutoDetectOpenCanvasPath();
            cfg.DiagnosticsDir = Path.Combine(DefaultConfigDir, "diagnostics");
            cfg.PollIntervalMs = 1000;
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    string raw = File.ReadAllText(path, Encoding.UTF8);
                    string p = ExtractJsonString(raw, "openCanvasExePath");
                    string d = ExtractJsonString(raw, "diagnosticsDir");
                    if (!string.IsNullOrEmpty(p)) cfg.OpenCanvasExePath = p;
                    if (!string.IsNullOrEmpty(d)) cfg.DiagnosticsDir = d;
                }
            }
            catch { }
            return cfg;
        }

        public void Save(string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string content = string.Format(CultureInfo.InvariantCulture,
                    "{{\n  \"openCanvasExePath\": \"{0}\",\n  \"diagnosticsDir\": \"{1}\",\n  \"pollIntervalMs\": {2}\n}}\n",
                    EscapeJson(OpenCanvasExePath), EscapeJson(DiagnosticsDir), PollIntervalMs);
                File.WriteAllText(path, content, Encoding.UTF8);
            }
            catch { }
        }
    }

    public class IdentityBinding
    {
        public int Pid;
        public long CreationFileTimeUtc;
        public string ExePath;
        public string Sha256;
        public bool HashMatchesKnownOc7025;
        public bool Valid;
        public bool AccessDenied;

        public IdentityBinding()
        {
            ExePath = "";
            Sha256 = "";
        }
    }

    public class TelemetrySnapshot
    {
        public long FileTimeUtc;
        public int HostLogicalProcessors;
        public int HostProcessorGroups;
        public int InstanceCount;
        public IdentityBinding Identity;
        public string PriorityName;
        public ulong AffinityMask;
        public ulong SystemAffinityMask;
        public bool AffinityFull;
        public bool AffinityAvailable;
        public string AffinityDisplay;
        public double CpuPctHost;
        public double ActiveCoreEquivalent;
        public double AbsCpuSec;
        public double WorkingSetMB;
        public double PrivateMB;
        public int TotalThreads;
        public bool IsFocused;
        public bool LButtonDown;
        public double UiPingMs;
        public string EstimatedState;
        public long QuietIdleMs;
        public double SelfCpuPct;
        public double SelfWsMB;
        public double SelfPrivMB;
        public uint SelfHandles;
        public double PollDurationMs;
        public int ObserverFaultCount;
        public int SleepResumeJumps;
        public long SkippedOverlapCount;
        public string LastObserverError;

        public TelemetrySnapshot()
        {
            Identity = new IdentityBinding();
            PriorityName = "—";
            AffinityDisplay = "—";
            AffinityAvailable = true;
            UiPingMs = -2.0;
            EstimatedState = "NOT_RUNNING";
            LastObserverError = "";
        }
    }

    // Ultra-lightweight, thread-safe, strictly read-only background observer (zero SetPriorityClass, zero input hooks!)
    public class LightweightReadOnlyObserver : IDisposable
    {
        public const string KNOWN_OC7025_SHA256 = "07BD946D53368C103090F1CF49C710E1DBCF2C228C3C629AE9AF113A45F14FFC";
        const long SLEEP_JUMP_THRESHOLD_TICKS = 300000000L; // 30 seconds in 100ns FileTime ticks
        readonly object syncRoot = new object();
        readonly Dictionary<string, string> shaCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly IntPtr selfHandle;
        readonly int hostLps;
        readonly int hostGroups;

        string targetExeFileName;
        string expectedExePath;
        IntPtr boundHandle = IntPtr.Zero;
        IntPtr cachedHwnd = IntPtr.Zero;
        IdentityBinding boundId = new IdentityBinding();

        long prevCpuTicks, prevWallTicks;
        long prevSelfCpuTicks, prevSelfWallTicks;
        long satHighMs, idleLowMs;
        bool sawActiveSat;
        long lastScanTickMs = -10000;
        long lastPingTickMs = -10000;
        int cachedInstanceCount;
        int cachedTotalThreads;
        double cachedPingMs = -2.0;

        public bool SimulateFault;
        public bool SimulateAccessDenied;
        public bool SimulateMissingTelemetry;
        public int SimulateSlowPollMs;
        public int FaultCount { get; private set; }
        public int SleepResumeJumps { get; private set; }
        public string LastError { get; private set; }

        public LightweightReadOnlyObserver(string oc7ExePath, string targetNameOverride)
        {
            selfHandle = Win32.GetCurrentProcess();
            hostLps = Win32.QueryHostLogicalProcessors(out hostGroups);
            LastError = "";
            UpdateTargetConfig(oc7ExePath, targetNameOverride);

            long ct, et, kt, ut;
            if (Win32.GetProcessTimes(selfHandle, out ct, out et, out kt, out ut))
                prevSelfCpuTicks = kt + ut;
            prevSelfWallTicks = DateTime.UtcNow.ToFileTimeUtc();
        }

        public int HostLogicalProcessors { get { return hostLps; } }
        public int HostProcessorGroups { get { return hostGroups; } }

        public void UpdateTargetConfig(string oc7ExePath, string targetNameOverride)
        {
            lock (syncRoot)
            {
                expectedExePath = string.IsNullOrEmpty(oc7ExePath) ? "" : oc7ExePath;
                if (!string.IsNullOrEmpty(targetNameOverride))
                {
                    targetExeFileName = targetNameOverride.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                        ? targetNameOverride : (targetNameOverride + ".exe");
                }
                else
                {
                    string fn = Path.GetFileName(expectedExePath);
                    targetExeFileName = string.IsNullOrEmpty(fn) ? "oC7.exe" : fn;
                }
                ReleaseTargetLocked();
                lastScanTickMs = -10000;
            }
        }

        string ComputeSha256Cached(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "";
            string cached;
            if (shaCache.TryGetValue(path, out cached)) return cached;
            try
            {
                using (var sha = SHA256.Create())
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    string h = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "");
                    shaCache[path] = h;
                    return h;
                }
            }
            catch { return ""; }
        }

        void ReleaseTargetLocked()
        {
            if (boundHandle != IntPtr.Zero) { Win32.CloseHandle(boundHandle); boundHandle = IntPtr.Zero; }
            cachedHwnd = IntPtr.Zero;
            boundId = new IdentityBinding();
            prevCpuTicks = 0; prevWallTicks = 0;
            satHighMs = 0; idleLowMs = 0; sawActiveSat = false;
            cachedTotalThreads = 0; cachedPingMs = -2.0;
        }

        bool VerifyBoundIdentityLocked(out string failReason)
        {
            failReason = "";
            if (boundHandle == IntPtr.Zero || !boundId.Valid) { failReason = "No bound target"; return false; }
            long ct, et, kt, ut;
            if (!Win32.GetProcessTimes(boundHandle, out ct, out et, out kt, out ut)) { failReason = "Target handle closed/exited"; return false; }
            if (et != 0) { failReason = "Target process exited"; return false; }
            if (ct != boundId.CreationFileTimeUtc) { failReason = "CreationTime mismatch (PID reuse detected)"; return false; }
            return true;
        }

        public TelemetrySnapshot Poll(bool forceFullRefresh, long skippedOverlaps)
        {
            Stopwatch pollSw = Stopwatch.StartNew();
            var snap = new TelemetrySnapshot
            {
                FileTimeUtc = DateTime.UtcNow.ToFileTimeUtc(),
                HostLogicalProcessors = hostLps,
                HostProcessorGroups = hostGroups,
                SkippedOverlapCount = skippedOverlaps
            };

            if (SimulateSlowPollMs > 0) Thread.Sleep(SimulateSlowPollMs);

            lock (syncRoot)
            {
                try
                {
                    // Lightweight companion self-overhead via native Win32 (zero Process.Refresh allocations!)
                    long sct, set, skt, sut;
                    if (Win32.GetProcessTimes(selfHandle, out sct, out set, out skt, out sut))
                    {
                        long sCpu = skt + sut;
                        long sWall = snap.FileTimeUtc - prevSelfWallTicks;
                        if (sWall <= 0 || sWall > SLEEP_JUMP_THRESHOLD_TICKS)
                        {
                            // System sleep/resume or clock jump: avoid bogus CPU spike
                            if (sWall > SLEEP_JUMP_THRESHOLD_TICKS) SleepResumeJumps++;
                            snap.SelfCpuPct = 0.0;
                        }
                        else
                        {
                            snap.SelfCpuPct = Math.Min(100.0, 100.0 * Math.Max(0L, sCpu - prevSelfCpuTicks) / (sWall * (double)hostLps));
                        }
                        prevSelfCpuTicks = sCpu;
                        prevSelfWallTicks = snap.FileTimeUtc;
                    }
                    double sws, spriv;
                    if (Win32.QueryMemoryMB(selfHandle, out sws, out spriv))
                    {
                        snap.SelfWsMB = sws;
                        snap.SelfPrivMB = spriv;
                    }
                    snap.SelfHandles = Win32.QueryHandleCount(selfHandle);

                    if (SimulateFault) throw new InvalidOperationException("Simulated observer fault (verification test)");

                    if (SimulateAccessDenied)
                    {
                        snap.InstanceCount = 1;
                        snap.Identity = new IdentityBinding { Pid = 99999, Valid = false, AccessDenied = true };
                        snap.EstimatedState = "ACCESS_DENIED_ELEVATED";
                        snap.ObserverFaultCount = FaultCount;
                        snap.SleepResumeJumps = SleepResumeJumps;
                        snap.LastObserverError = "Target process appears elevated (Administrator); companion is running non-admin.";
                        snap.PollDurationMs = pollSw.Elapsed.TotalMilliseconds;
                        return snap;
                    }

                    long nowTick = Environment.TickCount & 0x7FFFFFFF;
                    string why;
                    bool hadBound = (boundHandle != IntPtr.Zero);
                    bool boundAlive = (hadBound && VerifyBoundIdentityLocked(out why));
                    bool lostBound = (hadBound && !boundAlive);
                    // When bound, rescan every 5s for multi-instance check; when absent, rescan every 3s (keeps absent-target CPU < 0.05%)
                    int scanIntervalMs = boundAlive ? 5000 : 3000;
                    bool dueScan = forceFullRefresh || lostBound || ((nowTick - lastScanTickMs) >= scanIntervalMs) || (nowTick < lastScanTickMs);

                    if (dueScan)
                    {
                        lastScanTickMs = nowTick;
                        var matches = Win32.FindProcessesByExeName(targetExeFileName);
                        cachedInstanceCount = matches.Count;
                        if (matches.Count == 0)
                        {
                            ReleaseTargetLocked();
                            snap.InstanceCount = 0;
                            snap.EstimatedState = "NOT_RUNNING";
                            snap.ObserverFaultCount = FaultCount;
                            snap.SleepResumeJumps = SleepResumeJumps;
                            snap.LastObserverError = LastError;
                            snap.PollDurationMs = pollSw.Elapsed.TotalMilliseconds;
                            return snap;
                        }

                        Win32.ProcMatch chosen = matches[0];
                        for (int i = 0; i < matches.Count; i++)
                        {
                            if (matches[i].Pid == boundId.Pid) { chosen = matches[i]; break; }
                        }
                        cachedTotalThreads = chosen.ThreadCount;

                        if (!boundAlive || boundId.Pid != chosen.Pid)
                        {
                            ReleaseTargetLocked();
                            cachedTotalThreads = chosen.ThreadCount;
                            IntPtr h = Win32.OpenProcess(Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, chosen.Pid);
                            if (h == IntPtr.Zero)
                            {
                                int err = Marshal.GetLastWin32Error();
                                boundId = new IdentityBinding { Pid = chosen.Pid, Valid = false, AccessDenied = (err == 5) };
                                snap.InstanceCount = cachedInstanceCount;
                                snap.Identity = boundId;
                                snap.EstimatedState = (err == 5) ? "ACCESS_DENIED_ELEVATED" : "IDENTITY_UNVERIFIED";
                                snap.ObserverFaultCount = FaultCount;
                                snap.SleepResumeJumps = SleepResumeJumps;
                                snap.LastObserverError = (err == 5) ? "Target process may be running elevated (Administrator)." : ("OpenProcess error " + err);
                                snap.PollDurationMs = pollSw.Elapsed.TotalMilliseconds;
                                return snap;
                            }
                            long ct, et, kt, ut;
                            string imgPath = Win32.QueryExePath(h);
                            if (Win32.GetProcessTimes(h, out ct, out et, out kt, out ut) && et == 0)
                            {
                                string sha = ComputeSha256Cached(imgPath);
                                boundHandle = h;
                                boundId = new IdentityBinding
                                {
                                    Pid = chosen.Pid,
                                    CreationFileTimeUtc = ct,
                                    ExePath = imgPath,
                                    Sha256 = sha,
                                    HashMatchesKnownOc7025 = string.Equals(sha, KNOWN_OC7025_SHA256, StringComparison.OrdinalIgnoreCase),
                                    Valid = string.Equals(Path.GetFileName(imgPath), targetExeFileName, StringComparison.OrdinalIgnoreCase)
                                };
                                prevCpuTicks = kt + ut;
                                prevWallTicks = snap.FileTimeUtc;
                                lastPingTickMs = -10000;
                            }
                            else { Win32.CloseHandle(h); }
                        }
                    }

                    snap.InstanceCount = cachedInstanceCount;
                    snap.Identity = boundId;
                    if (cachedInstanceCount == 0)
                    {
                        snap.EstimatedState = "NOT_RUNNING";
                        snap.ObserverFaultCount = FaultCount;
                        snap.SleepResumeJumps = SleepResumeJumps;
                        snap.LastObserverError = LastError;
                        snap.PollDurationMs = pollSw.Elapsed.TotalMilliseconds;
                        return snap;
                    }
                    if (boundHandle == IntPtr.Zero || !boundId.Valid)
                    {
                        snap.EstimatedState = boundId.AccessDenied ? "ACCESS_DENIED_ELEVATED" : "IDENTITY_UNVERIFIED";
                        snap.ObserverFaultCount = FaultCount;
                        snap.SleepResumeJumps = SleepResumeJumps;
                        snap.LastObserverError = LastError;
                        snap.PollDurationMs = pollSw.Elapsed.TotalMilliseconds;
                        return snap;
                    }

                    long ct2, et2, kt2, ut2;
                    if (!Win32.GetProcessTimes(boundHandle, out ct2, out et2, out kt2, out ut2) || et2 != 0 || ct2 != boundId.CreationFileTimeUtc)
                    {
                        ReleaseTargetLocked();
                        snap.InstanceCount = 0;
                        snap.EstimatedState = "NOT_RUNNING";
                        snap.ObserverFaultCount = FaultCount;
                        snap.SleepResumeJumps = SleepResumeJumps;
                        snap.LastObserverError = LastError;
                        snap.PollDurationMs = pollSw.Elapsed.TotalMilliseconds;
                        return snap;
                    }

                    long wallDelta = snap.FileTimeUtc - prevWallTicks;
                    long cpuDelta = Math.Max(0L, (kt2 + ut2) - prevCpuTicks);
                    double dtMs;
                    if (wallDelta <= 0 || wallDelta > SLEEP_JUMP_THRESHOLD_TICKS)
                    {
                        // Guard against system sleep/resume or wall-clock rollback
                        if (wallDelta > SLEEP_JUMP_THRESHOLD_TICKS) SleepResumeJumps++;
                        satHighMs = 0;
                        idleLowMs = 0;
                        sawActiveSat = false;
                        dtMs = 0.0;
                        snap.ActiveCoreEquivalent = 0.0;
                        snap.CpuPctHost = 0.0;
                    }
                    else
                    {
                        dtMs = wallDelta / 10000.0;
                        snap.ActiveCoreEquivalent = cpuDelta / (double)wallDelta;
                        snap.CpuPctHost = Math.Min(100.0, 100.0 * snap.ActiveCoreEquivalent / hostLps);
                    }
                    snap.AbsCpuSec = (kt2 + ut2) / 1e7;
                    prevCpuTicks = kt2 + ut2;
                    prevWallTicks = snap.FileTimeUtc;

                    if (SimulateMissingTelemetry)
                    {
                        snap.PriorityName = "Unavailable";
                        snap.AffinityDisplay = "[INFO] Telemetry Restricted / Unavailable";
                        snap.AffinityFull = true;
                        snap.AffinityAvailable = false;
                    }
                    else
                    {
                        uint prio = Win32.GetPriorityClass(boundHandle);
                        snap.PriorityName = prio == Win32.NORMAL_PRIORITY_CLASS ? "Normal"
                                          : prio == Win32.BELOW_NORMAL_PRIORITY_CLASS ? "BelowNormal"
                                          : prio == 0x40 ? "Idle"
                                          : prio == 0x8000 ? "AboveNormal"
                                          : prio == 0x80 ? "High"
                                          : prio == 0x100 ? "Realtime"
                                          : prio == 0 ? "Unavailable"
                                          : ("0x" + prio.ToString("X"));

                        UIntPtr pm, sm;
                        if (Win32.GetProcessAffinityMask(boundHandle, out pm, out sm))
                        {
                            snap.AffinityMask = pm.ToUInt64();
                            snap.SystemAffinityMask = sm.ToUInt64();
                            bool full;
                            snap.AffinityDisplay = Win32.FormatAffinityStatus(snap.AffinityMask, snap.SystemAffinityMask, hostLps, hostGroups, out full);
                            snap.AffinityFull = full;
                            snap.AffinityAvailable = true;
                        }
                        else
                        {
                            snap.AffinityDisplay = "[INFO] Unavailable (multi-group or restricted)";
                            snap.AffinityFull = true;
                            snap.AffinityAvailable = false;
                        }

                        double tws, tpriv;
                        if (Win32.QueryMemoryMB(boundHandle, out tws, out tpriv))
                        {
                            snap.WorkingSetMB = tws;
                            snap.PrivateMB = tpriv;
                        }
                    }

                    IntPtr fg = Win32.GetForegroundWindow();
                    uint fgPid = 0;
                    if (fg != IntPtr.Zero) Win32.GetWindowThreadProcessId(fg, out fgPid);
                    snap.IsFocused = (fgPid == (uint)boundId.Pid);
                    // Strictly passive read-only button state query (zero hooks, zero stylus/WM_POINTER interception)
                    snap.LButtonDown = (Win32.GetAsyncKeyState(Win32.VK_LBUTTON) & 0x8000) != 0;

                    // Non-blocking UI responsiveness ping (background thread ONLY, cached HWND, 2s cadence)
                    bool duePing = forceFullRefresh || ((nowTick - lastPingTickMs) >= 2000) || (nowTick < lastPingTickMs) || (snap.CpuPctHost >= 40.0);
                    if (duePing)
                    {
                        lastPingTickMs = nowTick;
                        if (cachedHwnd == IntPtr.Zero || !Win32.IsWindow(cachedHwnd))
                        {
                            string prefClass = string.Equals(targetExeFileName, "oC7.exe", StringComparison.OrdinalIgnoreCase) ? "TMainForm" : "";
                            cachedHwnd = Win32.FindMainWindow(boundId.Pid, prefClass);
                        }
                        cachedPingMs = Win32.PingWindowMs(cachedHwnd, 400);
                    }

                    snap.TotalThreads = cachedTotalThreads;
                    snap.UiPingMs = cachedPingMs;

                    // Advisory workload state classifier (read-only informational telemetry)
                    if (snap.CpuPctHost >= 45.0) { satHighMs += (long)dtMs; idleLowMs = 0; }
                    else if (snap.CpuPctHost < 5.0 && !snap.LButtonDown) { idleLowMs += (long)dtMs; satHighMs = 0; }
                    else { satHighMs = 0; idleLowMs = 0; }
                    snap.QuietIdleMs = idleLowMs;

                    if (snap.UiPingMs == -1.0)
                    {
                        snap.EstimatedState = "UNRESPONSIVE_SUSPECTED";
                    }
                    else if (snap.LButtonDown && satHighMs >= 250)
                    {
                        snap.EstimatedState = "ACTIVE_SATURATED_DRAWING";
                        sawActiveSat = true;
                    }
                    else if (!snap.LButtonDown && snap.CpuPctHost >= 10.0 && (sawActiveSat || snap.CpuPctHost >= 25.0))
                    {
                        snap.EstimatedState = "POST_STROKE_PROCESSING";
                    }
                    else if (idleLowMs >= 1000 && !snap.LButtonDown && snap.ActiveCoreEquivalent < 0.25)
                    {
                        snap.EstimatedState = "QUIET_IDLE";
                        sawActiveSat = false;
                    }
                    else if (snap.LButtonDown)
                    {
                        snap.EstimatedState = "LIGHT_ACTIVE";
                    }
                    else
                    {
                        snap.EstimatedState = (snap.CpuPctHost >= 10.0) ? "POST_STROKE_PROCESSING" : "SETTLING_IDLE";
                    }
                }
                catch (Exception ex)
                {
                    FaultCount++;
                    LastError = ex.Message;
                    snap.EstimatedState = "OBSERVER_FAULT";
                }
                snap.ObserverFaultCount = FaultCount;
                snap.SleepResumeJumps = SleepResumeJumps;
                snap.LastObserverError = LastError;
            }
            pollSw.Stop();
            snap.PollDurationMs = pollSw.Elapsed.TotalMilliseconds;
            return snap;
        }

        // On-demand read-only forensic hang diagnostic export (NEVER terminates openCanvas!)
        public string ExportDiagnostics(string outDir)
        {
            if (string.IsNullOrWhiteSpace(outDir))
                throw new InvalidOperationException("Diagnostics output directory is not configured.");

            int pid;
            IdentityBinding idSnap;
            lock (syncRoot)
            {
                string fail;
                if (!VerifyBoundIdentityLocked(out fail))
                    throw new InvalidOperationException("Cannot export diagnostics: " + fail);
                pid = boundId.Pid;
                idSnap = boundId;
            }
            Directory.CreateDirectory(outDir);
            using (var proc = Process.GetProcessById(pid))
            {
                proc.Refresh();
                var t0 = new Dictionary<int, double>();
                foreach (ProcessThread t in proc.Threads) { try { t0[t.Id] = t.TotalProcessorTime.TotalMilliseconds; } catch { } }
                double c0 = proc.TotalProcessorTime.TotalMilliseconds;
                Thread.Sleep(500);
                proc.Refresh();
                if (proc.HasExited)
                    throw new InvalidOperationException("Target process exited during the 500 ms diagnostic capture.");

                // Re-verify process identity after sample to rule out mid-capture PID reuse
                lock (syncRoot)
                {
                    string failAfter;
                    if (!VerifyBoundIdentityLocked(out failAfter) || boundId.Pid != pid || boundId.CreationFileTimeUtc != idSnap.CreationFileTimeUtc)
                        throw new InvalidOperationException("Process identity changed during diagnostic capture: " + failAfter);
                }

                double c1 = proc.TotalProcessorTime.TotalMilliseconds;
                UIntPtr pm, sm;
                string affStr = "Unavailable";
                bool isFull = false;
                IntPtr hQ = Win32.OpenProcess(Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (hQ != IntPtr.Zero)
                {
                    if (Win32.GetProcessAffinityMask(hQ, out pm, out sm))
                        affStr = Win32.FormatAffinityStatus(pm.ToUInt64(), sm.ToUInt64(), hostLps, hostGroups, out isFull);
                    Win32.CloseHandle(hQ);
                }

                var sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"companionVersion\": \"0.2.0-rc2\",\n");
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"timestampUtc\": \"{0:o}\",\n", DateTime.UtcNow);
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"hostLogicalProcessors\": {0},\n", hostLps);
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"hostProcessorGroups\": {0},\n", hostGroups);
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"pid\": {0},\n", proc.Id);
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"creationFileTimeUtc\": {0},\n", idSnap.CreationFileTimeUtc);
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"exePath\": \"{0}\",\n", idSnap.ExePath.Replace("\\", "\\\\"));
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"sha256\": \"{0}\",\n", idSnap.Sha256);
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"priorityClass\": \"{0}\",\n", proc.PriorityClass);
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"affinityStatus\": \"{0}\",\n", affStr.Replace("\"", "'"));
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"affinityFull\": {0},\n", isFull ? "true" : "false");
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"responding\": {0},\n", proc.Responding ? "true" : "false");
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"cpuDelta500ms\": {0:F1},\n", c1 - c0);
                sb.AppendLine("  \"threads\": [");
                var rows = new List<string>();
                foreach (ProcessThread t in proc.Threads)
                {
                    try
                    {
                        double p0 = t0.ContainsKey(t.Id) ? t0[t.Id] : 0;
                        double dt = t.TotalProcessorTime.TotalMilliseconds - p0;
                        rows.Add(string.Format(CultureInfo.InvariantCulture,
                            "    {{\"tid\":{0},\"state\":\"{1}\",\"waitReason\":\"{2}\",\"basePrio\":{3},\"curPrio\":{4},\"cpuDelta500ms\":{5}}}",
                            t.Id, t.ThreadState, t.WaitReason, t.BasePriority, t.CurrentPriority, dt.ToString("F1", CultureInfo.InvariantCulture)));
                    }
                    catch { }
                }
                sb.AppendLine(string.Join(",\n", rows));
                sb.AppendLine("  ]\n}");
                string outPath = Path.Combine(outDir, string.Format("companion_diag_{0:yyyyMMdd_HHmmss}_pid{1}.json", DateTime.Now, proc.Id));
                File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
                return outPath;
            }
        }

        public void Dispose()
        {
            lock (syncRoot) { ReleaseTargetLocked(); }
        }
    }

    public class CompanionForm : Form
    {
        public const string REPO_URL = "https://github.com/goth-enby/OpenCanvas7-Performance-Fix";
        public const string KOFI_URL = "https://ko-fi.com/goth_enby";
        public const string VERSION_TAG = "0.2.0-rc2";

        readonly CompanionSettings settings;
        readonly string settingsPath;
        readonly string targetNameOverride;
        readonly string markerPath;
        readonly LightweightReadOnlyObserver observer;
        readonly System.Threading.Timer bgTimer;
        readonly StreamWriter csvLog;
        readonly object logLock = new object();
        readonly string stopFile;
        readonly string statsJsonPath;
        readonly string screenshotPath;
        readonly int autoCloseMs;
        readonly int initialTab;
        readonly bool simulateHighContrast;
        readonly int simulateDpiPercent;
        readonly Stopwatch runSw = Stopwatch.StartNew();

        int pollInFlight = 0;
        long skippedOverlaps = 0;
        long completedPolls = 0;
        double maxPollDurationMs = 0.0;
        double sumPollDurationMs = 0.0;
        volatile bool isClosing = false;
        bool priorCrashDetected;
        bool screenshotTaken;

        // WCAG-AA Standard Theme Palette (>= 4.5:1 contrast ratios)
        static readonly Color STD_BG_FORM     = Color.FromArgb(246, 248, 250);
        static readonly Color STD_BG_PAGE     = Color.FromArgb(248, 250, 252);
        static readonly Color STD_BG_SURFACE  = Color.White;
        static readonly Color STD_BG_BANNER   = Color.FromArgb(24, 52, 78);
        static readonly Color STD_FG_BANNER   = Color.White;
        static readonly Color STD_FG_PRIMARY  = Color.FromArgb(17, 24, 39);
        static readonly Color STD_FG_SUBTLE   = Color.FromArgb(51, 65, 85);
        static readonly Color STD_FG_OK       = Color.FromArgb(15, 81, 50);
        static readonly Color STD_FG_WARN     = Color.FromArgb(138, 69, 0);
        static readonly Color STD_FG_ERR      = Color.FromArgb(139, 0, 0);
        static readonly Color STD_BTN_MTASK   = Color.FromArgb(225, 240, 232);

        bool IsHighContrastActive { get { return simulateHighContrast || SystemInformation.HighContrast; } }

        TabControl tabs;
        TabPage pageMonitor, pageGuidance, pageAbout;
        TableLayoutPanel layMonitor, layAbout;
        FlowLayoutPanel pnlBtns;
        TextBox txtExePath, txtGuidance, txtActionMsg;
        Button btnBrowsePath, btnLaunchStd, btnLaunchMTask, btnExportDiag, btnRefresh, btnClose;
        Label lblStatusBanner, lblIdentity, lblPriorityAffinity, lblCpuWorkers, lblStatePing, lblSelfCost;
        Label lblQuickNote, lblAboutTitle, lblAboutCredits, lblRepoCap, lblKofiCap, lblAboutNotice;
        LinkLabel lnkRepo, lnkKofi;
        GroupBox grpPath, grpMon, grpLaunch, grpLinks, grpNotice;

        public CompanionForm(CompanionSettings cfg, string cfgPath, string targetName, bool simFault, bool simAccessDenied,
                             bool simMissingTelemetry, int simSlowMs, bool simHighContrast, int simDpiPct,
                             string logCsv, string stopF, string statsJson, string shotPath, int closeMs, int startTab)
        {
            settings = cfg;
            settingsPath = cfgPath;
            targetNameOverride = targetName;
            stopFile = stopF;
            statsJsonPath = statsJson;
            screenshotPath = shotPath;
            autoCloseMs = closeMs;
            initialTab = startTab;
            simulateHighContrast = simHighContrast;
            simulateDpiPercent = (simDpiPct >= 100 && simDpiPct <= 200) ? simDpiPct : 100;

            string markerDir = CompanionSettings.DefaultConfigDir;
            try { Directory.CreateDirectory(markerDir); } catch { markerDir = Path.GetTempPath(); }
            markerPath = Path.Combine(markerDir, "session.marker");
            priorCrashDetected = File.Exists(markerPath);
            try { File.WriteAllText(markerPath, string.Format("pid={0};startedUtc={1:o}", Process.GetCurrentProcess().Id, DateTime.UtcNow)); } catch { }

            if (!string.IsNullOrEmpty(logCsv))
            {
                string ld = Path.GetDirectoryName(Path.GetFullPath(logCsv));
                if (!string.IsNullOrEmpty(ld)) Directory.CreateDirectory(ld);
                csvLog = new StreamWriter(logCsv, false, Encoding.UTF8);
                csvLog.WriteLine("filetime_utc,elapsed_ms,host_lps,instances,pid,identity_ok,priority,affinity_full,cpu_pct_host,active_cores,abs_cpu_s,threads,ui_ping_ms,state,quiet_idle_ms,self_cpu_pct,self_ws_mb,self_priv_mb,self_handles,poll_ms,skipped_overlaps,faults,sleep_jumps");
            }

            observer = new LightweightReadOnlyObserver(settings.OpenCanvasExePath, targetNameOverride)
            {
                SimulateFault = simFault,
                SimulateAccessDenied = simAccessDenied,
                SimulateMissingTelemetry = simMissingTelemetry,
                SimulateSlowPollMs = simSlowMs
            };

            BuildAccessibleUi();
            ApplyThemeColors();
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            if (initialTab >= 0 && initialTab < tabs.TabCount) tabs.SelectedIndex = initialTab;

            // Start non-blocking background timer (strict overlap guard via Interlocked)
            int interval = Math.Max(250, settings.PollIntervalMs);
            bgTimer = new System.Threading.Timer(OnBackgroundTimerTick, false, 50, interval);
        }

        void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (isClosing || !IsHandleCreated) return;
            try { BeginInvoke((Action)ApplyThemeColors); } catch { }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // Clamp window dimensions to monitor work area so 150%/200% Windows scaling never pushes controls off-screen
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            int targetW = Math.Min(Width, Math.Max(640, wa.Width - 24));
            int targetH = Math.Min(Height, Math.Max(480, wa.Height - 24));
            if (Width > targetW || Height > targetH) Size = new Size(targetW, targetH);
            CenterToScreen();
            UpdateWrappingLabelWidths();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            UpdateWrappingLabelWidths();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateWrappingLabelWidths();
        }

        void UpdateWrappingLabelWidths()
        {
            if (tabs == null) return;
            int formAvail = Math.Max(320, ClientSize.Width - 28);
            if (lblStatusBanner != null) lblStatusBanner.MaximumSize = new Size(formAvail, 0);

            int scrollReserve = SystemInformation.VerticalScrollBarWidth + 28;
            int pageAvail = Math.Max(300, tabs.ClientSize.Width - scrollReserve);
            int innerAvail = Math.Max(260, pageAvail - 32);

            if (layMonitor != null) { layMonitor.MaximumSize = new Size(pageAvail, 0); layMonitor.Width = pageAvail; }
            if (layAbout != null)   { layAbout.MaximumSize = new Size(pageAvail, 0); layAbout.Width = pageAvail; }
            if (pnlBtns != null)    pnlBtns.MaximumSize = new Size(innerAvail, 0);

            if (lblQuickNote != null) lblQuickNote.MaximumSize = new Size(pageAvail - 12, 0);
            if (lblAboutNotice != null) lblAboutNotice.MaximumSize = new Size(innerAvail, 0);
            if (lblAboutTitle != null) lblAboutTitle.MaximumSize = new Size(pageAvail - 12, 0);
            if (lblAboutCredits != null) lblAboutCredits.MaximumSize = new Size(pageAvail - 12, 0);
            if (lblIdentity != null) lblIdentity.MaximumSize = new Size(innerAvail, 0);
            if (lblPriorityAffinity != null) lblPriorityAffinity.MaximumSize = new Size(innerAvail, 0);
            if (lblCpuWorkers != null) lblCpuWorkers.MaximumSize = new Size(innerAvail, 0);
            if (lblStatePing != null) lblStatePing.MaximumSize = new Size(innerAvail, 0);
            if (lblSelfCost != null) lblSelfCost.MaximumSize = new Size(innerAvail, 0);
            if (lnkRepo != null) lnkRepo.MaximumSize = new Size(Math.Max(200, innerAvail - 16), 0);
            if (lnkKofi != null) lnkKofi.MaximumSize = new Size(Math.Max(200, innerAvail - 16), 0);
        }

        float ScaleFont(float basePt)
        {
            return basePt * (simulateDpiPercent / 100.0f);
        }

        void BuildAccessibleUi()
        {
            float scale = simulateDpiPercent / 100.0f;
            Text = "OpenCanvas 7 Performance Companion (v" + VERSION_TAG + ")";
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Size = new Size((int)(960 * Math.Min(scale, 1.45f)), (int)(710 * Math.Min(scale, 1.35f)));
            MinimumSize = new Size(640, 460);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", ScaleFont(9.0f));
            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.F5) { TriggerBackgroundPoll(true); e.Handled = true; }
                else if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
            };

            string osNote;
            Win32.CheckOsEnvironment(out osNote);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), RowCount = 3, ColumnCount = 1 };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(root);

            lblStatusBanner = new Label
            {
                Text = string.Format(CultureInfo.InvariantCulture,
                    "EXPERIMENTAL RELEASE CANDIDATE (v{0}) — Read-Only Monitor & Safe Launch · Host: {1} LPs · Unofficial Community Utility",
                    VERSION_TAG, observer.HostLogicalProcessors),
                Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(10, 7, 10, 7),
                Font = new Font("Segoe UI", ScaleFont(9.2f), FontStyle.Bold), UseMnemonic = false,
                AccessibleName = "Application Status Banner"
            };
            root.Controls.Add(lblStatusBanner, 0, 0);

            tabs = new TabControl
            {
                Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 6), TabIndex = 0,
                AccessibleName = "Companion Sections"
            };
            pageMonitor = BuildMonitorTab();
            pageGuidance = BuildGuidanceTab();
            pageAbout = BuildAboutTab();
            tabs.TabPages.Add(pageMonitor);
            tabs.TabPages.Add(pageGuidance);
            tabs.TabPages.Add(pageAbout);
            root.Controls.Add(tabs, 0, 1);

            // Footer: keyboard-selectable ReadOnly status log + Close button
            var pnlFoot = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
            pnlFoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pnlFoot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            string initLog = priorCrashDetected
                ? "[WARNING] Previous companion session exited unexpectedly. Any running openCanvas priority was left completely untouched."
                : (!string.IsNullOrEmpty(osNote)
                    ? osNote
                    : "[OK] Ready (Read-Only, Non-Administrator). Runtime priority switching is permanently disabled for safety.");

            txtActionMsg = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, WordWrap = true,
                ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.FixedSingle,
                Height = Math.Max(52, (int)(Font.Height * 3.2)), TabIndex = 1, TabStop = true,
                Text = initLog,
                AccessibleName = "Action and Safety Status Log",
                AccessibleDescription = "Displays non-destructive launch results, diagnostic export paths, and safety notices."
            };
            btnClose = new Button
            {
                Text = "&Close (Esc)", AutoSize = true, Padding = new Padding(12, 6, 12, 6), Margin = new Padding(8, 8, 0, 0),
                TabIndex = 2, AccessibleName = "Close Companion",
                AccessibleDescription = "Closes the Performance Companion without modifying or terminating openCanvas."
            };
            btnClose.Click += (s, e) => Close();
            pnlFoot.Controls.Add(txtActionMsg, 0, 0);
            pnlFoot.Controls.Add(btnClose, 1, 0);
            root.Controls.Add(pnlFoot, 0, 2);
        }

        TabPage BuildMonitorTab()
        {
            var page = new TabPage("Monitor && Launch")
            {
                Padding = new Padding(10), AutoScroll = true,
                AccessibleName = "Monitor and Launch Tab"
            };
            layMonitor = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, RowCount = 4, ColumnCount = 1 };
            layMonitor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layMonitor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layMonitor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layMonitor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layMonitor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.Controls.Add(layMonitor);
            var lay = layMonitor;

            // Group 0: Configurable Install Path
            grpPath = new GroupBox
            {
                Text = "Configured openCanvas Installation Path", Dock = DockStyle.Fill, AutoSize = true,
                Padding = new Padding(8, 6, 8, 8), AccessibleName = "Configured openCanvas Installation Path"
            };
            var tblPath = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
            tblPath.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            tblPath.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            txtExePath = new TextBox
            {
                Dock = DockStyle.Fill, ReadOnly = true,
                Text = settings.OpenCanvasExePath, TabIndex = 0, TabStop = true,
                AccessibleName = "Configured openCanvas Executable Path",
                AccessibleDescription = "Read-only display of the configured path to oC7.exe."
            };
            btnBrowsePath = new Button
            {
                Text = "&Browse...", AutoSize = true, Padding = new Padding(10, 2, 10, 2), Margin = new Padding(6, 0, 0, 0),
                TabIndex = 1, AccessibleName = "Browse for openCanvas Executable",
                AccessibleDescription = "Select the location of oC7.exe on this computer."
            };
            btnBrowsePath.Click += (s, e) => BrowseForOpenCanvas();
            tblPath.Controls.Add(txtExePath, 0, 0);
            tblPath.Controls.Add(btnBrowsePath, 1, 0);
            grpPath.Controls.Add(tblPath);
            lay.Controls.Add(grpPath, 0, 0);

            // Group 1: Live Read-Only Telemetry
            grpMon = new GroupBox
            {
                Text = "Live Process Telemetry && Identity (Read-Only · Non-Blocking Background Polling)",
                Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(10, 6, 10, 8), Margin = new Padding(0, 8, 0, 4),
                AccessibleName = "Live Process Telemetry and Identity"
            };
            var tblMon = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1 };
            lblIdentity         = MakeInfoLabel("Process Identity", "[INFO] Scanning for openCanvas...");
            lblPriorityAffinity = MakeInfoLabel("Priority and Affinity", "Priority: — | Affinity: —");
            lblCpuWorkers       = MakeInfoLabel("CPU and Thread Activity", "CPU: — | Abs CPU: — | Threads: —");
            lblStatePing        = MakeInfoLabel("Advisory Workload State and UI Ping", "State: — | UI Ping: —");
            lblSelfCost         = MakeInfoLabel("Companion Self-Overhead", "Companion Overhead: measuring...");
            tblMon.Controls.AddRange(new Control[] { lblIdentity, lblPriorityAffinity, lblCpuWorkers, lblStatePing, lblSelfCost });
            grpMon.Controls.Add(tblMon);
            lay.Controls.Add(grpMon, 0, 1);

            // Group 2: Safe Launch Profiles & Diagnostics
            grpLaunch = new GroupBox
            {
                Text = "Safe Pre-Initialization Launch Profiles && Read-Only Hang Diagnostics",
                Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(10, 6, 10, 8), Margin = new Padding(0, 6, 0, 4),
                AccessibleName = "Safe Pre-Initialization Launch Profiles and Diagnostics"
            };
            pnlBtns = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            btnLaunchStd = new Button
            {
                Text = "Launch &Standard (Normal, Full Affinity)", AutoSize = true, Padding = new Padding(8, 5, 8, 5),
                TabIndex = 2, AccessibleName = "Launch Standard Profile",
                AccessibleDescription = "Launches openCanvas 7 at Normal priority with full system processor affinity."
            };
            btnLaunchStd.Click += (s, e) => LaunchProfile(false);
            btnLaunchMTask = new Button
            {
                Text = "Launch &Multitasking (Below Normal, Full Affinity)", AutoSize = true, Padding = new Padding(8, 5, 8, 5),
                TabIndex = 3, AccessibleName = "Launch Multitasking Profile",
                AccessibleDescription = "Launches openCanvas 7 at Below Normal priority before startup to protect foreground desktop apps."
            };
            btnLaunchMTask.Click += (s, e) => LaunchProfile(true);
            btnExportDiag = new Button
            {
                Text = "Export Hang &Diagnostics", AutoSize = true, Padding = new Padding(8, 5, 8, 5),
                TabIndex = 4, AccessibleName = "Export Hang Diagnostics",
                AccessibleDescription = "Saves a read-only thread diagnostic JSON file without modifying or closing openCanvas."
            };
            btnExportDiag.Click += (s, e) => ExportDiagClick();
            btnRefresh = new Button
            {
                Text = "&Refresh (F5)", AutoSize = true, Padding = new Padding(8, 5, 8, 5),
                TabIndex = 5, AccessibleName = "Refresh Telemetry Now",
                AccessibleDescription = "Triggers an immediate non-blocking background telemetry refresh."
            };
            btnRefresh.Click += (s, e) => TriggerBackgroundPoll(true);
            pnlBtns.Controls.AddRange(new Control[] { btnLaunchStd, btnLaunchMTask, btnExportDiag, btnRefresh });
            grpLaunch.Controls.Add(pnlBtns);
            lay.Controls.Add(grpLaunch, 0, 2);

            // Group 3: Quick Summary Notice
            lblQuickNote = new Label
            {
                Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(4, 8, 4, 4), UseMnemonic = false,
                Text = "[INFO] Safety Note: Priority profiles are applied ONLY at process launch (CreateProcessW). Runtime priority switching on a running " +
                       "openCanvas instance is permanently omitted because mid-stroke transitions can deadlock oC7.exe. See the 'Guidance & Limits' tab " +
                       "for verified brush Effect settings and trade-offs.",
                AccessibleName = "Quick Safety Note"
            };
            lay.Controls.Add(lblQuickNote, 0, 3);
            return page;
        }

        TabPage BuildGuidanceTab()
        {
            var page = new TabPage("Guidance && Limits")
            {
                Padding = new Padding(12), AccessibleName = "Guidance and Limits Tab"
            };
            txtGuidance = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", ScaleFont(9.5f)),
                TabIndex = 0, TabStop = true,
                AccessibleName = "Brush Guidance and Technical Limitations",
                AccessibleDescription = "Read-only scrollable summary of verified mitigations, rejected unsafe approaches, and safety guarantees.",
                Text =
                    "VERIFIED PRACTICAL MITIGATIONS (UNMODIFIED OPENCANVAS 7.0.25)\r\n" +
                    "================================================================\r\n\r\n" +
                    "1. Lower Brush Effect Setting (ONLY Verified Workload Reduction)\r\n" +
                    "   • Reducing Blur Effect (100 -> 50 -> 25 -> 10) genuinely cuts computational CPU work\r\n" +
                    "     (-13.8% to -33.7% Window CPU) and post-stroke backlog (-28.1% to -82.5% decay at 150 px).\r\n\r\n" +
                    "2. Multitasking Launch Profile (Below Normal, Full System Affinity)\r\n" +
                    "   • Protects concurrent foreground desktop applications (media, browsers, streaming tools,\r\n" +
                    "     screen readers) with ~79–81% lower foreground work p95 latency on the 16-LP reference host.\r\n" +
                    "   • Honest trade-off: Does NOT reduce total Blur CPU load and increases post-release Blur decay\r\n" +
                    "     by ~15–19% under heavy strokes. Under active Normal-priority background tasks (e.g., Defender\r\n" +
                    "     scans), openCanvas will yield CPU cleanly.\r\n\r\n" +
                    "3. Approaches Proven Unsafe or Ineffective (Intentionally Omitted)\r\n" +
                    "   • DO NOT restrict openCanvas processor affinity below full system logical processors:\r\n" +
                    "     reduced affinity caused 14–21x Pen CPU regression, 4.6–6.3 s ghosting, and permanent hangs.\r\n" +
                    "   • DO NOT use runtime priority switchers while drawing: mid-stroke SetPriorityClass and\r\n" +
                    "     worker thread priority asymmetry triggered unrecoverable hangs.\r\n" +
                    "   • External Windows GPU preferences / graphics settings have no effect because openCanvas 7.0.25\r\n" +
                    "     performs 100% CPU brush rasterization and Win32 GDI presentation (0 Direct3D/DXGI calls).\r\n\r\n" +
                    "4. Strict Safety Guarantees\r\n" +
                    "   • Never modifies openCanvas binaries, never injects DLLs, never installs input/stylus hooks,\r\n" +
                    "     never alters Windows drivers or registry graphics settings, and never terminates an\r\n" +
                    "     openCanvas instance containing artwork.\r\n" +
                    "   • Advisory workload states are informational only and do not trigger automated state mutations.\r\n"
            };
            txtGuidance.SelectionStart = 0; txtGuidance.SelectionLength = 0;
            page.Controls.Add(txtGuidance);
            return page;
        }

        TabPage BuildAboutTab()
        {
            var page = new TabPage("About && Credits")
            {
                Padding = new Padding(16), AutoScroll = true,
                AccessibleName = "About and Credits Tab"
            };
            layAbout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, RowCount = 4, ColumnCount = 1 };
            layAbout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 4; i++) layAbout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.Controls.Add(layAbout);
            var lay = layAbout;

            lblAboutTitle = new Label
            {
                Text = "OpenCanvas 7 Performance Companion", AutoSize = true,
                Font = new Font("Segoe UI", ScaleFont(13.0f), FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 6), UseMnemonic = false, AccessibleName = "Application Name"
            };
            lblAboutCredits = new Label
            {
                Text = "Developer & Project Maintainer: goth-enby\r\nVersion: " + VERSION_TAG + " (Experimental Release Candidate)",
                AutoSize = true, Font = new Font("Segoe UI", ScaleFont(10.0f)), Margin = new Padding(0, 0, 0, 12),
                UseMnemonic = false, AccessibleName = "Developer and Maintainer Credits"
            };

            grpLinks = new GroupBox
            {
                Text = "Project && Optional Support Links", Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(12, 8, 12, 10), Margin = new Padding(0, 0, 0, 12),
                AccessibleName = "Project and Optional Support Links"
            };
            var tblLinks = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = 4 };
            tblLinks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int r = 0; r < 4; r++) tblLinks.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            lblRepoCap = new Label { Text = "Official project repository:", AutoSize = true, Margin = new Padding(0, 2, 0, 0), UseMnemonic = false };
            lnkRepo = new LinkLabel
            {
                Text = REPO_URL, AutoSize = true, Margin = new Padding(8, 2, 0, 8), TabIndex = 0,
                AccessibleName = "Official project repository link",
                AccessibleDescription = "Opens the official GitHub repository in your default web browser."
            };
            lnkRepo.LinkClicked += (s, e) => OpenExternalUrl(REPO_URL);

            lblKofiCap = new Label { Text = "Support development:", AutoSize = true, Margin = new Padding(0, 2, 0, 0), UseMnemonic = false };
            lnkKofi = new LinkLabel
            {
                Text = KOFI_URL, AutoSize = true, Margin = new Padding(8, 2, 0, 2), TabIndex = 1,
                AccessibleName = "Support development on Ko-fi link",
                AccessibleDescription = "Opens the voluntary Ko-fi donation page in your default web browser."
            };
            lnkKofi.LinkClicked += (s, e) => OpenExternalUrl(KOFI_URL);

            tblLinks.Controls.Add(lblRepoCap, 0, 0);
            tblLinks.Controls.Add(lnkRepo, 0, 1);
            tblLinks.Controls.Add(lblKofiCap, 0, 2);
            tblLinks.Controls.Add(lnkKofi, 0, 3);
            grpLinks.Controls.Add(tblLinks);

            grpNotice = new GroupBox
            {
                Text = "Voluntary Support && Unofficial Project Notice", Dock = DockStyle.Fill, AutoSize = true,
                Padding = new Padding(12, 8, 12, 10), AccessibleName = "Voluntary Support and Unofficial Project Notice"
            };
            lblAboutNotice = new Label
            {
                Dock = DockStyle.Fill, AutoSize = true, UseMnemonic = false,
                Font = new Font("Segoe UI", ScaleFont(9.5f)),
                Text = "This utility is free to download and use. If you find it helpful, optional donations support independent software development, " +
                       "accessibility initiatives and future engineering research.\r\n\r\n" +
                       "Donations are entirely voluntary and do not unlock additional functionality.\r\n\r\n" +
                       "This is an unofficial community project, unaffiliated with PGN or the developers of openCanvas.\r\n\r\n" +
                       "Third-party notices: openCanvas is a trademark of PGN Inc. (portalgraphics). Windows is a trademark of Microsoft Corporation.",
                AccessibleName = "Voluntary Support and Unofficial Project Notice"
            };
            grpNotice.Controls.Add(lblAboutNotice);

            lay.Controls.Add(lblAboutTitle, 0, 0);
            lay.Controls.Add(lblAboutCredits, 0, 1);
            lay.Controls.Add(grpLinks, 0, 2);
            lay.Controls.Add(grpNotice, 0, 3);
            return page;
        }

        Color SemanticColor(string kind)
        {
            if (IsHighContrastActive)
            {
                return SystemColors.WindowText;
            }
            if (kind == "ok") return STD_FG_OK;
            if (kind == "warn") return STD_FG_WARN;
            if (kind == "err") return STD_FG_ERR;
            if (kind == "subtle") return STD_FG_SUBTLE;
            return STD_FG_PRIMARY;
        }

        void ApplyThemeColors()
        {
            bool hc = IsHighContrastActive;
            BackColor = hc ? SystemColors.Window : STD_BG_FORM;
            ForeColor = hc ? SystemColors.WindowText : STD_FG_PRIMARY;

            if (lblStatusBanner != null)
            {
                lblStatusBanner.BackColor = hc ? SystemColors.Highlight : STD_BG_BANNER;
                lblStatusBanner.ForeColor = hc ? SystemColors.HighlightText : STD_FG_BANNER;
            }

            Color pageBg = hc ? SystemColors.Window : STD_BG_PAGE;
            Color surfBg = hc ? SystemColors.Window : STD_BG_SURFACE;
            Color fg = hc ? SystemColors.WindowText : STD_FG_PRIMARY;

            if (pageMonitor != null) { pageMonitor.BackColor = pageBg; pageMonitor.ForeColor = fg; }
            if (pageGuidance != null) { pageGuidance.BackColor = pageBg; pageGuidance.ForeColor = fg; }
            if (pageAbout != null) { pageAbout.BackColor = pageBg; pageAbout.ForeColor = fg; }

            GroupBox[] groups = new GroupBox[] { grpPath, grpMon, grpLaunch, grpLinks, grpNotice };
            foreach (GroupBox g in groups)
            {
                if (g != null) { g.BackColor = pageBg; g.ForeColor = fg; }
            }

            if (txtExePath != null) { txtExePath.BackColor = surfBg; txtExePath.ForeColor = fg; }
            if (txtGuidance != null) { txtGuidance.BackColor = surfBg; txtGuidance.ForeColor = fg; }
            if (txtActionMsg != null) { txtActionMsg.BackColor = surfBg; txtActionMsg.ForeColor = fg; }

            Button[] stdBtns = new Button[] { btnBrowsePath, btnLaunchStd, btnExportDiag, btnRefresh, btnClose };
            foreach (Button b in stdBtns)
            {
                if (b != null)
                {
                    if (hc) { b.BackColor = SystemColors.Control; b.ForeColor = SystemColors.ControlText; }
                    else { b.UseVisualStyleBackColor = true; b.ForeColor = STD_FG_PRIMARY; }
                }
            }
            if (btnLaunchMTask != null)
            {
                if (hc) { btnLaunchMTask.BackColor = SystemColors.Control; btnLaunchMTask.ForeColor = SystemColors.ControlText; }
                else { btnLaunchMTask.BackColor = STD_BTN_MTASK; btnLaunchMTask.ForeColor = STD_FG_PRIMARY; }
            }

            if (lblQuickNote != null) lblQuickNote.ForeColor = hc ? SystemColors.WindowText : STD_FG_SUBTLE;
            if (lblAboutTitle != null) lblAboutTitle.ForeColor = hc ? SystemColors.WindowText : STD_BG_BANNER;
            if (lblAboutCredits != null) lblAboutCredits.ForeColor = fg;
            if (lblRepoCap != null) lblRepoCap.ForeColor = fg;
            if (lblKofiCap != null) lblKofiCap.ForeColor = fg;
            if (lblAboutNotice != null) lblAboutNotice.ForeColor = fg;

            LinkLabel[] links = new LinkLabel[] { lnkRepo, lnkKofi };
            foreach (LinkLabel l in links)
            {
                if (l != null)
                {
                    l.LinkColor = hc ? SystemColors.HotTrack : Color.FromArgb(0, 74, 153);
                    l.VisitedLinkColor = hc ? SystemColors.HotTrack : Color.FromArgb(85, 26, 139);
                    l.ActiveLinkColor = hc ? SystemColors.Highlight : Color.FromArgb(139, 0, 0);
                }
            }
        }

        void SetActionMessage(string msg)
        {
            if (txtActionMsg != null && txtActionMsg.Text != msg)
                txtActionMsg.Text = msg;
        }

        void OpenExternalUrl(string url)
        {
            if (url != REPO_URL && url != KOFI_URL) return; // Explicit URL allowlist
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                SetActionMessage("[OK] Opened external link in default browser: " + url);
            }
            catch (Exception ex)
            {
                SetActionMessage("[WARNING] Could not open browser for " + url + ": " + ex.Message);
            }
        }

        Label MakeInfoLabel(string accName, string init)
        {
            return new Label
            {
                AutoSize = true, Margin = new Padding(2, 2, 2, 2), Text = init,
                UseMnemonic = false, AccessibleName = accName
            };
        }

        static void SetTextIfChanged(Label lbl, string next, Color color)
        {
            if (lbl.Text != next) lbl.Text = next;
            if (lbl.ForeColor != color) lbl.ForeColor = color;
        }

        void BrowseForOpenCanvas()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Locate openCanvas 7 Executable (oC7.exe)";
                dlg.Filter = "openCanvas Executable (oC7.exe)|oC7.exe|Executable Files (*.exe)|*.exe";
                dlg.CheckFileExists = true;
                try
                {
                    if (!string.IsNullOrEmpty(settings.OpenCanvasExePath))
                    {
                        string dir = Path.GetDirectoryName(settings.OpenCanvasExePath);
                        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dlg.InitialDirectory = dir;
                    }
                }
                catch { }
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    settings.OpenCanvasExePath = dlg.FileName;
                    txtExePath.Text = settings.OpenCanvasExePath;
                    settings.Save(settingsPath);
                    observer.UpdateTargetConfig(settings.OpenCanvasExePath, targetNameOverride);
                    SetActionMessage("[OK] Updated openCanvas path (saved locally): " + settings.OpenCanvasExePath);
                    TriggerBackgroundPoll(true);
                }
            }
        }

        void LaunchProfile(bool multitasking)
        {
            string exeName = string.IsNullOrEmpty(targetNameOverride)
                ? (Path.GetFileName(settings.OpenCanvasExePath) ?? "oC7.exe")
                : (targetNameOverride.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? targetNameOverride : targetNameOverride + ".exe");
            if (Win32.FindProcessesByExeName(exeName).Count > 0)
            {
                SetActionMessage("[BLOCKED] " + exeName + " is already running. Save your artwork and close it before launching a new profile (never replaced automatically).");
                return;
            }
            if (string.IsNullOrEmpty(settings.OpenCanvasExePath) || !File.Exists(settings.OpenCanvasExePath))
            {
                SetActionMessage("[ERROR] Configured executable not found. Use 'Browse...' to select oC7.exe.");
                return;
            }
            UIntPtr selfPm, selfSm;
            if (Win32.GetProcessAffinityMask(Win32.GetCurrentProcess(), out selfPm, out selfSm) && selfPm.ToUInt64() != selfSm.ToUInt64())
            {
                SetActionMessage(string.Format(CultureInfo.InvariantCulture,
                    "[BLOCKED] Companion inherited restricted processor affinity (0x{0:X} vs system 0x{1:X}). Launching openCanvas would pass reduced affinity and risk hangs. Restart Companion with full CPU affinity first.",
                    selfPm.ToUInt64(), selfSm.ToUInt64()));
                return;
            }
            var si = new Win32.STARTUPINFO { cb = Marshal.SizeOf(typeof(Win32.STARTUPINFO)) };
            Win32.PROCESS_INFORMATION pi;
            uint flags = multitasking ? Win32.BELOW_NORMAL_PRIORITY_CLASS : Win32.NORMAL_PRIORITY_CLASS;
            bool ok = Win32.CreateProcessW(settings.OpenCanvasExePath, null, IntPtr.Zero, IntPtr.Zero, false, flags, IntPtr.Zero, Path.GetDirectoryName(settings.OpenCanvasExePath), ref si, out pi);
            if (ok)
            {
                Win32.CloseHandle(pi.hThread);
                Win32.CloseHandle(pi.hProcess);
                SetActionMessage(string.Format(CultureInfo.InvariantCulture,
                    "[OK] LAUNCHED {0} Profile: PID={1} (Priority applied before initialization; full system affinity preserved across {2} LPs).",
                    multitasking ? "Multitasking [BelowNormal]" : "Standard [Normal]", pi.dwProcessId, observer.HostLogicalProcessors));
                TriggerBackgroundPoll(true);
            }
            else
            {
                SetActionMessage("[ERROR] CreateProcessW failed (Win32 err=" + Marshal.GetLastWin32Error() + ").");
            }
        }

        void ExportDiagClick()
        {
            btnExportDiag.Enabled = false;
            SetActionMessage("[INFO] Capturing read-only thread diagnostics (500 ms sample; openCanvas remains untouched)...");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string resultMsg;
                try
                {
                    string path = observer.ExportDiagnostics(settings.DiagnosticsDir);
                    resultMsg = "[OK] EXPORTED read-only diagnostics (target untouched): " + path;
                }
                catch (Exception ex) { resultMsg = "[ERROR] Diagnostic export failed (target untouched): " + ex.Message; }
                if (!isClosing && IsHandleCreated)
                {
                    try { BeginInvoke((Action)(() => { SetActionMessage(resultMsg); btnExportDiag.Enabled = true; })); } catch { }
                }
            });
        }

        void TriggerBackgroundPoll(bool forceFull)
        {
            ThreadPool.QueueUserWorkItem(_ => OnBackgroundTimerTick(forceFull));
        }

        void OnBackgroundTimerTick(object state)
        {
            if (isClosing) return;
            // Strict non-overlapping polling guard!
            if (Interlocked.CompareExchange(ref pollInFlight, 1, 0) != 0)
            {
                Interlocked.Increment(ref skippedOverlaps);
                return;
            }
            try
            {
                if (!string.IsNullOrEmpty(stopFile) && File.Exists(stopFile))
                {
                    if (IsHandleCreated && !isClosing) { try { BeginInvoke((Action)Close); } catch { } }
                    return;
                }
                if (autoCloseMs > 0 && runSw.ElapsedMilliseconds >= autoCloseMs)
                {
                    if (IsHandleCreated && !isClosing) { try { BeginInvoke((Action)Close); } catch { } }
                    return;
                }

                bool force = (state is bool && (bool)state);
                var snap = observer.Poll(force, Interlocked.Read(ref skippedOverlaps));
                Interlocked.Increment(ref completedPolls);
                lock (logLock)
                {
                    sumPollDurationMs += snap.PollDurationMs;
                    if (snap.PollDurationMs > maxPollDurationMs) maxPollDurationMs = snap.PollDurationMs;
                    if (csvLog != null && !isClosing)
                    {
                        csvLog.WriteLine(string.Format(CultureInfo.InvariantCulture,
                            "{0},{1},{2},{3},{4},{5},{6},{7},{8:F2},{9:F2},{10:F2},{11},{12:F1},{13},{14},{15:F4},{16:F2},{17:F2},{18},{19:F3},{20},{21},{22}",
                            snap.FileTimeUtc, runSw.ElapsedMilliseconds, snap.HostLogicalProcessors, snap.InstanceCount,
                            snap.Identity.Pid, snap.Identity.Valid ? 1 : 0, snap.PriorityName, snap.AffinityFull ? 1 : 0,
                            snap.CpuPctHost, snap.ActiveCoreEquivalent, snap.AbsCpuSec, snap.TotalThreads, snap.UiPingMs,
                            snap.EstimatedState, snap.QuietIdleMs, snap.SelfCpuPct, snap.SelfWsMB, snap.SelfPrivMB,
                            snap.SelfHandles, snap.PollDurationMs, snap.SkippedOverlapCount, snap.ObserverFaultCount, snap.SleepResumeJumps));
                    }
                }

                if (IsHandleCreated && !isClosing)
                {
                    try { BeginInvoke((Action)(() => ApplySnapshotToUi(snap))); } catch { }
                }
            }
            finally
            {
                Volatile.Write(ref pollInFlight, 0);
            }
        }

        void ApplySnapshotToUi(TelemetrySnapshot s)
        {
            if (isClosing) return;
            if (s.EstimatedState == "OBSERVER_FAULT")
            {
                SetTextIfChanged(lblIdentity, "[FAULT] Observer Fault (Read-Only Safe Mode): " + s.LastObserverError + " (Faults=" + s.ObserverFaultCount + ")", SemanticColor("err"));
                btnLaunchStd.Enabled = false; btnLaunchMTask.Enabled = false; btnExportDiag.Enabled = false;
            }
            else if (s.EstimatedState == "ACCESS_DENIED_ELEVATED")
            {
                SetTextIfChanged(lblIdentity, string.Format("[WARNING] Target PID={0} — Access Denied (target appears elevated; Companion runs non-admin).", s.Identity.Pid), SemanticColor("warn"));
                SetTextIfChanged(lblPriorityAffinity, "[WARNING] Priority: Unavailable (elevated target) | Affinity: Unavailable", SemanticColor("warn"));
                SetTextIfChanged(lblCpuWorkers, string.Format("CPU ({0} LPs): — | Threads: {1}", s.HostLogicalProcessors, s.TotalThreads), SemanticColor("primary"));
                SetTextIfChanged(lblStatePing, "[WARNING] State: ACCESS_DENIED_ELEVATED | Restart openCanvas non-elevated for read-only telemetry.", SemanticColor("warn"));
                btnLaunchStd.Enabled = false; btnLaunchMTask.Enabled = false; btnExportDiag.Enabled = false;
            }
            else if (s.InstanceCount == 0)
            {
                SetTextIfChanged(lblIdentity, "[INFO] Target: openCanvas NOT RUNNING — Safe Launch Profiles available below.", SemanticColor("subtle"));
                SetTextIfChanged(lblPriorityAffinity, "Priority: — | Processor Affinity: — | Instances: 0", SemanticColor("primary"));
                SetTextIfChanged(lblCpuWorkers, string.Format("CPU ({0} LPs): 0.0% | Absolute CPU: 0.0 s | Est. Active Cores: 0.0 | Threads: 0", s.HostLogicalProcessors), SemanticColor("primary"));
                SetTextIfChanged(lblStatePing, "Advisory State: NOT_RUNNING | UI Ping: — | Focus: —", SemanticColor("primary"));
                btnLaunchStd.Enabled = true; btnLaunchMTask.Enabled = true; btnExportDiag.Enabled = false;
            }
            else
            {
                string hashTag = s.Identity.HashMatchesKnownOc7025 ? "[OK] SHA-256 Verified (7.0.25)" : "[INFO] SHA-256 Unrecognized / Other Build";
                string multiTag = s.InstanceCount > 1 ? (" [WARNING: " + s.InstanceCount + " INSTANCES]") : "";
                string idColor = (s.InstanceCount > 1) ? "err" : (s.Identity.HashMatchesKnownOc7025 ? "ok" : "warn");
                SetTextIfChanged(lblIdentity,
                    string.Format("Target: PID={0} | {1} | Started={2:HH:mm:ss} UTC{3}",
                        s.Identity.Pid, hashTag, DateTime.FromFileTimeUtc(s.Identity.CreationFileTimeUtc), multiTag),
                    SemanticColor(idColor));

                string profTag = s.PriorityName == "BelowNormal" ? "[OK] Multitasking"
                               : (s.PriorityName == "Normal" ? "[OK] Standard"
                               : (s.PriorityName == "Unavailable" ? "[INFO] Unavailable" : "[WARNING] Non-Standard Priority"));
                bool prioOk = (s.PriorityName == "BelowNormal" || s.PriorityName == "Normal" || s.PriorityName == "Unavailable");
                SetTextIfChanged(lblPriorityAffinity,
                    string.Format("Priority: {0} ({1}) | Affinity: {2} | Instances: {3}", s.PriorityName, profTag, s.AffinityDisplay, s.InstanceCount),
                    (s.AffinityFull && prioOk) ? SemanticColor("primary") : SemanticColor("err"));

                SetTextIfChanged(lblCpuWorkers,
                    string.Format(CultureInfo.InvariantCulture,
                        "CPU ({0} LPs): {1:F1}% | Est. Active Cores: {2:F2} | Abs CPU: {3:F1} s | Memory: {4:F1} MB WS | Threads: {5}",
                        s.HostLogicalProcessors, s.CpuPctHost, s.ActiveCoreEquivalent, s.AbsCpuSec, s.WorkingSetMB, s.TotalThreads),
                    SemanticColor("primary"));

                string pingStr = s.UiPingMs == -1.0 ? "[ERROR] TIMEOUT (UNRESPONSIVE)" : (s.UiPingMs < 0 ? "—" : s.UiPingMs.ToString("F1", CultureInfo.InvariantCulture) + " ms");
                SetTextIfChanged(lblStatePing,
                    string.Format("Advisory State: {0} (Quiet={1} ms) | UI Ping: {2} | Focus: {3}",
                        s.EstimatedState, s.QuietIdleMs, pingStr, s.IsFocused ? "Focused" : "Background"),
                    s.EstimatedState == "UNRESPONSIVE_SUSPECTED" ? SemanticColor("err") : SemanticColor("primary"));

                btnLaunchStd.Enabled = false;
                btnLaunchMTask.Enabled = false;
                btnExportDiag.Enabled = (s.InstanceCount == 1);
            }

            SetTextIfChanged(lblSelfCost,
                string.Format(CultureInfo.InvariantCulture,
                    "Companion Self-Overhead: CPU={0:F4}% ({1} LPs) | Memory={2:F1} MB WS ({3:F1} MB Priv) | Handles={4} | Overlaps={5} | Faults={6}",
                    s.SelfCpuPct, s.HostLogicalProcessors, s.SelfWsMB, s.SelfPrivMB, s.SelfHandles, s.SkippedOverlapCount, s.ObserverFaultCount),
                SemanticColor("subtle"));

            if (!string.IsNullOrEmpty(screenshotPath) && !screenshotTaken && runSw.ElapsedMilliseconds >= 1600)
            {
                screenshotTaken = true;
                try
                {
                    string sd = Path.GetDirectoryName(Path.GetFullPath(screenshotPath));
                    if (!string.IsNullOrEmpty(sd)) Directory.CreateDirectory(sd);
                    using (var bmp = new Bitmap(Width, Height))
                    {
                        DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                        bmp.Save(screenshotPath, ImageFormat.Png);
                    }
                }
                catch { }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            isClosing = true;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            bgTimer.Change(Timeout.Infinite, Timeout.Infinite);
            for (int i = 0; i < 40 && Volatile.Read(ref pollInFlight) != 0; i++) Thread.Sleep(25);
            bgTimer.Dispose();

            long polls = Interlocked.Read(ref completedPolls);
            double avgPollMs = polls > 0 ? (sumPollDurationMs / polls) : 0.0;
            lock (logLock) { if (csvLog != null) { csvLog.Flush(); csvLog.Dispose(); } }
            try
            {
                if (!string.IsNullOrEmpty(statsJsonPath))
                {
                    long ct, et, kt, ut;
                    double totCpuMs = 0, userMs = 0, kernMs = 0;
                    if (Win32.GetProcessTimes(Win32.GetCurrentProcess(), out ct, out et, out kt, out ut))
                    {
                        kernMs = kt / 10000.0; userMs = ut / 10000.0; totCpuMs = (kt + ut) / 10000.0;
                    }
                    double wsMB, privMB;
                    Win32.QueryMemoryMB(Win32.GetCurrentProcess(), out wsMB, out privMB);
                    uint handles = Win32.QueryHandleCount(Win32.GetCurrentProcess());
                    double elapsedMs = Math.Max(1.0, runSw.Elapsed.TotalMilliseconds);
                    double avgPct = 100.0 * totCpuMs / (elapsedMs * observer.HostLogicalProcessors);
                    string js = string.Format(CultureInfo.InvariantCulture,
                        "{{\"version\":\"{0}\",\"hostLps\":{1},\"compCpuMs\":{2:F3},\"compUserMs\":{3:F3},\"compKernelMs\":{4:F3},\"avgCpuPctHost\":{5:F5},\"compWsMB\":{6:F2},\"compPrivMB\":{7:F2},\"compHandles\":{8},\"elapsedMs\":{9:F1},\"completedPolls\":{10},\"avgPollMs\":{11:F3},\"maxPollMs\":{12:F3},\"skippedOverlaps\":{13},\"faults\":{14},\"sleepResumeJumps\":{15},\"priorCrashDetected\":{16}}}",
                        VERSION_TAG, observer.HostLogicalProcessors, totCpuMs, userMs, kernMs, avgPct, wsMB, privMB, handles, elapsedMs,
                        polls, avgPollMs, maxPollDurationMs, Interlocked.Read(ref skippedOverlaps), observer.FaultCount,
                        observer.SleepResumeJumps, priorCrashDetected ? "true" : "false");
                    string sd = Path.GetDirectoryName(Path.GetFullPath(statsJsonPath));
                    if (!string.IsNullOrEmpty(sd)) Directory.CreateDirectory(sd);
                    File.WriteAllText(statsJsonPath, js, Encoding.UTF8);
                }
            }
            catch { }
            try { if (File.Exists(markerPath)) File.Delete(markerPath); } catch { }
            observer.Dispose();
            base.OnFormClosing(e);
        }
    }

    static class Program
    {
        static int RunTopologySelfTest()
        {
            var cases = new[]
            {
                Tuple.Create(0x000FUL, 0x000FUL, 4, 1, true),
                Tuple.Create(0x00FFUL, 0x00FFUL, 8, 1, true),
                Tuple.Create(0x0055UL, 0x00FFUL, 8, 1, false),
                Tuple.Create(0x0FFFUL, 0x0FFFUL, 12, 1, true),
                Tuple.Create(0xFFFFUL, 0xFFFFUL, 16, 1, true),
                Tuple.Create(0x3FFFUL, 0xFFFFUL, 16, 1, false),
                Tuple.Create(0xFFFFFFUL, 0xFFFFFFUL, 24, 1, true),
                Tuple.Create(0xFFFFFFFFUL, 0xFFFFFFFFUL, 32, 1, true),
                Tuple.Create(0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL, 64, 1, true),
                Tuple.Create(0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL, 128, 2, true),
                Tuple.Create(0x00000000FFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL, 128, 2, false),
            };
            int pass = 0;
            foreach (var c in cases)
            {
                bool full;
                string s = Win32.FormatAffinityStatus(c.Item1, c.Item2, c.Item3, c.Item4, out full);
                bool ok = (full == c.Item5);
                if (ok) pass++;
                Console.WriteLine("TOPOLOGY_TEST [{0}] lps={1} groups={2} -> {3}", ok ? "PASS" : "FAIL", c.Item3, c.Item4, s);
            }
            Console.WriteLine("TOPOLOGY_SUMMARY={0}/{1}", pass, cases.Length);
            return pass == cases.Length ? 0 : 1;
        }

        [STAThread]
        static int Main(string[] args)
        {
            Win32.EnableHighDpi();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string settingsPath = CompanionSettings.DefaultSettingsFile;
            string cliOc7Path = "", targetName = "", cliDiagDir = "";
            string logCsv = "", stopFile = "", statsJson = "", shotPath = "";
            bool simFault = false, simAccessDenied = false, simMissingTelemetry = false, simHighContrast = false;
            bool exportDiagNow = false;
            int simSlowMs = 0, closeMs = 0, startTab = 0, pollMs = 0, simDpiPct = 100;
            string launchProf = "";

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--self-test-topology") return RunTopologySelfTest();
                else if (args[i] == "--settings-file" && i + 1 < args.Length) settingsPath = args[++i];
                else if (args[i] == "--oc7" && i + 1 < args.Length) cliOc7Path = args[++i];
                else if (args[i] == "--target-name" && i + 1 < args.Length) targetName = args[++i];
                else if (args[i] == "--diag-dir" && i + 1 < args.Length) cliDiagDir = args[++i];
                else if (args[i] == "--poll-ms" && i + 1 < args.Length) pollMs = int.Parse(args[++i], CultureInfo.InvariantCulture);
                else if (args[i] == "--simulate-observer-fault") simFault = true;
                else if (args[i] == "--simulate-access-denied") simAccessDenied = true;
                else if (args[i] == "--simulate-missing-telemetry") simMissingTelemetry = true;
                else if (args[i] == "--simulate-high-contrast") simHighContrast = true;
                else if (args[i] == "--simulate-dpi-percent" && i + 1 < args.Length) simDpiPct = int.Parse(args[++i], CultureInfo.InvariantCulture);
                else if (args[i] == "--simulate-slow-poll-ms" && i + 1 < args.Length) simSlowMs = int.Parse(args[++i], CultureInfo.InvariantCulture);
                else if (args[i] == "--export-diag-now") exportDiagNow = true;
                else if (args[i] == "--log-csv" && i + 1 < args.Length) logCsv = args[++i];
                else if (args[i] == "--stop-file" && i + 1 < args.Length) stopFile = args[++i];
                else if (args[i] == "--stats-json" && i + 1 < args.Length) statsJson = args[++i];
                else if (args[i] == "--screenshot" && i + 1 < args.Length) shotPath = args[++i];
                else if (args[i] == "--tab" && i + 1 < args.Length) startTab = int.Parse(args[++i], CultureInfo.InvariantCulture);
                else if (args[i] == "--auto-close-ms" && i + 1 < args.Length) closeMs = int.Parse(args[++i], CultureInfo.InvariantCulture);
                else if (args[i] == "--launch-profile" && i + 1 < args.Length) launchProf = args[++i].ToLowerInvariant();
            }

            var cfg = CompanionSettings.Load(settingsPath);
            if (!string.IsNullOrEmpty(cliOc7Path)) cfg.OpenCanvasExePath = cliOc7Path;
            if (!string.IsNullOrEmpty(cliDiagDir)) cfg.DiagnosticsDir = cliDiagDir;
            if (pollMs >= 250) cfg.PollIntervalMs = pollMs;

            if (exportDiagNow)
            {
                using (var obs = new LightweightReadOnlyObserver(cfg.OpenCanvasExePath, targetName))
                {
                    obs.Poll(true, 0);
                    try
                    {
                        string p = obs.ExportDiagnostics(cfg.DiagnosticsDir);
                        Console.WriteLine("EXPORT_OK=" + p);
                        return 0;
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine("EXPORT_FAIL=" + ex.Message);
                        return 14;
                    }
                }
            }

            if (!string.IsNullOrEmpty(launchProf))
            {
                string exeName = string.IsNullOrEmpty(targetName)
                    ? (Path.GetFileName(cfg.OpenCanvasExePath) ?? "oC7.exe")
                    : (targetName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? targetName : targetName + ".exe");
                if (Win32.FindProcessesByExeName(exeName).Count > 0)
                {
                    Console.Error.WriteLine("REFUSED: Existing " + exeName + " instance running; never replaced automatically.");
                    return 10;
                }
                if (!File.Exists(cfg.OpenCanvasExePath))
                {
                    Console.Error.WriteLine("ERROR: Configured executable not found: " + cfg.OpenCanvasExePath);
                    return 12;
                }
                UIntPtr selfPm, selfSm;
                if (Win32.GetProcessAffinityMask(Win32.GetCurrentProcess(), out selfPm, out selfSm) && selfPm.ToUInt64() != selfSm.ToUInt64())
                {
                    Console.Error.WriteLine("REFUSED: Companion process has restricted inherited affinity (0x" + selfPm.ToUInt64().ToString("X") + " vs system 0x" + selfSm.ToUInt64().ToString("X") + "); refusing to launch target with reduced affinity.");
                    return 13;
                }
                var si = new Win32.STARTUPINFO { cb = Marshal.SizeOf(typeof(Win32.STARTUPINFO)) };
                Win32.PROCESS_INFORMATION pi;
                uint flags = (launchProf == "multitasking" || launchProf == "belownormal") ? Win32.BELOW_NORMAL_PRIORITY_CLASS : Win32.NORMAL_PRIORITY_CLASS;
                if (!Win32.CreateProcessW(cfg.OpenCanvasExePath, null, IntPtr.Zero, IntPtr.Zero, false, flags, IntPtr.Zero, Path.GetDirectoryName(cfg.OpenCanvasExePath), ref si, out pi))
                {
                    Console.Error.WriteLine("CreateProcessW failed: " + Marshal.GetLastWin32Error());
                    return 11;
                }
                Win32.CloseHandle(pi.hThread);
                Win32.CloseHandle(pi.hProcess);
                Console.WriteLine("LAUNCHED_PID=" + pi.dwProcessId + " PROFILE=" + launchProf);
                return 0;
            }

            Application.Run(new CompanionForm(cfg, settingsPath, targetName, simFault, simAccessDenied,
                simMissingTelemetry, simSlowMs, simHighContrast, simDpiPct, logCsv, stopFile, statsJson, shotPath, closeMs, startTab));
            return 0;
        }
    }
}
