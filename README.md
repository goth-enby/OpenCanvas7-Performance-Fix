# openCanvas 7 Performance Fix & Companion

> **Unofficial Community Project:** This is an independent personal community project developed and maintained by **goth-enby**. It is **not affiliated with, endorsed by, or supported by PGN Inc. (portalgraphics)** or the developers of openCanvas.
>
> **Current Release Status:** **No executable is publicly released yet.** The Performance Companion is currently undergoing validation and distribution auditing. Binary modification or patching of `openCanvas 7` is permanently **out of scope (NO-GO)**.

---

## Project Overview

**openCanvas 7 Performance Fix** is an independent, non-invasive engineering research project and companion utility investigating severe multi-core CPU saturation, post-stroke lag, and thread-synchronization instability observed when using the **Blur** brush in **openCanvas 7.0.25** (64-bit Windows).

Every finding in this project comes from read-only, zero-drop Windows Performance Recorder (WPR/ETW) profiling, controlled isolation testing, and clean-room standalone models—without modifying retail binaries, injecting code, altering drivers, or bypassing licensing.

---

## Motivation

Digital artists using openCanvas 7 on modern multi-core Windows 11 machines can experience heavy system slowdowns and multi-second brush lag when working with the Blur tool—even at small brush diameters and even on completely empty transparent layers—impacting both drawing responsiveness and concurrent desktop applications (such as music players, screen readers, streaming software, or reference viewers).

This project set out to:
1. Measure and identify the exact root causes using reproducible, zero-drop Windows profiling.
2. Evaluate every safe, non-invasive OS and workflow mitigation honestly—including documenting negative findings and unsafe deadlocks.
3. Build a lightweight, accessible, strictly read-only and launch-profile **Performance Companion** utility that helps artists mitigate foreground desktop contention safely without risking unsaved artwork.
4. Prepare a clear, sanitized technical dossier for PGN Inc. (portalgraphics) to support an authorized upstream fix.

---

## Identified Performance Problems (Observed on Unmodified openCanvas 7.0.25)

Measured on an 8-core / 16-thread Windows 11 reference system (`1080 × 1790 px` disposable canvas, unmodified retail `openCanvas 7.0.25`, zero dropped ETW events):

- **Severe Multi-Core CPU Saturation Across All Brush Sizes:** Continuous Blur strokes saturate **15 fixed worker threads** (`77–90%` of total machine CPU). Even a small **25 px** Blur stroke consumes **`~89.8%` Draw CPU**, with **`~72–73%` of CPU samples spent inside the Windows kernel (`ntoskrnl.exe`)** on worker-thread waiting rather than pixel math. By contrast, a **150 px Pen** stroke consumes `<4%` total CPU with `0 ms` post-stroke backlog.
- **Large-Brush Compute & Post-Stroke Backlog:** At `150–300 px` (`Effect 100`), CPU usage shifts into application blur computation (`76–85%` in `oC7.exe`), queueing **`~1.0–2.4 seconds`** of post-release CPU work after the pen/mouse lifts.
- **No Empty-Layer Short-Circuit:** Blurring an **empty transparent layer** consumes nearly identical CPU and decay time as blurring an opaque painted layer.
- **Synchronization Fragility & Reproducible Hangs Under External Scheduling Changes:** Because worker count remains fixed (`N_LP - 1` on the reference host) and workers wait via busy-yielding, externally restricting processor affinity below the active worker count, creating worker priority asymmetry ($\Delta P \ge 2$), or changing process priority (`SetPriorityClass`) during active brush processing can trigger an **unrecoverable application freeze** that cannot be broken externally.
- **100% CPU Brush Processing & GDI Presentation:** Non-invasive GPU/DWM ETW profiling confirmed `openCanvas 7.0.25` emits **`0` Direct3D 11 / DXGI calls** (`0.00%` hardware GPU utilization, `0.00 MB` VRAM) and presents via Win32 GDI redirection into Windows DWM (which already hardware-composites at `<5%` GPU and `<0.65%` host CPU).

---

## Research Programme Summary

Across a structured multi-stage non-invasive investigation, every documented external optimization avenue was evaluated:

| Investigation Area | Key Finding | Verdict |
|---|---|---|
| **Zero-Drop Baselines & Contamination Audit** | Established clean zero-drop baselines; audited and retracted earlier contaminated CPU/decay claims; prepared sanitized vendor engineering dossier. | Verified |
| **Static Process Priority** | `Below Normal` (full system affinity) reduces concurrent foreground app latency (`work p95`) by **`79–81%`**, with **`+15–19%` longer post-stroke Blur decay** and **zero CPU reduction**. `Idle` regresses; `Above Normal` is ineffective. | `Below Normal`: Conditional |
| **Processor Affinity Restrictions** | All five reduced affinity masks (`<15` logical processors on the reference host) caused severe regressions (`14–21×` Pen CPU, `4.6–6.3 s` ghosting, permanent hang at `14` LPs). | Rejected |
| **Windows QoS, EcoQoS, Thread Priority & Job Objects** | EcoQoS and soft Job weights had no meaningful benefit; hard CPU caps and Job weight `W=1` regressed; asymmetric thread priorities ($\Delta P = 2$) caused permanent hangs. | Rejected |
| **Dynamic Runtime Priority Switching** | Calling `SetPriorityClass` during active brush work caused a permanent hang; idle-gated user-mode switching showed irreducible TOCTOU race collisions in synthetic tests. | Rejected |
| **External Windows Graphics & Standalone GPU Prototype** | External Windows GPU settings cannot accelerate `openCanvas 7.0.25` (`0` GPU calls, no plugin SDK). A separate clean-room Direct3D 11 compute prototype demonstrated why future GPU-accelerated engines must use **VRAM-resident canvases** rather than per-stamp CPU↔GPU readbacks. | External GPU: Ineffective / Blocked |
| **Internal Architecture Reassessment & Closeout** | Consolidated all evidence under strict evidentiary boundaries separating live openCanvas data, independent synthetic models, and hypothetical vendor repair options. | Completed |

---

## Performance Companion Overview

The **OpenCanvas 7 Performance Companion** is a lightweight, standalone Windows desktop utility (zero paid dependencies, non-administrator operation) built exclusively around approaches proven safe:

- **Safe Pre-Initialization Launch Profiles:**
  - **Standard Profile (`Normal` priority, full system affinity):** Default openCanvas behaviour.
  - **Multitasking Profile (`Below Normal` priority, full system affinity):** Sets process priority *before* openCanvas initializes so every worker starts uniformly—avoiding runtime `SetPriorityClass` transition risks entirely.
- **Ultra-Lightweight Read-Only Telemetry:** Non-blocking background monitoring of CPU utilization, absolute CPU time, working memory, priority class, dynamic full-affinity verification (supporting different core counts and topologies without hardcoded masks), UI responsiveness, and advisory workload state.
- **Non-Destructive Hang Diagnostics:** Exports a read-only thread diagnostic snapshot without ever closing or terminating an openCanvas session containing user artwork.
- **Accessible & Transparent UI:** Full keyboard navigation, screen-reader labels, high-DPI scaling, configurable `oC7.exe` path, practical brush `Effect` guidance, and clear limitation notices.
- **Strict Safety Guarantees:** Never modifies `oC7.exe`, never injects DLLs, never restricts CPU affinity, never switches priority on a running instance, and never automatically terminates user artwork.

---

## Current Development Status

- **Public Repository Initialized:** Introductory documentation and funding metadata established.
- **Performance Companion:** Undergoing reliability, accessibility, stylus compatibility, and multi-topology validation (background polling overhead verified below `<0.05%` steady-state CPU on the reference host).
- **Public Executable Release:** **Not yet publicly released.** Pre-built executables and the curated public research archive will only be published after completing a full distribution, licensing, and privacy audit.

### Development Transparency

This project is independently directed and maintained by goth-enby.

Artificial intelligence tools were used extensively throughout development, including software implementation, performance profiling, experimental research, automated testing and technical documentation.

Development objectives, design requirements and release decisions are directed by a human maintainer.

Experimental findings are supported by documented measurements and reproducible testing procedures wherever possible. AI-generated implementations and conclusions remain subject to review, verification and correction.

This project provides practical assistance to the openCanvas community through transparent research and freely available software.

---

## Verified Performance Mitigations (Available Today Without Tools)

1. **Lower Brush `Effect` Setting (Only Verified Workload Reduction):** Reducing Blur `Effect` (`100 → 50 → 25 → 10`) genuinely reduces computation (`-13.8%` to **`-33.7%`** Window CPU and `-28.1%` to **`-82.5%`** post-release decay at `150 px`).
2. **Launch at `Below Normal` Priority with Full System Affinity:** If you multitask alongside openCanvas (e.g., audio, voice chat, reference viewers, assistive tools), launching `oC7.exe` at `Below Normal` *before startup* substantially reduces foreground desktop contention (`-79%` to `-81%` median foreground `work p95`), accepting `+15–19%` longer post-release Blur decay.
3. **Avoid Unsafe External Tweaks:** Do **not** restrict openCanvas processor affinity below full system logical processors, do **not** use third-party tools that dynamically change openCanvas's priority while drawing, and do **not** force Windows GPU/graphics overrides (which have no effect on openCanvas's GDI/CPU pipeline).

---

## Important Technical Limitations

- **No External Fix Eliminates openCanvas's Internal CPU Saturation:** True elimination of Blur spin-wait overhead and scheduling-induced hangs requires an authorized upstream source-level update from PGN Inc. (portalgraphics).
- **Evidence Boundaries:** Live measurements were conducted on an 8-core / 16-thread Windows 11 reference system (`openCanvas 7.0.25`). Independent synthetic synchronization models and clean-room Direct3D 11 prototypes conducted during this research are **separate engineering experiments**—they do **not** establish proprietary `.oe7` event-replay compatibility, have **not** eliminated live openCanvas hangs, and have **not** achieved GPU acceleration inside openCanvas.
- **Internal Binary Modification Remains Permanently Out of Scope:** This project will not distribute patched binaries, hooks, DLL injectors, or license modifications.

---

## Planned Release Roadmap

- **Phase 1 (Current):** Public repository initialization (`README.md`, funding metadata), Performance Companion background-telemetry refinement (`<0.05%` CPU target), multi-topology compatibility hardening, and public documentation allowlist planning.
- **Phase 2 (Planned — Pending Distribution Audit):** Full privacy, licensing, and security review; curated publication of sanitized engineering reports and independently authored clean-room source code; first public Performance Companion release candidate.
- **Upstream Vendor Track (Vendor-Dependent):** Sanitized technical dossier prepared for optional submission to PGN Inc. (portalgraphics) to support an authorized maintenance update.
- **Deferred Research:** Independent clean-room GPU-resident tiled canvas research remains deferred until separately scheduled.

---

## Unofficial Project Disclaimer & Third-Party Notices

This is an **unofficial personal community project** developed and maintained by **goth-enby**, unaffiliated with, unsponsored by, and unendorsed by **PGN Inc. (portalgraphics)** or the developers of openCanvas.

- "openCanvas" is a trademark of PGN Inc. (portalgraphics).
- Windows, Direct3D, and DirectX are trademarks of Microsoft Corporation.
- No proprietary openCanvas binaries, assets, extracted symbols, or activation data are distributed in this repository.

---

## Optional Support

This utility and research are **free to download and use**. If you find it helpful, optional donations support independent software development, accessibility initiatives, and future engineering research:

- **Ko-fi:** [https://ko-fi.com/goth_enby](https://ko-fi.com/goth_enby)

*Donations are entirely voluntary and do not unlock additional functionality.*
