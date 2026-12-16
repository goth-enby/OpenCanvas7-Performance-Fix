# Negative Findings Register

**Maintainer:** `goth-enby`  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

Documenting disproven hypotheses, retracted contaminated claims, and deadlocking configurations prevents other artists and engineers from repeating failed experiments or risking unsaved artwork.

---

## 1. Consolidated Rejected Approaches & Negative Evidence

| # | Approach / Hypothesis | Evidence Source | Observed Negative Outcome | Status |
|---|---|---|---|---|
| **N01** | **`Below Normal` reduces total Blur CPU (`-9.3%`) or shortens post-release decay (`-23.6%`)** | `[Live oC7.exe]` Contamination Audit | Traced via cross-process ETW to concurrent background compilation in early runs. Isolated `AB/BA` retests proved **`Below Normal` does NOT reduce CPU** and **increases post-release decay by `+15.3%` to `+18.8%`**. | **RETRACTED** |
| **N02** | **Static `Idle` or `Above Normal` process priority** | `[Live oC7.exe]` | `Idle` severely regressed stroke completion; `Above Normal` gave zero Blur benefit while worsening system responsiveness. (`High`/`Realtime` excluded by safety policy.) | **REJECTED** |
| **N03** | **Processor affinity restrictions (`14`, `12`, `8`, or `4` LPs on 16-LP host)** | `[Live oC7.exe]` | Worker pool remained **fixed at `15`**; all five masks caused severe livelock (`14–21×` Pen CPU, `4.6–6.3 s` input ghosting) and a **permanent freeze at `14` LPs (`0x3FFF`)**. | **REJECTED** |
| **N04** | **Windows EcoQoS (`PROCESS_POWER_THROTTLING_EXECUTION_SPEED`)** | `[Live oC7.exe]` | `<= 1.1%` CPU delta on uniform non-hybrid host, `+36%` more preemptions, worse foreground `work p95`. | **REJECTED** |
| **N05** | **Asymmetric UI-vs-Worker thread priorities ($\Delta P = 1, 2$)** | `[Live oC7.exe]` | $\Delta P = 1$ regressed Blur `150 px`; $\Delta P = 2$ caused **permanent unrecoverable freezes** (`P10`, `M11`). | **REJECTED** |
| **N06** | **Job Object soft weights (`W=1, W=3`) & hard CPU caps (`85–50%`)** | `[Live oC7.exe]` & Synthetic | `W=3` ineffective; `W=1` added `+12%` live CPU & `+401%` Blur `150` UI drain; synthetic hard caps added `+12–21%` CPU & `54–286 ms` stalls; irreversible binding. | **REJECTED** |
| **N07** | **Dynamic runtime `SetPriorityClass` switching (mid-stroke / focus / workload)** | `[Live oC7.exe]` | Symmetric `SetPriorityClass(BelowNormal -> Normal)` mid-processing caused a **permanent freeze (`M07`)** due to Windows's sequential per-thread priority sweep; strictly dominated by static `Below Normal`. | **REJECTED** |
| **N08** | **Idle-gated runtime switching (`GENUINE_IDLE` 500 ms user-mode gate)** | `[Independent Synthetic Model]` | Irreducible user-mode TOCTOU race: **`100%` collisions** on `0–12 ms` new input (`S1`), delayed flushes (`S2`), and `510 ms` stippling (`S3`), plus `53.3%` on `120 ms` observer stalls (`S5`); unsafe on companion exit/crash. | **REJECTED** |
| **N09** | **External Windows GPU settings (`GpuPreference`, `SwapEffectUpgradeEnable`, MPO, HAGS, Power Plan)** | `[Live oC7.exe]` | `openCanvas 7.0.25` emits `0` D3D11/DXGI calls (`0.00%` HW GPU, `0.00 MB` VRAM); DWM already composites GDI at `< 5%` GPU; HAGS `AlwaysOff` on host; zero plugin SDK. | **INEFFECTIVE / BLOCKED** |
| **N10** | **Architecture C: Hybrid CPU canvas + per-stamp GPU readback (`GPU_ROUNDTRIP`)** | `[Independent GPU Prototype]` | Per-stamp upload/sync/readback stalls (`27.5–37.9 ms` / `128` stamps) regressed **`3.9–6.3×` at `25 px`** and **`5–6%` at `64 px`** vs. `CPU_16T`, even on a unified-memory APU. | **REJECTED** |
| **N11** | **External parameter restoration as hang recovery** | `[Live oC7.exe]` | Restoring full affinity (`0xFFFF`) or `Normal` priority externally did **not** break any of the four observed hangs (`M02`, `P10`, `M11`, `M07`). | **DISPROVEN** |
| **N12** | **Binary patching, DLL injection, or memory hooks against retail `oC7.exe`** | Governance & Safety Policy | Permanently out of scope due to legal, stability, `.oe7` replay, and user-artwork safety boundaries. | **NO-GO** |
