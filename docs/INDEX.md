# Research Documentation Index — openCanvas 7 Performance Fix

**Maintainer:** `goth-enby`  
**Repository:** https://github.com/goth-enby/OpenCanvas7-Performance-Fix  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

---

## 1. For Digital Artists & Community Users

| Document | Purpose | Audience |
|---|---|---|
| [Executive Research Summary](EXECUTIVE_SUMMARY.md) | Concise overview of verified Blur performance bottlenecks, mitigations, and key charts | Everyone |
| [Community Troubleshooting Guide](TROUBLESHOOTING_GUIDE.md) | Actionable settings and habits that help today—plus unsafe tweaks to avoid | Artists |
| [Performance Companion User Guide](COMPANION_USER_GUIDE.md) | How to use the read-only mitigation utility, launch profiles, shortcuts, and unsigned binary verification | Artists |
| [Community FAQ](FAQ.md) | Plain-language answers covering safety, stylus behavior, SmartScreen, and upstream fix boundaries | Artists & Reviewers |
| [Reproducible Build Instructions](BUILD.md) | Zero-dependency single-command compilation from plain-text C# source using Windows `csc.exe` | Artists & Developers |
| [Outstanding Manual Verification Register](MANUAL_VERIFICATION_REGISTER.md) | Transparent list of the 13 physical-hardware and human-interactive tests still `PENDING` | Reviewers & Maintainer |
| [Draft Release Notes](RELEASE_NOTES_DRAFT.md) | Pre-audit release note template for future `v0.2.0` distribution *(Draft — Not Published)* | Reviewers |

---

## 2. Technical Engineering Research Collection

| Document | Primary Evidentiary Category | Summary |
|---|---|---|
| [CPU Profiling Findings](CPU_PROFILING.md) | `[Observed on Unmodified openCanvas 7.0.25]` | Zero-drop WPR/ETW CPU baselines across Idle, Pen, Blur `25/150/300 px`, Painted vs. Transparent layers, and `Effect` scaling; contamination audit & retractions |
| [Synchronization Investigation](SYNCHRONIZATION_INVESTIGATION.md) | `[Observed on Unmodified openCanvas 7.0.25]` + `[Independent Synthetic Model]` | Fixed 15-worker behavior, kernel busy-yield overhead, four reproducible hang triggers, and clean-room `SyncArchModel` comparison |
| [Rejected Scheduling & Affinity Approaches](REJECTED_SCHEDULING_AND_AFFINITY.md) | `[Observed on Unmodified openCanvas 7.0.25]` + `[Independent Synthetic Model]` | Evidence behind rejecting reduced affinity, EcoQoS, Job Objects, asymmetric thread priority, dynamic `SetPriorityClass`, and idle-gated runtime switching |
| [GPU Acceleration Feasibility](GPU_FEASIBILITY.md) | `[Observed on Unmodified openCanvas 7.0.25]` + `[Independent GPU Prototype]` | Proof of 100% CPU/GDI execution in openCanvas 7.0.25, DWM composition analysis, and clean-room D3D11 compute (`GPU_RESIDENT` vs. `GPU_ROUNDTRIP`) findings |
| [Proposed Internal Repair Architecture](INTERNAL_REPAIR_ARCHITECTURE.md) | `[Hypothetical Internal Repair Outcome]` + `[Unverified Proprietary Requirement]` | Comparative engineering analysis of conceptual Architectures A, B, C, and D for authorized vendor source evaluation |
| [Negative Findings Register](NEGATIVE_FINDINGS.md) | All categories | Consolidated catalog of approaches proven ineffective, regressive, deadlocking, or blocked |
| [Reproduction Instructions](REPRODUCTION.md) | `[Observed on Unmodified openCanvas 7.0.25]` | Non-invasive, zero-drop WPR/ETW and disposable-canvas reproduction steps |
| [Known Limitations](KNOWN_LIMITATIONS.md) | All categories | Statistical, hardware, companion, accessibility, stylus, and governance boundaries |
| [Sanitized Vendor Engineering Dossier](VENDOR_ENGINEERING_DOSSIER.md) | All 5 categories clearly tagged | Self-contained technical brief prepared for optional manual review by PGN Inc. (portalgraphics) |
| [Independently Authored Prototype Documentation](PROTOTYPES.md) | `[Independent Clean-Room Assets]` | Architecture, build provenance, and strict boundaries of `OC7Companion.cs`, `SyncArchModel.cs`, and `GpuBrushBench.cs` |

---

## 3. Independently Authored Clean-Room Source Code (MIT License)

> Plain-text source code is published for inspection and local compilation ([BUILD.md](BUILD.md)). **No pre-built executables (`.exe`) or portable ZIP packages are published yet** pending [MANUAL_VERIFICATION_REGISTER.md](MANUAL_VERIFICATION_REGISTER.md).

- [src/OC7Companion.cs](../src/OC7Companion.cs) — Performance Companion `v0.2.0-rc2` mitigation utility
- [research-prototypes/SyncArchModel.cs](../research-prototypes/SyncArchModel.cs) — Clean-room CPU synchronization model (`[Independent CPU Model]`)
- [research-prototypes/GpuBrushBench.cs](../research-prototypes/GpuBrushBench.cs) — Clean-room Direct3D 11 Gaussian blur prototype (`[Independent GPU Prototype]`)

---

## 4. Visual & Visual-Evidence Assets

- [Blur CPU, Effect Scaling & Below Normal Trade-Off Chart (SVG)](images/blur_cpu_and_effect_chart.svg)
- [Performance Companion — Monitor & Launch Tab (Sanitized Screenshot)](images/companion_01_monitor_launch.png)
- [Performance Companion — Guidance & Limits Tab (Sanitized Screenshot)](images/companion_02_guidance_limits.png)
- [Performance Companion — About & Credits Tab (Sanitized Screenshot)](images/companion_03_about_credits.png)
