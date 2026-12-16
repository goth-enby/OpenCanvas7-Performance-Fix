# Sanitized Vendor Engineering Dossier (Public Reference Copy)

**Prepared by:** `goth-enby` (Independent Community Researcher)  
**Intended Engineering Audience:** PGN Inc. (portalgraphics) Engineering & Support  
**Target Software:** Unmodified retail `openCanvas 7.0.25` (64-bit Windows, `SHA-256: 07BD946D53368C103090F1CF49C710E1DBCF2C228C3C629AE9AF113A45F14FFC`)  
**Sanitization & Transmission Notice:** Contains **only** aggregate performance metrics, standard Windows Performance Recorder (`wpr.exe`) / PDH summaries, reproducible test steps, and clearly separated independent clean-room findings. Zero binaries, raw `.etl` traces, disassembly, extracted symbols, registry dumps, or activation files are included. **Not transmitted automatically.**  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

---

## Evidentiary Boundary Statement

This dossier strictly separates five evidentiary categories:
1. **`[Live oC7.exe]`** — Zero-drop measurements on unmodified retail `openCanvas 7.0.25`.
2. **`[Independent CPU Model]`** — Standalone clean-room C# synchronization harness (zero openCanvas code).
3. **`[Independent GPU Prototype]`** — Standalone clean-room Direct3D 11 Gaussian blur benchmark (zero openCanvas code; no equivalence to openCanvas's proprietary Blur brush is claimed).
4. **`[Hypothetical Vendor Outcome]`** — Projected effects of conceptual vendor-side source changes; not verified inside openCanvas.
5. **`[Unverified Proprietary Requirement]`** — Internal contracts (`.oe7` event-replay determinism, full worker-pool caller audit, allocator/exception ownership) verifiable only with vendor source access.

---

## 1. Executive Technical Summary

- **Observed Bottlenecks (`[Live oC7.exe]`):** On an 8-core / 16-thread Windows 11 laptop (`AMD Ryzen 9 6900HX`, `AMD Radeon 680M`, `WDDM 3.2`), continuous **Blur** strokes saturate **15 fixed worker threads** (`77–90%` total CPU):
  - Small Blur (`25 px E100`): `89.82%` Draw CPU, **`72.2–73.0%` of samples inside `ntoskrnl.exe`** (kernel waiting/yielding), `1,695 ms` post-release decay.
  - Large Blur (`150–300 px E100`): `86.3–89.6%` Draw CPU, **`75.5–84.6%` inside `oC7.exe`**, `1,068–2,371 ms` post-release backlog.
  - Empty transparent layer (`150 px E100`): `89.55%` Draw CPU, `2,178 ms` decay (no empty-tile short-circuit).
  - Control (`Pen 150 px`): `3.75–3.85%` Draw CPU, `0 ms` decay, `0` saturated workers.
- **Reproducible Scheduling Hangs (`[Live oC7.exe]`):** Worker count stays fixed at `15` regardless of processor affinity. Four isolated runs entered an **unrecoverable freeze** (`~90%` CPU spinning, `WM_NULL` timeout, unbreakable via external restoration): reduced affinity at `14` LPs (`0x3FFF`), worker priority asymmetry ($\Delta P = 2$), and symmetric runtime `SetPriorityClass(BelowNormal -> Normal)` mid-stroke.
- **Graphics Pipeline (`[Live oC7.exe]`):** `100%` CPU brush compute + Win32 GDI redirection into Windows DWM (`0` D3D11/DXGI calls, `0.00%` HW GPU, `0.00 MB` VRAM; `dwm.exe` uses `2.9–4.6%` GPU and `0.46–0.64%` CPU). Presentation is not a bottleneck, and external Windows graphics overrides have zero effect.
- **Exhaustion of External Mitigations (`[Live oC7.exe]`):** Across static priority, processor affinity, EcoQoS, Job Objects, thread priority, dynamic priority switching, idle-gated switching, and Windows graphics settings, only lowering Blur `Effect` reduces CPU work (`-33.7%` CPU, `-82.5%` decay at `E10`), and launching at pre-init `Below Normal` (`0xFFFF`) cuts foreground desktop latency (`work p95`) by `79–81%` at `+15–19%` longer post-release decay.

---

## 2. Core Verified Benchmark Tables (`[Live oC7.exe]`)

### 2.1 Brush Size, Layer & `Effect` Scaling (`Normal`, `0xFFFF`, Zero-Drop WPR)

| Configuration | Layer | Repeats | Draw CPU (% 16 LPs) | Window CPU (ms) | Post-Release Decay (ms) | `oC7.exe` % | `ntoskrnl.exe` % | Busy Workers |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Idle | T | `1` | `0.09%` | `234` | `0` | `34.6%` | `25.0%` | `0` |
| Pen `150 px` | P | `1` | `3.75–3.85%` | `1,172–2,422` | `0` | `23.5–25.3%` | `63.7–68.1%` | `0` |
| Blur `25 px E100` | P | `3` (med) | `89.82%` | `81,469` | `1,695` | `22.7%` | `72.2%` | `15` |
| Blur `150 px E10` | P | `1` | `76.93%` | `52,719` (`-33.7%`) | `310` (`-82.5%`) | `62.8%` | `34.0%` | `15` |
| Blur `150 px E25` | P | `1` | `80.75%` | `58,359` (`-26.6%`) | `554` (`-68.7%`) | `71.7%` | `25.2%` | `15` |
| Blur `150 px E50` | P | `1` | `85.24%` | `68,500` (`-13.8%`) | `1,271` (`-28.1%`) | `76.0%` | `20.9%` | `15` |
| Blur `150 px E100` | P | `1` (2 runs) | `86.29–89.0%` | `72,844–79,469` | `1,068–1,768` | `75.5–76.6%` | `20.0–21.3%` | `15` |
| Blur `150 px E100` | T | `1` | `89.55%` | `87,078` | `2,178` | `77.0%` | `19.5%` | `15` |
| Blur `300 px E100` | P | `3` (med) | `86.6%` | `87,422` | `2,371` | `84.6%` | `13.2%` | `15` |

### 2.2 Isolated Paired Priority Trials (`n=3` `AB/BA`, Painted `Blur 25 px E100`, `0xFFFF`)

| Priority Class | Window CPU Med (ms) | Post-Release Decay Med (ms) | UI Drain Med (ms) | Foreground Wake p95 Med (ms) | Foreground Work p95 Med (ms) |
|---|---:|---:|---:|---:|---:|
| `Normal` | `81,469` | `1,695` | `527.0` | `17.6` | `14.2` |
| `Below Normal` | `86,094` (`+5.7%`) | `2,014` (`+18.8%`) | `433.7` (`-17.7%`) | `11.5` (`-34.7%`) | **`2.7` (`-81.0%`)** |

*(Earlier contaminated preliminary claims of `-9.3%` CPU / `-23.6%` decay under `Below Normal` were formally audited and retracted.)*

---

## 3. Recommended Vendor-Side Engineering Directions

1. **Maintenance Release Candidate (`[Hypothetical Vendor Outcome]` — Light Architecture B):**
   - Replace worker busy-yield waiting with true OS blocking waits (private unnamed auto-reset events, `SleepConditionVariableSRW`, or `WaitOnAddress`) + monotonic `uint64` generation tracking + clean drain-before-destroy shutdown.
   - Bound active workers to actual permitted logical processors and dispatch small brush dabs inline on `1` thread (in independent clean-room `SyncArchModel`, this cut modeled small-brush CPU by `-94.2%`, eliminated spins, passed `100%` of priority-inversion stress tests, and stopped queued work in `0.29 ms`).
   - Add an empty/unallocated transparent-tile short-circuit and evaluate cooperative stroke cancellation.
   - Verify `[Unverified Proprietary Requirement]` targets internally: full worker-pool caller audit, allocator/exception safety, pixel parity, and deterministic `.oe7` replay.
2. **Future Major-Version Graphics Direction (`[Independent GPU Prototype]` — Architecture D):**
   - Avoid per-stamp CPU↔GPU readback hybrids (**Architecture C**, which regressed `3.9–6.3×` at `25 px` in clean-room D3D11 tests).
   - If GPU brush acceleration is pursued in a future generation, keep sparse tiled canvas layers persistently **VRAM-resident** with direct DXGI flip presentation (clean-room `GPU_RESIDENT` prototype achieved `12.2–17.1×` vs `CPU_16T` with `>99%` CPU offload on integrated Radeon 680M).

---

## 4. Governance & Non-Invasiveness Statement

Retail `openCanvas 7.0.25` has never been modified, patched, injected, or redistributed. All reproduction steps use built-in Windows `wpr.exe` and disposable canvases ([REPRODUCTION.md](REPRODUCTION.md)).
