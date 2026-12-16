# Independently Authored Clean-Room Prototype Documentation

**Maintainer:** `goth-enby`  
**Source License:** MIT License ([../LICENSE](../LICENSE))  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

> **Provenance & Independence Notice:** Every software prototype below was authored from scratch using documented Windows and Direct3D 11 APIs only, with **zero** openCanvas source code, **zero** extracted proprietary symbols, **zero** binary patching, and **zero** paid dependencies. Plain-text `.cs` source files are published for transparency and self-building; **no pre-built executables (`.exe`) are distributed.**

---

## 1. OpenCanvas 7 Performance Companion ([`src/OC7Companion.cs`](../src/OC7Companion.cs) — `v0.2.0-rc2`)

- **Role:** Standalone read-only monitoring and pre-initialization launch **mitigation utility** for `openCanvas 7.0.25`.
- **Technology:** Single-file C# `.NET Framework 4.x` WinForms application compiled with built-in Windows `csc.exe` (`0` NuGet or third-party dependencies).
- **Verified Safety Boundaries (PE Metadata Reflection):**
  - `25` documented Win32 P/Invoke imports (read-only process inspection + `CreateProcessW` pre-init launch + High-DPI awareness).
  - **`SetPriorityClass`: ABSENT** (runtime priority switching permanently omitted).
  - **`SetProcessAffinityMask`: ABSENT** (never modifies target affinity; refuses launch `exit=13` if companion itself inherited restricted affinity).
  - **`TerminateProcess`: ABSENT** (never terminates user artwork).
  - **`SetWindowsHookEx` / `RegisterRawInputDevices` / `Wintab32`: ABSENT** (zero input/stylus interception).
- **Measured Performance (`v0.2.0-rc2`, 16-LP Reference Host):**
  - 5-minute (`300 s`) live endurance average CPU: **`0.03998%`** (`< 0.05%` target PASS); absent-target 30 s average CPU: **`0.03575%`**.
  - UI responsiveness (`WM_NULL`): **`0.062 ms` avg** (`0.219 ms` max); observer accuracy: **`299/299` (`100.00%`)**; handle delta: **`-2`** (zero leak).
- **Validation Status:** **`CONDITIONALLY READY`** (`15/15` automated reliability checks PASS; `13` manual checks `M01`–`M13` remain `PENDING` — see [MANUAL_VERIFICATION_REGISTER.md](MANUAL_VERIFICATION_REGISTER.md)).
- **Build Guide:** [BUILD.md](BUILD.md) · **User Guide:** [COMPANION_USER_GUIDE.md](COMPANION_USER_GUIDE.md).

---

## 2. Clean-Room Synchronization Architecture Model ([`research-prototypes/SyncArchModel.cs`](../research-prototypes/SyncArchModel.cs))

- **Evidentiary Category:** **`[Independent CPU Model]`** — Does **not** touch `openCanvas` or prove proprietary `.oe7` replay compatibility.
- **Purpose:** Reproducible C# synthetic harness comparing a 15-worker spin-yield pool (`BASELINE_SPIN`) against minimal blocking events (`ARCH_A`) and an adaptive bounded work-stealing pool with 1-thread small-dab dispatch and cooperative cancellation (`ARCH_B`).
- **Key Modeled Results:**
  - Small-brush (`S1`): `ARCH_A` `-84.1%` CPU (`0` spins); `ARCH_B` **`-94.2%` CPU (`0` spins)** and faster wall time (`137.6 ms` vs `144.6 ms`).
  - Priority-asymmetry (`S4`, $\Delta P = 2$) & mid-stroke sweep (`S5`): `BASELINE_SPIN` timed out/deadlocked; `ARCH_A` and `ARCH_B` both completed **`100%`** with `0` spins.
  - Cancellation (`S6`): `ARCH_B` stopped `336/500` queued dabs in **`0.29 ms`**.
- **Dependencies:** Built-in Windows `.NET Framework 4.x` `csc.exe` (console executable, zero external libraries).

---

## 3. Clean-Room Direct3D 11 GPU Brush Compute Prototype ([`research-prototypes/GpuBrushBench.cs`](../research-prototypes/GpuBrushBench.cs))

- **Evidentiary Category:** **`[Independent GPU Prototype]`** — Does **not** integrate with `openCanvas` and does **not** claim algorithmic equivalence to openCanvas's proprietary Blur brush.
- **Purpose:** Standalone Direct3D 11 (`cs_5_0`) separable RGBA32F Gaussian blur harness comparing single-threaded CPU (`CPU_1T`), 16-thread CPU (`CPU_16T`), naive per-stamp CPU↔GPU readback (`GPU_ROUNDTRIP`), and persistent VRAM-resident canvas compute (`GPU_RESIDENT`) on Painted and Transparent-Edge `1080 × 1790` canvases.
- **Key Modeled Results (Integrated `AMD Radeon 680M`, `WDDM 3.2`, 3-Trial Medians):**
  - `GPU_ROUNDTRIP` (Arch C): **`3.9–6.3×` slower** than `CPU_16T` at `25 px` and `5–6%` slower at `64 px` due to `27.5–37.9 ms` transfer/sync stalls -> **rejected**.
  - `GPU_RESIDENT` (Arch D): **`12.2–17.1×` faster** than `CPU_16T` (`58.6–92.7×` vs `CPU_1T`) at `150–250 px`, sustaining `10,090 stamps/s` (`150 px`) at `0.23–0.63%` host CPU (`>99%` CPU offload), `62.4 MB` VRAM, and `PSNR 128–166 dB` (`<= 3e-6` error, zero transparent-edge haloing).
- **Dependencies:** Standard Windows `d3d11.dll` + `d3dcompiler_47.dll` via Win32 COM interop in C# (`csc.exe`, zero external SDKs or paid packages).
