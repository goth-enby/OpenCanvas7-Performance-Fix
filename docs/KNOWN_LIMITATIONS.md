# Known Limitations & Evidence Boundaries

**Maintainer:** `goth-enby`  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

---

## 1. Upstream Application & Authorization Limitations

1. **No External Fix Eliminates openCanvas's Blur CPU Saturation:** External priority profiles only re-order Windows scheduling (`Below Normal` protects foreground apps at `+15–19%` longer post-release Blur decay with zero CPU reduction). Eliminating busy-wait overhead and scheduling-induced hangs requires an authorized upstream update from **PGN Inc. (portalgraphics)**.
2. **Internal Binary Modification Is Permanently Out of Scope (`NO-GO`):** Retail `openCanvas 7.0.25` is closed-source; this project will not patch binaries, inject DLLs, hook functions, or alter licensing.
3. **Unverified Proprietary Contracts (`[Unverified Proprietary Requirement]`):** Without vendor source access, `.oe7` deterministic event-replay compatibility, complete worker-pool caller coverage, allocator thread ownership, and internal exception scopes cannot be verified for any conceptual repair architecture.

---

## 2. Hardware & Statistical Scope Limitations

1. **Single Physical Reference Machine:** All live `openCanvas 7.0.25` benchmarks ran on one 8-core / 16-thread Windows 11 x64 laptop (`AMD Ryzen 9 6900HX`, `AMD Radeon 680M`, `WDDM 3.2`, `High performance` power plan). Behavior on 4-core/8-thread CPUs, Intel hybrid P-core/E-core architectures, >64-LP dual-processor-group workstations, discrete GPUs, or Windows 10 22H2 has **not** been measured on physical hardware (multi-topology companion formatting was validated via `--self-test-topology` simulation across `4–128` LPs).
2. **Sample Sizes:** Isolated `Normal` vs. `Below Normal` priority trials used `n=3` counterbalanced `AB/BA` pairs; clean zero-drop `Effect` scaling steps (`E10`, `E25`, `E50`, `E100`) and GPU/DWM architecture workloads used `n=1` per condition. Formal vendor release validation should expand to `n >= 10` paired trials across diverse hardware.
3. **Synthetic Pointer Input (`125 Hz`):** Controlled `oC7.exe` benchmarks used deterministic `125 Hz` Lissajous pointer sweeps for repeatability rather than live human stylus pressure curves.

---

## 3. Performance Companion (`v0.2.0-rc2`) Limitations & Open Items

1. **13 Pending Manual Verification Checks (`M01`–`M13`):** Physical drawing tablet testing (Windows Ink / Wintab), live keyboard & Windows Narrator / optional NVDA testing, live Windows High Contrast theme, live OS `125%–200%` display scaling, physical Sleep/Resume, and live UAC-elevated target checks remain **`PENDING`** ([MANUAL_VERIFICATION_REGISTER.md](MANUAL_VERIFICATION_REGISTER.md)).
2. **Long-Run Endurance Variance (`K1`–`K2`):** In the 5-minute (`300 s`) live endurance run, `v0.2.0-rc2` averaged **`0.03998%`** host CPU (`< 0.05%` target PASS; `10×` lower than the initial `0.4003%` prototype), compared to `0.0244%` over 20 seconds in `v0.2.0-rc1` (`+0.0156 pp` difference reflecting longer-run Gen0/Gen1 collections, handle-count telemetry, and Windows `15.625 ms` tick quantization). Private memory settled from `28.05` to `29.78 MB` (`+0.41 MB` over the final 4 minutes, decelerating toward plateau) with handle count flat (`307 -> 305`, delta `-2`). Multi-hour soak testing has not yet been performed.
3. **WinForms `.NET Framework 4.x` UIA Bridge (`K3`):** Automated `.NET 4.x` `UIAutomationClient` queries reported child controls through the legacy MSAA-to-UIA `Pane` proxy while exposing full `AccessibleName` text. Human Narrator validation (`M08`) will determine whether an optional `.NET 4.8` `OC7Companion.exe.config` accessibility switch should accompany future releases.
4. **Pure Wintab Advisory State (`K4`):** If a Wintab driver does not mirror pen contact into Win32 `VK_LBUTTON`, the informational `Advisory State` label may display `POST_STROKE_PROCESSING` or `SETTLING_IDLE` during a stroke without affecting CPU readings, drawing, or safety.
5. **Unsigned Executable Notice (`K7`):** Future community ZIP releases without an Authenticode certificate will trigger Windows Defender SmartScreen "Unknown Publisher" notices. Users are advised to verify published SHA-256 checksums or compile from plain-text source ([BUILD.md](BUILD.md))—and **never** to disable SmartScreen or Windows Security.

---

## 4. Clean-Room Prototype Boundaries

- `SyncArchModel.cs` (`[Independent CPU Model]`) models conceptual synchronization primitives independently; its `-84.1%` / `-94.2%` CPU reductions and `100%` stress-test pass rates have **not** been achieved inside `openCanvas 7.0.25`.
- `GpuBrushBench.cs` (`[Independent GPU Prototype]`) benchmarks a standalone separable RGBA32F Gaussian blur in D3D11; it is **not** claimed to match openCanvas's proprietary Blur filter math, and its `12.2–17.1×` `GPU_RESIDENT` speedups have **not** been achieved inside `openCanvas 7.0.25`.
