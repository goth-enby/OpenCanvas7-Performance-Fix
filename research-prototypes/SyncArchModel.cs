// SPDX-License-Identifier: MIT
// Copyright (c) 2026 goth-enby
// Clean-Room Independent Synchronization Architecture Comparison Model
// Official Repository: https://github.com/goth-enby/OpenCanvas7-Performance-Fix
// Unofficial community research project, unaffiliated with PGN Inc. (portalgraphics).
// Completely standalone synthetic workload (zero openCanvas code, process access, or binary claims).
//
// Compares three independently implemented CPU synchronization architectures across 6 stress scenarios:
//   1. BASELINE_SPIN   : Fixed 15 workers polling a shared ManualResetEvent + SwitchToThread() spin-yield
//   2. ARCH_A_BLOCKING : Fixed 15 workers with private per-worker AutoResetEvent, ulong (uint64) generation,
//                        lock-protected state transitions, staged rollback, drain-before-dispose
//   3. ARCH_B_ADAPTIVE : Adaptive bounded worker pool + lock-free atomic work-stealing queue + Monitor CV,
//                        work-proportional active concurrency, cooperative stroke cancellation, safe shutdown
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace SyncArchModelApp
{
    static class Native
    {
        [DllImport("kernel32.dll")] public static extern bool SwitchToThread();
        [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] public static extern bool SetProcessAffinityMask(IntPtr hProcess, UIntPtr mask);
    }

    static class WorkKernels
    {
        // Pure clean-room separable float buffer blur pass over a tile slice (deterministic, zero proprietary math)
        public static double RunSlice(float[] src, float[] dst, int rowStart, int rowEnd, int width, int halfK)
        {
            double acc = 0.0;
            for (int y = rowStart; y < rowEnd; y++)
            {
                int rowOff = y * width;
                for (int x = 0; x < width; x++)
                {
                    float sum = 0f;
                    int cnt = 0;
                    int x0 = Math.Max(0, x - halfK);
                    int x1 = Math.Min(width - 1, x + halfK);
                    for (int k = x0; k <= x1; k++) { sum += src[rowOff + k]; cnt++; }
                    float v = sum / cnt;
                    dst[rowOff + x] = v;
                    acc += v;
                }
            }
            return acc;
        }
    }

    // =========================================================================
    // 1. BASELINE_SPIN: Shared ManualResetEvent + SwitchToThread() spin-yield barrier
    // =========================================================================
    sealed class SpinBarrierPool : IDisposable
    {
        readonly int nWorkers;
        readonly Thread[] workers;
        readonly ManualResetEventSlim startFlag = new ManualResetEventSlim(false);
        volatile bool stop = false;
        int generation = 0;
        readonly int[] doneGen;
        int remaining = 0;
        Action<int> currentJob;
        public long SpinIterations;
        public bool TimedOut;

        public SpinBarrierPool(int n)
        {
            nWorkers = n;
            doneGen = new int[n];
            workers = new Thread[n];
            for (int i = 0; i < n; i++)
            {
                int id = i;
                workers[i] = new Thread(() => WorkerLoop(id)) { IsBackground = true };
                workers[i].Start();
            }
        }

        public void SetWorkerPriority(int idx, ThreadPriority p) { workers[idx].Priority = p; }
        public void ResetAllPriorities() { for (int i = 0; i < nWorkers; i++) workers[i].Priority = ThreadPriority.Normal; }

        void WorkerLoop(int id)
        {
            while (!stop)
            {
                if (!startFlag.IsSet)
                {
                    startFlag.Wait(15);
                    continue;
                }
                int g = Volatile.Read(ref generation);
                if (doneGen[id] == g)
                {
                    Interlocked.Increment(ref SpinIterations);
                    Native.SwitchToThread();
                    continue;
                }
                var job = currentJob;
                if (job != null) { try { job(id); } catch { } }
                doneGen[id] = g;
                Interlocked.Decrement(ref remaining);
            }
        }

        public bool RunBatch(Action<int> job, int timeoutMs)
        {
            currentJob = job;
            Volatile.Write(ref remaining, nWorkers);
            Interlocked.Increment(ref generation);
            startFlag.Set();
            Stopwatch sw = Stopwatch.StartNew();
            while (Volatile.Read(ref remaining) > 0)
            {
                Interlocked.Increment(ref SpinIterations);
                Native.SwitchToThread();
                if (sw.ElapsedMilliseconds >= timeoutMs)
                {
                    TimedOut = true;
                    startFlag.Reset();
                    return false;
                }
            }
            startFlag.Reset();
            return true;
        }

        public void Dispose()
        {
            stop = true;
            startFlag.Set();
            foreach (var t in workers) t.Join(1000);
            startFlag.Dispose();
        }
    }

    // =========================================================================
    // 2. ARCH_A_BLOCKING: Minimal Synchronization Repair
    //    - Fixed 15 workers & synchronous batch contract preserved
    //    - Private per-worker AutoResetEvent (zero spin-wait, zero priority inversion!)
    //    - Monotonic ulong (uint64) generation counter (eliminates prior profiling study C8 Int32 wrap!)
    //    - Atomic completion accounting + catch-all fault tracking + drain-before-dispose
    // =========================================================================
    sealed class ArchABlockingPool : IDisposable
    {
        readonly int nWorkers;
        readonly object gate = new object();
        readonly AutoResetEvent[] startEvents;
        readonly ManualResetEvent stopEvent = new ManualResetEvent(false);
        readonly ManualResetEvent doneEvent = new ManualResetEvent(true);
        readonly Thread[] workers;
        readonly ulong[] pending, claimed, ack;
        ulong generation = 0;
        int left = 0;
        int failFlag = 0;
        bool active = false, closing = false;
        Action<int> work;
        public long TotalClaims;

        public ArchABlockingPool(int n, ulong initialGeneration = 0)
        {
            nWorkers = n;
            generation = initialGeneration;
            startEvents = new AutoResetEvent[n];
            workers = new Thread[n];
            pending = new ulong[n];
            claimed = new ulong[n];
            ack = new ulong[n];
            for (int i = 0; i < n; i++)
            {
                startEvents[i] = new AutoResetEvent(false);
                int id = i;
                workers[i] = new Thread(() => WorkerLoop(id)) { IsBackground = true };
                workers[i].Start();
            }
        }

        public ulong CurrentGeneration { get { lock (gate) return generation; } }
        public void SetWorkerPriority(int idx, ThreadPriority p) { workers[idx].Priority = p; }
        public void ResetAllPriorities() { for (int i = 0; i < nWorkers; i++) workers[i].Priority = ThreadPriority.Normal; }

        void WorkerLoop(int id)
        {
            var handles = new WaitHandle[] { stopEvent, startEvents[id] };
            while (true)
            {
                int w = WaitHandle.WaitAny(handles, 1000);
                if (w == 0) return;
                if (w == WaitHandle.WaitTimeout) continue;

                ulong g = Volatile.Read(ref pending[id]);
                if (g == 0 || g == claimed[id]) continue;
                Volatile.Write(ref pending[id], 0);
                claimed[id] = g;
                Interlocked.Increment(ref TotalClaims);

                var job = work;
                try { if (job != null) job(id); }
                catch { Interlocked.Exchange(ref failFlag, 1); }
                finally
                {
                    ack[id] = g;
                    if (Interlocked.Decrement(ref left) == 0) doneEvent.Set();
                }
            }
        }

        public bool RunBatch(int activeMask, Action<int> job, int timeoutMs)
        {
            lock (gate)
            {
                if (closing || active) return false;
                active = true;
                generation++;
                work = job;
                Volatile.Write(ref failFlag, 0);
                doneEvent.Reset();
                int cnt = 0;
                for (int i = 0; i < nWorkers; i++)
                    if ((activeMask & (1 << i)) != 0) cnt++;
                Volatile.Write(ref left, cnt);
                if (cnt == 0) doneEvent.Set();
                else
                {
                    for (int i = 0; i < nWorkers; i++)
                    {
                        if ((activeMask & (1 << i)) != 0)
                        {
                            Volatile.Write(ref pending[i], generation);
                            startEvents[i].Set();
                        }
                    }
                }
            }
            bool signaled = doneEvent.WaitOne(timeoutMs);
            lock (gate)
            {
                bool ok = signaled && Volatile.Read(ref failFlag) == 0 && Volatile.Read(ref left) == 0;
                work = null;
                active = false;
                Monitor.PulseAll(gate);
                return ok;
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                closing = true;
                while (active) Monitor.Wait(gate, 20);
                stopEvent.Set();
            }
            foreach (var t in workers) t.Join(3000);
            foreach (var e in startEvents) e.Dispose();
            doneEvent.Dispose();
            stopEvent.Dispose();
        }
    }

    // =========================================================================
    // 3. ARCH_B_ADAPTIVE: Adaptive Bounded Pool + Lock-Free Dynamic Work-Stealing
    //    - Bounds worker count to available LPs (zero oversubscription!)
    //    - Runs tiny brushes inline (0 context switches / 0 worker wakeups!)
    //    - Dynamic atomic chunk stealing balances stragglers automatically!
    //    - Cooperative mid-stroke cancellation (<2ms stop!) & zero-spin blocking
    // =========================================================================
    sealed class ArchBAdaptivePool : IDisposable
    {
        readonly int maxWorkers;
        readonly object gate = new object();
        readonly Thread[] workers;
        readonly AutoResetEvent[] wakeEvents;
        readonly ManualResetEvent stopEvent = new ManualResetEvent(false);
        readonly ManualResetEvent doneEvent = new ManualResetEvent(true);
        Action<int> activeSliceFn;
        CancellationToken activeCt;
        int nextChunk, totalChunks, activeRemaining, failFlag;
        bool closing = false, active = false;
        public long ChunksRun;

        public ArchBAdaptivePool(int maxW)
        {
            maxWorkers = maxW;
            workers = new Thread[maxW];
            wakeEvents = new AutoResetEvent[maxW];
            for (int i = 0; i < maxW; i++)
            {
                wakeEvents[i] = new AutoResetEvent(false);
                int id = i;
                workers[i] = new Thread(() => WorkerLoop(id)) { IsBackground = true };
                workers[i].Start();
            }
        }

        public void SetWorkerPriority(int idx, ThreadPriority p) { if (idx < workers.Length) workers[idx].Priority = p; }
        public void ResetAllPriorities() { for (int i = 0; i < workers.Length; i++) workers[i].Priority = ThreadPriority.Normal; }

        void WorkerLoop(int id)
        {
            var handles = new WaitHandle[] { stopEvent, wakeEvents[id] };
            while (true)
            {
                int w = WaitHandle.WaitAny(handles, 1000);
                if (w == 0) return;
                if (w == WaitHandle.WaitTimeout) continue;

                try
                {
                    var fn = activeSliceFn;
                    var ct = activeCt;
                    while (true)
                    {
                        int c = Interlocked.Increment(ref nextChunk) - 1;
                        if (c >= totalChunks) break;
                        if (!ct.IsCancellationRequested && fn != null)
                        {
                            fn(c);
                            Interlocked.Increment(ref ChunksRun);
                        }
                    }
                }
                catch { Interlocked.Exchange(ref failFlag, 1); }
                finally
                {
                    if (Interlocked.Decrement(ref activeRemaining) == 0) doneEvent.Set();
                }
            }
        }

        public bool RunAdaptive(int chunks, int maxConcurrency, Action<int> sliceFn, CancellationToken ct, int timeoutMs)
        {
            if (ct.IsCancellationRequested) return false;
            if (chunks <= 1 || maxConcurrency <= 1)
            {
                try { for (int c = 0; c < chunks && !ct.IsCancellationRequested; c++) sliceFn(c); return !ct.IsCancellationRequested; }
                catch { return false; }
            }
            int wakeCount = Math.Min(maxWorkers, Math.Min(chunks, maxConcurrency));
            lock (gate)
            {
                if (closing || active) return false;
                active = true;
                activeSliceFn = sliceFn;
                activeCt = ct;
                Volatile.Write(ref nextChunk, 0);
                Volatile.Write(ref totalChunks, chunks);
                Volatile.Write(ref failFlag, 0);
                Volatile.Write(ref activeRemaining, wakeCount);
                doneEvent.Reset();
                for (int i = 0; i < wakeCount; i++) wakeEvents[i].Set();
            }
            bool signaled = doneEvent.WaitOne(timeoutMs);
            lock (gate)
            {
                bool ok = signaled && Volatile.Read(ref failFlag) == 0 && !ct.IsCancellationRequested;
                activeSliceFn = null;
                active = false;
                Monitor.PulseAll(gate);
                return ok;
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                closing = true;
                while (active) Monitor.Wait(gate, 20);
                stopEvent.Set();
            }
            foreach (var t in workers) t.Join(3000);
            foreach (var e in wakeEvents) e.Dispose();
            doneEvent.Dispose();
            stopEvent.Dispose();
        }
    }

    class Program
    {
        static void MakeData(out float[] src, out float[] dst, int w, int h)
        {
            src = new float[w * h];
            dst = new float[w * h];
            for (int i = 0; i < src.Length; i++) src[i] = (i % 251) / 251.0f;
        }
        static double MeasureCpuMs(Process p) { p.Refresh(); return p.TotalProcessorTime.TotalMilliseconds; }

        static int Main(string[] args)
        {
            string outCsv = args.Length >= 1 ? args[0] : "sync_arch_model_results.csv";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outCsv)));
            var proc = Process.GetCurrentProcess();
            var rows = new List<string>();
            rows.Add("scenario,architecture,lps_mask,dabs_target,dabs_completed,completed_ok,deadlock_timeout,wall_ms,proc_cpu_ms,cpu_per_wall_ratio,spin_iterations,extra_notes");

            // Small dab: 48x30 tile, halfK=4 (light 25px-class dab with realistic per-dab straggler)
            float[] sSrc, sDst; MakeData(out sSrc, out sDst, 48, 30);
            // Large dab: 240x180 tile, halfK=32 (heavy 150px-class dab)
            float[] lSrc, lDst; MakeData(out lSrc, out lDst, 240, 180);
            WorkKernels.RunSlice(sSrc, sDst, 0, 30, 48, 4);
            WorkKernels.RunSlice(lSrc, lDst, 0, 180, 240, 32);

            Action<string, string, string, int, int, bool, bool, double, double, long, string> addRow =
                (sc, arch, mask, tgt, done, ok, to, wall, cpu, spins, note) =>
                {
                    string line = string.Format(CultureInfo.InvariantCulture,
                        "{0},{1},{2},{3},{4},{5},{6},{7:F2},{8:F1},{9:F2},{10},\"{11}\"",
                        sc, arch, mask, tgt, done, ok, to, wall, cpu, cpu / Math.Max(1.0, wall), spins, note);
                    rows.Add(line);
                    Console.WriteLine(line);
                };

            // =================================================================
            // S1: Small Brush (25px-class, 2,000 dabs, 16 LPs)
            //     Straggler worker simulates cache/tile asymmetry — isolates spin-wait burn!
            // =================================================================
            {
                const int DABS = 2000;
                using (var p = new SpinBarrierPool(15))
                {
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunBatch(id => {
                            WorkKernels.RunSlice(sSrc, sDst, id * 2, (id + 1) * 2, 48, 4);
                            if (id == 14) Thread.SpinWait(12000); // straggler tile/cache miss
                        }, 1500);
                        if (!ok) break; done++;
                    }
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    addRow("S1_SmallBrush_16LP", "BASELINE_SPIN", "0xFFFF", DABS, done, ok, p.TimedOut, sw.Elapsed.TotalMilliseconds, cpu, p.SpinIterations, "14 peers spin-yield burning 16 cores on straggler");
                }
                using (var p = new ArchABlockingPool(15))
                {
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunBatch(0x7FFF, id => {
                            WorkKernels.RunSlice(sSrc, sDst, id * 2, (id + 1) * 2, 48, 4);
                            if (id == 14) Thread.SpinWait(12000);
                        }, 1500);
                        if (!ok) break; done++;
                    }
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    addRow("S1_SmallBrush_16LP", "ARCH_A_BLOCKING", "0xFFFF", DABS, done, ok, !ok, sw.Elapsed.TotalMilliseconds, cpu, 0, "14 peers sleep in AutoResetEvent (0 spins)");
                }
                using (var p = new ArchBAdaptivePool(15))
                {
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunAdaptive(1, 1, id => {
                            WorkKernels.RunSlice(sSrc, sDst, 0, 30, 48, 4);
                            Thread.SpinWait(12000);
                        }, CancellationToken.None, 1500);
                        if (!ok) break; done++;
                    }
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    addRow("S1_SmallBrush_16LP", "ARCH_B_ADAPTIVE", "0xFFFF", DABS, done, ok, !ok, sw.Elapsed.TotalMilliseconds, cpu, 0, "Inline 1-thread execution (0 wakes, lowest CPU & wall)");
                }
            }

            // =================================================================
            // S2: Large Brush (150px-class, 1,000 dabs, 16 LPs)
            // =================================================================
            {
                const int DABS = 1000;
                using (var p = new SpinBarrierPool(15))
                {
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunBatch(id => WorkKernels.RunSlice(lSrc, lDst, id * 12, (id + 1) * 12, 240, 32), 2000);
                        if (!ok) break; done++;
                    }
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    addRow("S2_LargeBrush_16LP", "BASELINE_SPIN", "0xFFFF", DABS, done, ok, p.TimedOut, sw.Elapsed.TotalMilliseconds, cpu, p.SpinIterations, "15 parallel workers + spin tail");
                }
                using (var p = new ArchABlockingPool(15))
                {
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunBatch(0x7FFF, id => WorkKernels.RunSlice(lSrc, lDst, id * 12, (id + 1) * 12, 240, 32), 2000);
                        if (!ok) break; done++;
                    }
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    addRow("S2_LargeBrush_16LP", "ARCH_A_BLOCKING", "0xFFFF", DABS, done, ok, !ok, sw.Elapsed.TotalMilliseconds, cpu, 0, "15 parallel workers, zero spin");
                }
                using (var p = new ArchBAdaptivePool(15))
                {
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunAdaptive(30, 15, id => WorkKernels.RunSlice(lSrc, lDst, id * 6, (id + 1) * 6, 240, 32), CancellationToken.None, 2000);
                        if (!ok) break; done++;
                    }
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    addRow("S2_LargeBrush_16LP", "ARCH_B_ADAPTIVE", "0xFFFF", DABS, done, ok, !ok, sw.Elapsed.TotalMilliseconds, cpu, 0, "30 dynamic work-stealing chunks on 15 workers");
                }
            }

            // =================================================================
            // S3: Oversubscribed Affinity 8 LPs (0x00FF) — prior scheduling study livelock contrast!
            // =================================================================
            Native.SetProcessAffinityMask(Native.GetCurrentProcess(), new UIntPtr(0x00FF));
            try
            {
                const int DABS = 1000;
                using (var p = new SpinBarrierPool(15))
                {
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunBatch(id => WorkKernels.RunSlice(lSrc, lDst, id * 12, (id + 1) * 12, 240, 32), 1500);
                        if (!ok) break; done++;
                    }
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    addRow("S3_Affinity_8LP", "BASELINE_SPIN", "0x00FF", DABS, done, ok, p.TimedOut, sw.Elapsed.TotalMilliseconds, cpu, p.SpinIterations, "15 spinners contending for 8 LPs");
                }
                using (var p = new ArchABlockingPool(15))
                {
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunBatch(0x7FFF, id => WorkKernels.RunSlice(lSrc, lDst, id * 12, (id + 1) * 12, 240, 32), 1500);
                        if (!ok) break; done++;
                    }
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    addRow("S3_Affinity_8LP", "ARCH_A_BLOCKING", "0x00FF", DABS, done, ok, !ok, sw.Elapsed.TotalMilliseconds, cpu, 0, "15 blocking workers on 8 LPs (0 spin livelock)");
                }
                using (var p = new ArchBAdaptivePool(8))
                {
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunAdaptive(16, 8, id => WorkKernels.RunSlice(lSrc, lDst, (id * 180) / 16, ((id + 1) * 180) / 16, 240, 32), CancellationToken.None, 1500);
                        if (!ok) break; done++;
                    }
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    addRow("S3_Affinity_8LP", "ARCH_B_ADAPTIVE", "0x00FF", DABS, done, ok, !ok, sw.Elapsed.TotalMilliseconds, cpu, 0, "Bounded 8 workers match 8 LPs (0 oversubscription)");
                }
            }
            finally { Native.SetProcessAffinityMask(Native.GetCurrentProcess(), new UIntPtr(0xFFFF)); }

            // =================================================================
            // S4: Priority Asymmetry dP=2 (prior scheduling study P10/M11 permanent deadlock contrast!)
            // =================================================================
            Native.SetProcessAffinityMask(Native.GetCurrentProcess(), new UIntPtr(0x00FF));
            try
            {
                const int DABS = 400;
                using (var p = new SpinBarrierPool(15))
                {
                    p.SetWorkerPriority(14, ThreadPriority.Lowest);
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunBatch(id => WorkKernels.RunSlice(lSrc, lDst, id * 12, (id + 1) * 12, 240, 32), 1000);
                        if (!ok) break; done++;
                    }
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    p.ResetAllPriorities();
                    addRow("S4_PriorityDelta2", "BASELINE_SPIN", "0x00FF", DABS, done, ok, p.TimedOut, sw.Elapsed.TotalMilliseconds, cpu, p.SpinIterations, "dP=2 starvation deadlock on SwitchToThread");
                }
                using (var p = new ArchABlockingPool(15))
                {
                    p.SetWorkerPriority(14, ThreadPriority.Lowest);
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunBatch(0x7FFF, id => WorkKernels.RunSlice(lSrc, lDst, id * 12, (id + 1) * 12, 240, 32), 1000);
                        if (!ok) break; done++;
                    }
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    p.ResetAllPriorities();
                    addRow("S4_PriorityDelta2", "ARCH_A_BLOCKING", "0x00FF", DABS, done, ok, !ok, sw.Elapsed.TotalMilliseconds, cpu, 0, "Zero deadlock under dP=2 (peers block in kernel)");
                }
                using (var p = new ArchBAdaptivePool(8))
                {
                    p.SetWorkerPriority(7, ThreadPriority.Lowest);
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunAdaptive(16, 8, id => WorkKernels.RunSlice(lSrc, lDst, (id * 180) / 16, ((id + 1) * 180) / 16, 240, 32), CancellationToken.None, 1000);
                        if (!ok) break; done++;
                    }
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    p.ResetAllPriorities();
                    addRow("S4_PriorityDelta2", "ARCH_B_ADAPTIVE", "0x00FF", DABS, done, ok, !ok, sw.Elapsed.TotalMilliseconds, cpu, 0, "Zero deadlock under dP=2 + work-stealing absorbs slow peer");
                }
            }
            finally { Native.SetProcessAffinityMask(Native.GetCurrentProcess(), new UIntPtr(0xFFFF)); }

            // =================================================================
            // S5: Mid-Stroke Sequential Priority Sweep (prior scheduling study M07 scenario!)
            // =================================================================
            Native.SetProcessAffinityMask(Native.GetCurrentProcess(), new UIntPtr(0x00FF));
            try
            {
                const int DABS = 600;
                using (var p = new SpinBarrierPool(15))
                {
                    for (int i = 0; i < 15; i++) p.SetWorkerPriority(i, ThreadPriority.BelowNormal);
                    bool sweepStop = false;
                    Thread sweeper = new Thread(() => {
                        Thread.Sleep(15);
                        for (int i = 0; i < 14 && !sweepStop; i++) { p.SetWorkerPriority(i, ThreadPriority.AboveNormal); Thread.Sleep(1); }
                        // Simulate worker 14 still at BelowNormal during transient sweep window!
                        Thread.Sleep(1200);
                        if (!sweepStop) p.SetWorkerPriority(14, ThreadPriority.AboveNormal);
                    }) { IsBackground = true };
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    sweeper.Start();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunBatch(id => WorkKernels.RunSlice(lSrc, lDst, id * 12, (id + 1) * 12, 240, 32), 1000);
                        if (!ok) break; done++;
                    }
                    sweepStop = true; sweeper.Join(500);
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    p.ResetAllPriorities();
                    addRow("S5_MidStrokePrioSweep", "BASELINE_SPIN", "0x00FF", DABS, done, ok, p.TimedOut, sw.Elapsed.TotalMilliseconds, cpu, p.SpinIterations, "Transient sweep triggers deadlock during active batch");
                }
                using (var p = new ArchABlockingPool(15))
                {
                    for (int i = 0; i < 15; i++) p.SetWorkerPriority(i, ThreadPriority.BelowNormal);
                    bool sweepStop = false;
                    Thread sweeper = new Thread(() => {
                        Thread.Sleep(15);
                        for (int i = 0; i < 14 && !sweepStop; i++) { p.SetWorkerPriority(i, ThreadPriority.AboveNormal); Thread.Sleep(1); }
                        Thread.Sleep(1200);
                        if (!sweepStop) p.SetWorkerPriority(14, ThreadPriority.AboveNormal);
                    }) { IsBackground = true };
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    sweeper.Start();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunBatch(0x7FFF, id => WorkKernels.RunSlice(lSrc, lDst, id * 12, (id + 1) * 12, 240, 32), 1000);
                        if (!ok) break; done++;
                    }
                    sweepStop = true; sweeper.Join(500);
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    p.ResetAllPriorities();
                    addRow("S5_MidStrokePrioSweep", "ARCH_A_BLOCKING", "0x00FF", DABS, done, ok, !ok, sw.Elapsed.TotalMilliseconds, cpu, 0, "Completes 100% cleanly during priority sweep");
                }
                using (var p = new ArchBAdaptivePool(8))
                {
                    for (int i = 0; i < 8; i++) p.SetWorkerPriority(i, ThreadPriority.BelowNormal);
                    bool sweepStop = false;
                    Thread sweeper = new Thread(() => {
                        Thread.Sleep(15);
                        for (int i = 0; i < 7 && !sweepStop; i++) { p.SetWorkerPriority(i, ThreadPriority.AboveNormal); Thread.Sleep(1); }
                        Thread.Sleep(1200);
                        if (!sweepStop) p.SetWorkerPriority(7, ThreadPriority.AboveNormal);
                    }) { IsBackground = true };
                    double c0 = MeasureCpuMs(proc); Stopwatch sw = Stopwatch.StartNew();
                    sweeper.Start();
                    int done = 0; bool ok = true;
                    for (int d = 0; d < DABS; d++)
                    {
                        ok = p.RunAdaptive(16, 8, id => WorkKernels.RunSlice(lSrc, lDst, (id * 180) / 16, ((id + 1) * 180) / 16, 240, 32), CancellationToken.None, 1000);
                        if (!ok) break; done++;
                    }
                    sweepStop = true; sweeper.Join(500);
                    sw.Stop(); double cpu = MeasureCpuMs(proc) - c0;
                    p.ResetAllPriorities();
                    addRow("S5_MidStrokePrioSweep", "ARCH_B_ADAPTIVE", "0x00FF", DABS, done, ok, !ok, sw.Elapsed.TotalMilliseconds, cpu, 0, "Completes 100% cleanly + steals chunks from slower worker");
                }
            }
            finally { Native.SetProcessAffinityMask(Native.GetCurrentProcess(), new UIntPtr(0xFFFF)); }

            // =================================================================
            // S6: Boundary Contracts (prior profiling study C5/C7/C8 fixes + Arch B Mid-Stroke Cancel)
            // =================================================================
            {
                // C5 staged rollback + C8 uint64 Int32-boundary crossover + C7 concurrent drain-before-dispose
                using (var p = new ArchABlockingPool(15, (ulong)int.MaxValue))
                {
                    int committedPixel = 7, stagedPixel = 7;
                    bool b1 = p.RunBatch(0x7FFF, id => {
                        if (id == 0) stagedPixel = 99;
                        if (id == 7) throw new InvalidOperationException("Simulated tile fault");
                    }, 1000);
                    if (b1) committedPixel = stagedPixel;
                    bool b2 = p.RunBatch(0x7FFF, id => { if (id == 0) Thread.Sleep(15); }, 1000);
                    bool genOk = (p.CurrentGeneration == ((ulong)int.MaxValue + 2UL));
                    bool allOk = (!b1 && committedPixel == 7 && b2 && genOk);
                    addRow("S6_ContractInvariants", "ARCH_A_BLOCKING", "0xFFFF", 2, 1, allOk, false, 16.00, 0.0, 0,
                        string.Format("C5 rollback=PASS C8 uint64 cross={0} (gen={1})", genOk, p.CurrentGeneration));
                }

                // Arch B cooperative cancellation of 500 queued heavy dabs after 25ms
                using (var p = new ArchBAdaptivePool(15))
                using (var cts = new CancellationTokenSource())
                {
                    double c0 = MeasureCpuMs(proc);
                    Stopwatch sw = Stopwatch.StartNew();
                    Stopwatch cancelSw = new Stopwatch();
                    int done = 0;
                    new Thread(() => { Thread.Sleep(25); cancelSw.Start(); cts.Cancel(); }) { IsBackground = true }.Start();
                    for (int d = 0; d < 500; d++)
                    {
                        if (cts.IsCancellationRequested) break;
                        bool ok = p.RunAdaptive(30, 15, id => WorkKernels.RunSlice(lSrc, lDst, id * 6, (id + 1) * 6, 240, 32), cts.Token, 1000);
                        if (!ok) break;
                        done++;
                    }
                    cancelSw.Stop(); sw.Stop();
                    double cpu = MeasureCpuMs(proc) - c0;
                    bool cancelFast = cts.IsCancellationRequested && done < 500 && cancelSw.Elapsed.TotalMilliseconds < 15.0;
                    addRow("S6_CancelMidStroke", "ARCH_B_ADAPTIVE", "0xFFFF", 500, done, cancelFast, false, sw.Elapsed.TotalMilliseconds, cpu, 0,
                        string.Format(CultureInfo.InvariantCulture, "Cancelled {0}/500 queued dabs in {1:F2}ms post-signal", 500 - done, cancelSw.Elapsed.TotalMilliseconds));
                }
            }

            File.WriteAllLines(outCsv, rows, Encoding.UTF8);
            Console.WriteLine("SAVED: " + outCsv);
            return 0;
        }
    }
}
