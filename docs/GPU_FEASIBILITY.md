# GPU Acceleration Feasibility Investigation

**Maintainer:** `goth-enby`  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

> **Evidence Boundary:** Sections 1–3 report direct, read-only diagnostics on unmodified retail `openCanvas 7.0.25` (**`[Live oC7.exe]`**). Section 4 reports results from a completely separate clean-room Direct3D 11 Gaussian blur prototype (**`[Independent GPU Prototype]`**) containing zero openCanvas code. No equivalence to openCanvas's proprietary Blur algorithm is claimed, and no GPU acceleration has been achieved inside openCanvas 7.0.25.

---

## 1. Reference Host Graphics Environment (Read-Only Inventory)

- **GPU Adapter:** Single integrated `AMD Radeon(TM) Graphics` (`0x1002:0x1681`, RDNA 2 / 680M, `4,069.8 MB` dedicated UMA VRAM + `14,206.9 MB` shared memory; no discrete GPU present).
- **Driver & Runtime:** `WDDM 3.2` (driver `32.0.21045.29003`), Direct3D 11 Feature Level `12_1` (`cs_5_0`), Direct3D 12, OpenCL `3.0`, Vulkan `1.4`, `MPO MaxPlanes: 3`.
- **Hardware-Accelerated GPU Scheduling (HAGS):** `AlwaysOff` (`DISABLE_HWSCH` — not exposed by host platform/driver).

---

## 2. Live openCanvas 7.0.25 Graphics & Presentation Profile (`[Live oC7.exe]`)

Five clean, zero-drop GPU + CPU ETW captures (`243,800+` total CPU samples across `Idle`, `Pen 150`, `Blur 25`, `Blur 150 Painted`, and `Blur 150 Transparent`) established openCanvas's exact runtime graphics pipeline:

| Workload | `oC7` Draw CPU (ms) | `DWM` Draw CPU (ms) | `oC7` User / NTOS / GDI / DX Samples | `oC7` D3D11 / DXGI Events | `oC7` HW GPU % / VRAM | `DWM` HW GPU 3D Med (Max) % |
|---|---:|---:|---|---:|---:|---:|
| `G01_Idle` | `55.3` | `295.1` | `34.6% / 25.0% / 32.7% / 0.00%` | `0 / 0` | `0.00% / 0.0 MB` | `2.92% (4.44%)` |
| `G02_Pen150` | `2,462.2` | `409.6` | `23.5% / 68.1% / 3.94% / 0.00%` | `0 / 0` | `0.00% / 0.0 MB` | `2.89% (3.12%)` |
| `G03_Blur25` | `63,652.7` | `314.6` | `22.2% / 73.0% / 0.00% / 0.00%` | `0 / 0` | `0.00% / 0.0 MB` | `3.46% (5.02%)` |
| `G04_Blur150` (Painted) | `56,963.6` | `359.4` | `76.6% / 20.0% / 0.00% / 0.00%` | `0 / 0` | `0.00% / 0.0 MB` | `3.04% (3.38%)` |
| `G05_Blur150` (Transparent) | `57,313.8` | `384.9` | `77.0% / 19.5% / 0.01% / 0.00%` | `0 / 0` | `0.00% / 0.0 MB` | `4.62% (5.97%)` |

### Key Architectural Observations (`[Live oC7.exe]`)
1. **100% CPU Brush Compute:** `95.2–99.9%` of Blur CPU samples occur in `oC7.exe`, `ntoskrnl.exe`, and `ntdll.dll`.
2. **Loaded DLLs != GPU Execution:** Although transitive system DLLs (`d2d1.dll`, `d3d11.dll`, `dxgi.dll`, `DWrite.dll`) appear in the process module list (`100` modules pre-stroke and `100` post-stroke), they executed **`0` CPU samples**, emitted **`0` D3D11/DXGI ETW events**, consumed **`0.00%` hardware GPU**, and allocated **`0.00 MB` VRAM**. Zero AMD user-mode GPU (`amdxx64.dll`), OpenGL, OpenCL, or Vulkan DLLs loaded.
3. **Win32 GDI Presentation Is NOT a Bottleneck:** `openCanvas 7.0.25` presents via Win32 GDI redirection bitmaps composited by `dwm.exe` on hardware at only `2.9–4.6%` GPU and `0.46–0.64%` host CPU (`3.94%` of Pen CPU, `<= 0.01%` of Blur CPU).

---

## 3. External Windows Graphics Controls & Extension Boundaries

- **External Windows Settings (`GpuPreference`, `SwapEffectUpgradeEnable`, MPO, Power Plan):** **`INEFFECTIVE`** — cannot redirect CPU software brush math or GDI bitmaps onto GPU compute queues.
- **HAGS:** **`BLOCKED`** on reference host (`DISABLE_HWSCH`) and inapplicable to a `0`-DXGI process.
- **Plugin SDK / Filter Interface Audit:** `openCanvas 7.0.25` exposes **zero** documented plugin SDKs, `.8bf` filter hosts, external compute IPC interfaces, or GPU acceleration settings. External GPU acceleration of unmodified `oC7.exe` is therefore **`INEFFECTIVE` / `BLOCKED`**.

---

## 4. Independent Clean-Room Direct3D 11 Compute Prototype (`[Independent GPU Prototype]` — NOT openCanvas)

To evaluate whether GPU compute is architecturally worthwhile for a *future authorized engine*, a standalone clean-room D3D11 HLSL `cs_5_0` separable Gaussian blur prototype (`GpuBrushBench.exe`, zero openCanvas code) was benchmarked on the exact same `AMD Radeon 680M` (`1080 × 1790` `RGBA32F` Painted & Transparent-Edge canvases, 3-trial medians):

| Execution Mode | `25 px` vs `CPU_16T` | `64 px` vs `CPU_16T` | `150 px` vs `CPU_16T` (`vs 1T`) | `250 px` vs `CPU_16T` (`vs 1T`) | Host CPU & Precision | Verdict |
|---|---|---|---|---|---|---|
| **`GPU_ROUNDTRIP`** (per-stamp CPU↔GPU upload & readback) | **`0.16–0.26×` (`3.9–6.3×` SLOWER)** | **`0.94–0.95×` (`5–6%` SLOWER)** | Modest gain undermined by `27.5–37.9 ms` transfer/sync stalls | Partial gain; high complexity | High sync stall overhead | **`REGRESSION` (REJECTED)** |
| **`GPU_RESIDENT`** (persistent VRAM canvas + batched stamps) | Strong GPU throughput | Strong GPU throughput | **`12.2–14.8×` (`58.6–77.9×` vs `1T`)** · `23.0 / 17.3 ms` (`10,090 stamps/s`) | **`13.0–17.1×` (`70.4–92.7×` vs `1T`)** · `47.5 / 36.2 ms` (`4,181 stamps/s`) | **`0.23–0.63%` host CPU (`>99%` offload)** · `95.3–97.9%` GPU · `62.4 MB` VRAM · `<=3e-6` error (`PSNR 128–166 dB`, zero transparent-edge haloing) | **`BENEFICIAL` Architectural Direction (Clean-Room Only)** |

**Key Architectural Lesson:** Never bolt per-stamp GPU readbacks onto a CPU/GDI canvas (**Architecture C**). Meaningful GPU brush acceleration requires keeping canvas tiles **persistently resident in VRAM** (**Architecture D**).
