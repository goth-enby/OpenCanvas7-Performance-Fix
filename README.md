# openCanvas 7 Performance Fix & Companion

> **Unofficial Community Project:** This is an independent personal community project developed and maintained by **goth-enby**. It is **not affiliated with, endorsed by, or supported by PGN Inc. (portalgraphics)** or the developers of openCanvas.
>
> **Current Release Status:** **Research documentation and independently authored plain-text source code are now published in this repository.** **No pre-built executable (`.exe`) or portable ZIP release is published yet**—binary distribution remains held pending completion or formal disposition of 13 manual verification items ([Outstanding Manual Verification Register](docs/MANUAL_VERIFICATION_REGISTER.md)) and separate release authorization. Binary modification or patching of `openCanvas 7` is permanently **out of scope (`NO-GO`)**.

---

## Project Overview

**openCanvas 7 Performance Fix** is an independent, non-invasive engineering research collection and mitigation utility investigating severe multi-core CPU saturation, post-stroke backlog, and thread-synchronization instability observed when using the **Blur** brush in **openCanvas 7.0.25** (64-bit Windows).

Every finding in this repository is grounded in read-only, zero-drop Windows Performance Recorder (`wpr.exe` / ETW) profiling, controlled isolation auditing, and clearly separated clean-room standalone experiments—without modifying retail binaries, injecting code, altering drivers, or bypassing licensing.

**Important:** This project has **not** repaired openCanvas's underlying brush engine. The **OpenCanvas 7 Performance Companion** is a strictly read-only monitoring and pre-initialization launch **mitigation utility**, not an internal patch.

---

## Documentation & Source Index

The audited research documentation and independently authored clean-room source code are organized as follows:

- **[Research Documentation Index](docs/INDEX.md)** — Master navigation map across all guides, technical reports, and clean-room source files.
- **Independently Authored Source Code (MIT License — No Pre-Built Binaries Published Yet):**
  - [src/OC7Companion.cs](src/OC7Companion.cs) — Performance Companion (`v0.2.0-rc2`, single-file C# WinForms mitigation utility; see [BUILD.md](docs/BUILD.md) to build from source).
  - [research-prototypes/SyncArchModel.cs](research-prototypes/SyncArchModel.cs) — Standalone clean-room CPU synchronization model (`[Independent CPU Model]`).
  - [research-prototypes/GpuBrushBench.cs](research-prototypes/GpuBrushBench.cs) — Standalone clean-room Direct3D 11 Gaussian blur benchmark (`[Independent GPU Prototype]`).
- **[Executive Research Summary](docs/EXECUTIVE_SUMMARY.md)** — High-level findings, verified metrics, and evidence boundaries.
- **[Community Troubleshooting Guide](docs/TROUBLESHOOTING_GUIDE.md)** — Practical steps artists can apply today (with or without tools).
- **[Community FAQ](docs/FAQ.md)** — Plain-language answers to common questions, safety guarantees, and SmartScreen transparency.
- **[Performance Companion User Guide](docs/COMPANION_USER_GUIDE.md)** & **[Reproducible Build Guide](docs/BUILD.md)** — Usage, accessibility, portable setup, and zero-dependency build instructions.
- **Technical Research Reports:**
  - [CPU Profiling Findings](docs/CPU_PROFILING.md)
  - [Synchronization Investigation](docs/SYNCHRONIZATION_INVESTIGATION.md)
  - [Rejected Scheduling & Affinity Approaches](docs/REJECTED_SCHEDULING_AND_AFFINITY.md)
  - [GPU Acceleration Feasibility](docs/GPU_FEASIBILITY.md)
  - [Proposed Internal Repair Architecture](docs/INTERNAL_REPAIR_ARCHITECTURE.md)
  - [Negative Findings Register](docs/NEGATIVE_FINDINGS.md)
  - [Reproduction Instructions](docs/REPRODUCTION.md)
  - [Known Limitations](docs/KNOWN_LIMITATIONS.md)
  - [Sanitized Vendor Engineering Dossier](docs/VENDOR_ENGINEERING_DOSSIER.md)
  - [Independently Authored Prototype Documentation](docs/PROTOTYPES.md)
- **Release Readiness & Transparency:**
  - [Outstanding Manual Verification Register](docs/MANUAL_VERIFICATION_REGISTER.md) (`13` items `PENDING`)
  - [Draft Release Notes](docs/RELEASE_NOTES_DRAFT.md) *(Draft — Not Published)*

---

## Identified Performance Problems (`[Observed on Unmodified openCanvas 7.0.25]`)

Measured on an 8-core / 16-thread Windows 11 reference system (`1080 × 1790 px` disposable canvas, unmodified retail `openCanvas 7.0.25`, zero dropped ETW events):

- **Severe Multi-Core CPU Saturation Across All Brush Sizes:** Continuous Blur strokes saturate **15 fixed worker threads** (`77–90%` of total machine CPU). Even a small **25 px** Blur stroke consumes **`89.82%` Draw CPU**, with **`72.2–73.0%` of CPU samples spent inside the Windows kernel (`ntoskrnl.exe`)** on worker-thread waiting rather than pixel math. By contrast, a **150 px Pen** stroke consumes `3.75–3.85%` total CPU with `0 ms` post-stroke backlog.
- **Large-Brush Compute & Post-Stroke Backlog:** At `150–300 px` (`Effect 100`), CPU usage shifts into application blur computation (`75.5–84.6%` in `oC7.exe`), queueing **`~1.07–2.37 seconds`** of post-release CPU work after the pointer lifts.
- **No Empty-Layer Short-Circuit:** Blurring an **empty transparent layer** (`89.55%` Draw CPU, `2,178 ms` decay at `150 px E100`) consumes nearly identical CPU and decay time as blurring an opaque painted layer.
- **Synchronization Fragility & Reproducible Hangs Under External Scheduling Changes:** Because worker count stays fixed at `15` on the 16-LP reference host, externally restricting processor affinity below the active worker count (`14` LPs), introducing worker priority asymmetry ($\Delta P \ge 2$), or changing process priority (`SetPriorityClass`) mid-stroke can trigger an **unrecoverable application freeze** that cannot be broken externally.
- **100% CPU Brush Processing & GDI Presentation:** Non-invasive GPU/DWM ETW profiling confirmed `openCanvas 7.0.25` emits **`0` Direct3D 11 / DXGI calls** (`0.00%` hardware GPU utilization, `0.00 MB` VRAM) and presents via Win32 GDI redirection into Windows DWM (which already hardware-composites at `<5%` GPU and `<0.65%` host CPU).

---

## Verified Practical Mitigations (Available Today Without Tools)

1. **Lower Brush `Effect` Setting (Only Verified Workload Reduction):** Reducing Blur `Effect` (`100 -> 50 -> 25 -> 10`) genuinely reduces computation (`-13.8%` to **`-33.7%`** Window CPU and `-28.1%` to **`-82.5%`** post-release decay at `150 px`).
2. **Launch at `Below Normal` Priority with Full System Affinity:** If you multitask alongside openCanvas (music, browsers, streaming software, reference viewers, screen readers), launching `oC7.exe` at `Below Normal` *before initialization* substantially improves foreground desktop responsiveness (**`-79%` to `-81%`** median foreground `work p95`), accepting the honest trade-off of **`+15–19%`** longer post-release Blur decay and **zero CPU reduction**.
3. **Avoid Unsafe or Ineffective External Tweaks:** Do **not** restrict openCanvas processor affinity below full system logical processors, do **not** use third-party tools that dynamically change openCanvas's priority while drawing, and do **not** apply Windows GPU/graphics overrides (which have no effect on openCanvas's CPU/GDI pipeline).

---

## Performance Companion Overview (Mitigation Utility)

The **OpenCanvas 7 Performance Companion** (`v0.2.0-rc2`, experimental release candidate, not yet publicly distributed) is a free, zero-dependency, non-administrator Windows desktop mitigation utility built exclusively around safe, verified practices:

- **Safe Pre-Initialization Launch Profiles:** `Standard` (`Normal`, full affinity) and `Multitasking` (`Below Normal`, full affinity) applied via `CreateProcessW` *before* openCanvas initializes (and automatically blocked if the companion itself inherited restricted processor affinity).
- **Ultra-Lightweight Read-Only Telemetry:** Verified at **`0.03998%`** average steady-state CPU over a 5-minute live endurance run (`< 0.05%` target), `0.062 ms` average UI responsiveness, zero handle leaks, and dynamic multi-topology processor detection.
- **Non-Destructive Hang Diagnostics:** Exports a read-only thread diagnostic JSON snapshot without ever modifying or closing an openCanvas session containing user artwork.
- **Strict Safety Guarantees:** Zero binary/memory/driver modification, zero DLL injection, zero input/stylus hooks, zero runtime priority switching (`SetPriorityClass` omitted), and zero automatic termination of user artwork.

---

## Current Development Status

- **Public Repository:** Research documentation (`docs/`) and independently authored plain-text source code (`src/OC7Companion.cs`, `research-prototypes/*.cs`) are published.
- **Performance Companion (`v0.2.0-rc2`):** Source code is available for inspection and self-building ([BUILD.md](docs/BUILD.md)), validated as **`CONDITIONALLY READY`** (`15/15` automated reliability checks PASS, 5-minute endurance `< 0.05%` CPU PASS), pending **13 manual verification items** ([Outstanding Manual Verification Register](docs/MANUAL_VERIFICATION_REGISTER.md)) covering physical stylus input, Narrator/NVDA, live OS scaling/High Contrast, physical sleep/resume, and live elevated targets.
- **Pre-Built Executable Release:** **Held (Not Yet Published).** No `.exe` binaries, compiled prototypes, or portable ZIP releases are distributed prior to manual verification sign-off and separate release authorization.

### Development Transparency

This project is independently directed and maintained by goth-enby.

Artificial intelligence tools were used extensively throughout development, including software implementation, performance profiling, experimental research, automated testing and technical documentation.

Development objectives, design requirements and release decisions are directed by a human maintainer.

Experimental findings are supported by documented measurements and reproducible testing procedures wherever possible. AI-generated implementations and conclusions remain subject to review, verification and correction.

This project provides practical assistance to the openCanvas community through transparent research and freely available software.

---

## Licensing & Scope

This repository uses an explicit dual-license boundary:

- **Independently Authored Source Code (`src/`, `research-prototypes/`):** Licensed under the **MIT License** ([LICENSE](LICENSE)).
- **Original Research Documentation & Visuals (`README.md`, `docs/`):** Licensed under **Creative Commons Attribution 4.0 International (CC BY 4.0)** ([docs/LICENSE-DOCS.md](docs/LICENSE-DOCS.md)).
- **Exclusions:** Neither license applies to third-party trademarks, proprietary software artifacts, or external materials. See [docs/LICENSE-DOCS.md](docs/LICENSE-DOCS.md) for complete scope boundaries.

---

## Unofficial Project Disclaimer & Third-Party Notices

This is an **unofficial personal community project** developed and maintained by **goth-enby**, unaffiliated with, unsponsored by, and unendorsed by **PGN Inc. (portalgraphics)** or the developers of openCanvas.

- "openCanvas" is a trademark of PGN Inc. (portalgraphics).
- Windows, Direct3D, DirectX, and Windows Performance Recorder are trademarks of Microsoft Corporation.
- AMD and Radeon are trademarks of Advanced Micro Devices, Inc.
- No proprietary openCanvas binaries, assets, extracted symbols, raw private diagnostic traces, or activation data are distributed in this repository.

---

## Optional Support

This utility and research are **free to download and use**. If you find it helpful, optional donations support independent software development, accessibility initiatives, and future engineering research:

- **Ko-fi:** [https://ko-fi.com/goth_enby](https://ko-fi.com/goth_enby)

*Donations are entirely voluntary and do not unlock additional functionality.*
