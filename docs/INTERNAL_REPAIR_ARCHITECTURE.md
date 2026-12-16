# Proposed Internal Repair Architectures (`[Hypothetical Internal Repair Outcome]`)

**Maintainer:** `goth-enby`  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

> **Governance & Evidence Notice:** Every architecture below is a **conceptual source-level engineering design** requiring **PGN Inc. (portalgraphics) source access, build authority, and vendor-side validation**. Internal binary modification or injection into retail `openCanvas 7.0.25` remains permanently **`NO-GO`**. Projected benefits are **`[Hypothetical Repair]`** outcomes grounded in independent clean-room experiments and have **not** been tested inside openCanvas.

---

## 1. Comparative Architecture Matrix

| Dimension | Architecture A: Minimal Synchronization Repair | Architecture B: Light Adaptive CPU Worker Pool *(Recommended Maintenance Candidate)* | Architecture C: Hybrid CPU Canvas + Per-Stamp GPU Compute | Architecture D: VRAM-Resident Tiled GPU Canvas *(Recommended Next-Gen / Clean-Room Direction)* |
|---|---|---|---|---|
| **Core Mechanism** | Keep existing fixed worker layout; replace busy-yield polling with private OS blocking waits + `uint64` generation + staged rollback | Upgrade Arch A with adaptive concurrency bounded to permitted LPs, inline 1-thread dispatch for small dabs, work stealing, cooperative cancellation, and empty-tile early-out | Keep CPU canvas/GDI presentation; upload/compute/readback dirty stamp regions per stroke | Keep sparse tiled layers (`256×256` tiles + LRU eviction) persistently in VRAM; batched GPU compute stamps + DXGI flip-model presentation |
| **Small-Brush Spin Overhead (`[Hypothetical Repair]`)** | Major reduction (`SyncArchModel`: `-84.1%` modeled CPU, `0` spins) | Best CPU reduction & latency (`SyncArchModel`: `-94.2%` modeled CPU, faster wall time via inline dispatch) | **Regresses `3.9–6.3×` at `25 px`** (`GpuBrushBench` `GPU_ROUNDTRIP` stalls) | Massive CPU offload (`>99%` modeled offload in `GPU_RESIDENT`) |
| **Large-Brush Compute (`150–300 px`)** | Minimal compute reduction (preserves exact pixel math) | Moderate reduction via empty-tile skip + contiguous patch buffering; preserves CPU pixel math | Modest/fragile gain; high sync overhead | **`12.2–17.1×` over `CPU_16T`** in clean-room prototype (`58.6–92.7×` vs `1T`) |
| **Deadlock / Scheduling Resilience** | Eliminates busy-wait priority-inversion hang class in model (`100%` `S4`/`S5` pass) | Eliminates hang class + adapts safely across 4–64+ LPs, hybrid P+E CPUs, and restricted affinity | Retains CPU sync complexity + adds GPU fence complexity | Eliminates CPU worker spin-wait architecture entirely |
| **`.oe7` Replay & Pixel Parity Risk (`[Unverified Proprietary Requirement]`)** | Lowest risk (preserves existing CPU arithmetic) | Low–moderate risk (preserves CPU arithmetic; requires auditing cancellation/empty-tile boundaries) | High risk (CPU↔GPU floating-point/rounding divergence) | Very high risk for legacy `.oe7` replay; suited to a new major version or independent engine |
| **Implementation Complexity** | Low | Low–Moderate | High (worst benefit-to-complexity ratio) | High (full renderer, undo tile snapshots, VRAM budget manager) |
| **Recommendation** | Viable fallback if minimal diff is mandatory | **#1 Recommended Vendor Maintenance Candidate** | **REJECTED** | **#1 Recommended Next-Gen / Clean-Room Architecture** |

---

## 2. Recommended Maintenance Candidate Details — Light Architecture B (`[Hypothetical Repair]`)

For an authorized maintenance update to `openCanvas 7`, **Light Architecture B** offers the strongest balance of risk control and user-visible improvement:
1. **True Blocking Worker Waits:** Replace busy-yielding spin loops with private unnamed per-worker auto-reset events (or `SleepConditionVariableSRW` / `WaitOnAddress`), paired with a monotonic `uint64` generation counter and drain-before-destroy shutdown.
2. **Adaptive Bounded Concurrency:** Size active workers dynamically against actual permitted logical processors (respecting `GetProcessAffinityMask` / `GetActiveProcessorCount`) and execute small brush dabs inline on `1` thread when work falls below the parallelization threshold—eliminating wake latency and oversubscription hangs on both low-core and hybrid P/E CPUs.
3. **Cooperative Stroke Cancellation:** Allow pending queued dabs to check an atomic cancellation token when a stroke aborts or undo is triggered (`0.29 ms` modeled stop latency in `SyncArchModel`).
4. **Empty Transparent-Tile Short-Circuit:** Skip Blur evaluation on unallocated or fully zero-alpha tiles (eliminating the verified `89.55%` CPU burn on empty transparent layers).

---

## 3. Unverified Proprietary Requirements (`[Unverified Proprietary Requirement]`)

Before any vendor-side repair could ship, PGN engineers with full source access would need to verify:
- Complete inventory of every caller sharing the internal worker pool (beyond observed Blur, Pen, stroke mipmaps, and `EndStroke`).
- Memory-allocator (e.g., FastMM) thread ownership and structured exception handling across worker scopes.
- Bit-exact rendering parity and **deterministic `.oe7` event-file replay compatibility** across regression test canvases.
- Multi-topology stress validation (`4–64` LPs, Intel hybrid P+E, reduced affinity, and mid-stroke priority transitions).
