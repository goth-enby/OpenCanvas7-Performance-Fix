# Rejected Scheduling, Affinity, QoS and Dynamic Switching Approaches

**Maintainer:** `goth-enby`  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

One of the highest-value outcomes of systematic engineering research is establishing **what does not work or actively causes harm**, so artists and developers avoid wasting effort on dead ends or risking unsaved artwork. Every approach documented below was empirically evaluated on unmodified `openCanvas 7.0.25` (`[Live oC7.exe]`) and/or clean-room boundary models (`[Independent Synthetic Model]`) and **formally rejected**.

---

## 1. Static Process Priority Extremes (`[Live oC7.exe]`)

| Configuration | Verdict | Empirical Evidence |
|---|---|---|
| **`Idle` Priority** | **`REGRESSION`** | Starved UI and brush workers, causing severe stroke-completion delays without reducing total CPU work. |
| **`Above Normal` Priority** | **`INEFFECTIVE`** | Produced zero meaningful drawing speedup while degrading concurrent desktop responsiveness. |
| **`High` / `Realtime` Priority** | **`EXCLUDED` (Safety Policy)** | Not activated on live hosts; saturating 15 busy-wait workers at `High`/`Realtime` risks starving Windows input, display, and tablet drivers. |

*(Only pre-initialization **`Below Normal` with full system affinity** achieved a verified **`CONDITIONAL`** multitasking benefit: `-79%` to `-81%` foreground `work p95` latency at `+15–19%` longer post-release Blur decay and zero CPU reduction.)*

---

## 2. Processor Affinity Restrictions (`[Live oC7.exe]`)

Host topology was verified via Windows APIs before selecting masks (`AMD Ryzen 9 6900HX`: `8` uniform physical cores / `16` logical processors, contiguous SMT sibling pairs `(2k, 2k+1)`, shared `16 MB` L3 cache `0xFFFF`). **All five reduced affinity masks failed severely:**

| Affinity Mask | Logical Processors | Result on `[Live oC7.exe]` | Verdict |
|---|---:|---|---|
| `0x3FFF` | `14` LPs | **Permanent unrecoverable application freeze (`M02`)** | **`REGRESSION` (REJECTED)** |
| `0x0FFF` | `12` LPs | `14–21×` Pen CPU regression, multi-second input ghosting (`4.6–6.3 s`) | **`REGRESSION` (REJECTED)** |
| `0x5555` | `8` LPs (1 LP/core) | Severe livelock, `14–21×` Pen CPU regression, multi-second ghosting | **`REGRESSION` (REJECTED)** |
| `0x00FF` | `8` LPs (4C/8T SMT) | Severe livelock and prolonged brush recovery delays | **`REGRESSION` (REJECTED)** |
| `0x0055` | `4` LPs (4C/4T) | Severe starvation and unacceptable responsiveness regression | **`REGRESSION` (REJECTED)** |

**Why Affinity Fails:** Because `openCanvas 7.0.25` keeps `15` fixed busy-waiting workers active regardless of the permitted mask, restricting logical processors below `15` guarantees worker oversubscription, preemption storms, and deadlock risk. Consequently, the Performance Companion **refuses to launch `oC7.exe`** (`exit=13`) if the companion itself inherited a restricted affinity mask.

---

## 3. Windows EcoQoS, Thread Priority Asymmetry & Job Objects (`[Live oC7.exe]` & Synthetic)

| Control Tested (at Full `0xFFFF` Affinity) | Measured Result | Verdict |
|---|---|---|
| **Process-Level & Worker-Level EcoQoS (`PROCESS_POWER_THROTTLING_EXECUTION_SPEED`)** | `<= 1.1%` CPU delta on uniform non-hybrid / `High performance` host; `+36%` more preemptions; worse foreground `work p95` | **`INEFFECTIVE` (REJECTED)** |
| **Asymmetric UI vs. Worker Priorities (`ASYM_BN`, $\Delta P = 1$)** | Regressed Blur `150 px` and sat `1` priority notch away from deadlock cliff | **`INEFFECTIVE` / UNSAFE (REJECTED)** |
| **Asymmetric UI vs. Worker Priorities (`ASYM_LOW` / `ASYM_UIAN_WBN`, $\Delta P = 2$)** | **Permanent unrecoverable freezes (`P10`, `M11`)** | **`REGRESSION` (REJECTED)** |
| **Job Object Soft Weight `W=3`** | No measurable benefit; irreversible process-to-job binding on older semantics | **`INEFFECTIVE` (REJECTED)** |
| **Job Object Soft Weight `W=1`** | `+96%` synthetic / `+12%` live CPU overhead and **`+401%` Blur 150 UI queue drain regression** | **`REGRESSION` (REJECTED)** |
| **Job Object Hard CPU Caps (`85%`–`50%`, synthetic only)** | `+12–21%` CPU overhead and `54–286 ms` scheduling stalls; deferred from live host as unsafe | **`REGRESSION` (REJECTED)** |

---

## 4. Dynamic Runtime Priority Switching & Idle-Gated Switching (`[Live oC7.exe]` & `[Independent Synthetic Model]`)

1. **Mid-Stroke / Mid-Decay Dynamic Priority Switching (`SAT_DEMOTE`, `WORKLOAD_RESTORE`, `COMBINED_HYST`):**
   - Strictly dominated by static `Below Normal` on responsiveness while introducing a **reproducible permanent hang (`M07`)** when `SetPriorityClass(BelowNormal -> Normal)` ran during active brush processing.
   - `FOCUS_AWARE` offered no advantage over static `Below Normal` while retaining runtime transition exposure.
2. **Idle-Gated User-Mode Switching (`GENUINE_IDLE` 500 ms Gate — `[Independent Synthetic Model]`):**
   - Clean-room TOCTOU boundary tests demonstrated irreducible race collisions between checking idle state and executing `SetPriorityClass`:
     - **`100%` collision rate** on new brush input arriving `0–12 ms` after idle check (`S1`, `3.61 ms` priority sweep), delayed post-stroke flushes (`S2`), and `510 ms` artist stippling cadences (`S3`, `4.10 ms` sweep).
     - **`53.3%` collision rate** under a `120 ms` observer stall (`S5`).
   - Additionally, an external companion cannot safely restore priority during active drawing if the companion exits or crashes.

**Final Policy:** Runtime `SetPriorityClass` is **permanently omitted** from `OC7Companion.exe` (verified `0` imports via PE metadata reflection). Only **pre-initialization `CreateProcessW` launch profiles** are retained.
