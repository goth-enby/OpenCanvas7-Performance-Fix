# Executive Research Summary

**Maintainer:** `goth-enby`  
**Target Studied:** Unmodified retail `openCanvas 7.0.25` (64-bit Windows, `SHA-256: 07BD946D53368C103090F1CF49C710E1DBCF2C228C3C629AE9AF113A45F14FFC`)  
**Reference Test System:** 8-core / 16-thread Windows 11 x64 (`AMD Ryzen 9 6900HX`, `AMD Radeon 680M`, `WDDM 3.2`, `High performance` power plan)  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

---

## 1. Evidence-Boundary Key

Throughout this research collection, every claim is explicitly tagged into one of five categories so live observations are never conflated with independent models or projected vendor fixes:

1. **`[Live oC7.exe]`** — Direct zero-drop measurements on unmodified retail `openCanvas 7.0.25`.
2. **`[Independent CPU Model]`** — Standalone clean-room C# synchronization experiments containing zero openCanvas code.
3. **`[Independent GPU Prototype]`** — Standalone clean-room Direct3D 11 Gaussian blur benchmark containing zero openCanvas code (no equivalence to openCanvas's proprietary Blur brush is claimed).
4. **`[Hypothetical Repair]`** — Projected outcomes of conceptual source-level repairs; **not tested or verified inside openCanvas**.
5. **`[Unverified Proprietary Requirement]`** — Internal contracts (such as `.oe7` deterministic event replay, internal allocator ownership, and full worker-pool caller coverage) that cannot be verified without vendor source access.

*Explicit non-claims:* The underlying openCanvas brush engine has **not** been repaired; live hangs in openCanvas have **not** been eliminated; `.oe7` replay compatibility has **not** been established; and standalone clean-room CPU/GPU prototype speedups have **not** been achieved inside openCanvas.

---

## 2. Visual Overview of Key Verified Measurements (`[Live oC7.exe]`)

![openCanvas 7.0.25 Verified Blur CPU, Effect Scaling, and Multitasking Trade-Offs](images/blur_cpu_and_effect_chart.svg)

---

## 3. Core Findings at a Glance

### 3.1 What Causes the Performance Problem (`[Live oC7.exe]`)
- **Fixed 15-Worker CPU Saturation:** During continuous Blur strokes on the 16-LP reference host, `openCanvas 7.0.25` runs **15 active worker threads** (`77–90%` total machine CPU) regardless of brush size or layer emptiness. By contrast, a `150 px` Pen stroke uses only `3.75–3.85%` CPU with `0 ms` post-release lag.
- **Two Distinct Bottleneck Regimes:**
  - **Small Blur (`25 px`, `Effect 100`):** `89.82%` Draw CPU, **`72.2–73.0%` of CPU samples inside `ntoskrnl.exe`** (kernel worker-thread waiting/yielding rather than pixel math), `1,695 ms` post-release decay.
  - **Large Blur (`150–300 px`, `Effect 100`):** `86.3–89.6%` Draw CPU, shifting to **`75.5–84.6%` inside `oC7.exe`** (heavy CPU blur pixel computation), with `1,068–2,371 ms` post-release backlog.
- **No Empty-Layer Short-Circuit:** Blurring a completely empty transparent layer (`89.55%` CPU, `2,178 ms` decay at `150 px E100`) consumes virtually the same work as blurring painted strokes.
- **100% CPU Brush Compute & Win32 GDI Presentation:** Zero Direct3D 11, DXGI, OpenGL, OpenCL, or Vulkan execution (`0.00%` hardware GPU, `0.00 MB` VRAM). Windows DWM already composites GDI redirection surfaces on hardware at `< 5%` GPU and `< 0.65%` host CPU.
- **Severe Scheduling Fragility:** Restricting CPU affinity below 15 logical processors, creating thread-priority asymmetry ($\Delta P = 2$), or changing process priority (`SetPriorityClass`) mid-stroke can cause an **unrecoverable application hang**.

### 3.2 What Actually Helps Today Without Modifying openCanvas (`[Live oC7.exe]`)

| Mitigation | Verified Impact | Honest Trade-Off | Status |
|---|---|---|---|
| **Lower Blur `Effect` (`100 -> 50 -> 25 -> 10`)** | **`-13.8%` to `-33.7%` Window CPU** and **`-28.1%` to `-82.5%` post-release decay** at `150 px` | Softer per-pass blur strength (requires adjusting workflow) | **Only verified CPU workload reduction** |
| **Launch at `Below Normal` Priority (`0xFFFF` Full Affinity)** | **`-79%` to `-81%` median foreground `work p95`** latency for concurrent desktop apps (`-34.7%` wake latency) | **Zero CPU reduction**; **`+15–19%` longer post-release Blur decay**; yields cleanly to active `Normal` background tasks | **Conditional multitasking mitigation** |
| **Performance Companion (`v0.2.0-rc2`, Mitigation Utility)** | Automates safe pre-init launch profiles, verifies full affinity & `7.0.25` SHA-256, exports read-only hang diagnostics at **`0.03998%`** 5-minute CPU | Does not fix internal Blur saturation; `13` manual verification items (`M01`–`M13`) remain `PENDING` | **`CONDITIONALLY READY` (Not Yet Published)** |

### 3.3 What Was Investigated and Rejected

Every other external OS lever was tested and rejected based on empirical evidence:
- **Reduced Processor Affinity (`< 15` LPs on 16-LP host):** `14–21×` Pen CPU regression, `4.6–6.3 s` ghosting, permanent hang at `14` LPs.
- **Windows EcoQoS, Job Objects, and Asymmetric UI/Worker Priority:** Ineffective or regressive; $\Delta P = 2$ worker asymmetry caused permanent hangs.
- **Dynamic Runtime Priority Switching (Mid-Stroke or Idle-Gated):** Mid-stroke `SetPriorityClass` triggered a permanent hang; idle-gated user-mode switching hit irreducible `53–100%` TOCTOU race collisions in synthetic boundary tests.
- **External Windows GPU Overrides & Per-Stamp GPU Round-Trip Hybrids:** External Windows GPU settings cannot affect a pure GDI/CPU app; standalone clean-room D3D11 benchmarks showed per-stamp CPU↔GPU readbacks (`GPU_ROUNDTRIP`) *regress* `3.9–6.3×` at `25 px` even on unified memory.

### 3.4 Authorized Upstream & Long-Term Research Directions (`[Hypothetical Repair]`)
- **Maintenance Update Candidate (Vendor Source Required):** **Light Architecture B** — replacing busy-yield waiting with OS blocking waits, `uint64` generation tracking, adaptive bounded worker dispatch (1-thread inline execution for small brushes), cooperative cancellation, and empty-tile early-out. *(Independent clean-room `SyncArchModel` showed `-94.2%` modeled small-brush CPU and `0` spins; not verified inside openCanvas.)*
- **Next-Generation Architecture Direction (`[Independent GPU Prototype]`):** **Architecture D** — a fully **VRAM-resident tiled GPU canvas** with DXGI flip presentation. *(Clean-room D3D11 prototype achieved `12.2–17.1×` over `CPU_16T` with `>99%` CPU offload; not achieved inside openCanvas.)*
