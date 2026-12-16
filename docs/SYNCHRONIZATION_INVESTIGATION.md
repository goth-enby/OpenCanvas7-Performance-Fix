# Synchronization Investigation

**Maintainer:** `goth-enby`  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

> **Evidence Boundary:** Section 1 reports direct observations on unmodified retail `openCanvas 7.0.25` (**`[Live oC7.exe]`**). Section 2 reports results from a completely separate clean-room C# synchronization model (**`[Independent CPU Model]`**) containing zero openCanvas code. Neither section proves exact proprietary source code or claims that live openCanvas hangs have been eliminated.

---

## 1. Observed Worker-Pool & Hang Behavior (`[Live oC7.exe]`)

### 1.1 Fixed Worker Allocation
External ETW thread-activity and processor-affinity experiments on the 8-core / 16-thread reference system (`AMD Ryzen 9 6900HX`, uniform SMT pairs) established:
- `openCanvas 7.0.25` creates and activates **`15` worker threads** alongside `1` main UI thread (`N_LP - 1` on the 16-LP reference host).
- Worker count remained **fixed at `15`** whether full affinity (`0xFFFF`) or reduced launch-time/runtime affinity (`14`, `12`, `8`, or `4` logical processors) was applied. Worker allocation is **not dynamically adaptive** to reduced affinity masks.
- During small Blur strokes (`25 px E100`), `72.2–73.0%` of total sampled CPU time occurred inside `ntoskrnl.exe` rather than `oC7.exe` pixel routines, consistent with high-frequency kernel-yielding busy-wait behavior across all `15` workers.

### 1.2 Four Reproducible Unrecoverable Hangs (`[Live oC7.exe]`)
Across controlled disposable-canvas experiments, **four isolated runs** entered an **unrecoverable application freeze** (100% UI lockup, `WM_NULL` timeout, all `15` workers spinning at `~90%` host CPU):

| Trigger Condition | Observed Outcome (`[Live oC7.exe]`) | External Parameter Restoration Effective? |
|---|---|---|
| **Reduced Processor Affinity (`14` LPs, `0x3FFF`)** | Permanent freeze during Blur stroke (`M02`); `< 15` LPs forces `15` active spinning workers to contend for `<= 14` CPUs | **No** — restoring `0xFFFF` externally did not break the hang |
| **Asymmetric Worker Thread Priority ($\Delta P = 2$, `ASYM_LOW` / `ASYM_UIAN_WBN`)** | Permanent freeze (`P10`, `M11`) when UI and worker priorities differed by `2` priority levels | **No** — restoring uniform priorities did not break the hang |
| **Runtime `SetPriorityClass(BelowNormal -> Normal)` Mid-Stroke** | Permanent freeze (`M07`) even though the API call is symmetric at the process level, because Windows updates threads sequentially (`nt!PsSetProcessPriorityByClass`), creating a transient $\Delta P = 2$ gap between already-promoted and not-yet-promoted workers | **No** — restoring priority did not break the hang; only terminating the disposable test instance recovered the host |

**Operational Conclusion:** Once a scheduling-induced worker hang occurs in `openCanvas 7.0.25`, external priority or affinity restoration is **not** a reliable recovery mechanism. Prevention (maintaining full system affinity and avoiding all runtime priority mutations) is mandatory.

---

## 2. Independent Clean-Room Synchronization Model (`[Independent CPU Model]` — NOT openCanvas)

To evaluate conceptual synchronization designs safely without touching `oC7.exe`, a standalone clean-room C# harness (`SyncArchModel.exe`, zero openCanvas code) compared three conceptual designs across `6` synthetic stress scenarios:

- **`BASELINE_SPIN`:** 15 fixed workers using busy-yield waiting (`Thread.Yield` / spin barrier).
- **`ARCH_A` (Minimal Blocking Repair):** 15 fixed workers using private unnamed per-worker blocking `AutoResetEvent`s, `uint64` generation counters (eliminating 32-bit rollover), and staged fault rollback.
- **`ARCH_B` (Adaptive Bounded Pool):** Adaptive concurrency bounded to permitted logical processors + lock-free work stealing + 1-thread inline execution for small dabs + cooperative cancellation.

### Summary of Clean-Room Model Results (`[Independent CPU Model]`)

| Synthetic Scenario | `BASELINE_SPIN` | `ARCH_A` (Blocking) | `ARCH_B` (Adaptive) |
|---|---|---|---|
| **S1 — Small Brush (`2,000` dabs, 16 LPs)** | `2,156.3 ms` CPU (`4.88M` spins), `144.6 ms` wall | `343.8 ms` CPU (**`-84.1%`**, `0` spins), `201.3 ms` wall | **`125.0 ms` CPU (`-94.2%`, `0` spins), `137.6 ms` wall** |
| **S2 — Large Brush (`1,000` dabs, 16 LPs)** | Heavy compute + spin overhead | `-10.3%` wall, `0` spins | `-10.7%` wall, `0` spins |
| **S4 — Priority Asymmetry Stress ($\Delta P = 2$)** | **DEADLOCK / TIMEOUT (`0 / 400` completed, `4.87M` spins)** | **`PASS` (`400 / 400`, `0` spins)** | **`PASS` (`400 / 400`, `0` spins)** |
| **S5 — Mid-Stroke Priority Sweep Stress** | **DEADLOCK / TIMEOUT (`422 / 600` completed, `4.94M` spins)** | **`PASS` (`600 / 600`, `0` spins)** | **`PASS` (`600 / 600`, `0` spins)** |
| **S6 — Cancellation & Rollback Invariants** | No cooperative cancel | Verified staged rollback & `uint64` crossover (`2,147,483,649`) | Halted `336 / 500` queued dabs in **`0.29 ms`** |

*Evidence Reminder:* These measurements apply solely to the standalone clean-room `SyncArchModel.exe` prototype. They motivate upstream vendor evaluation of blocking adaptive designs (**Light Architecture B**), but do **not** prove identical performance or `.oe7` replay compatibility inside `openCanvas 7.0.25`.
