# CPU Profiling Findings (`[Observed on Unmodified openCanvas 7.0.25]`)

**Maintainer:** `goth-enby`  
**Evidentiary Scope:** **`[Live oC7.exe]`** — Direct read-only zero-drop Windows Performance Recorder (`wpr.exe` / ETW) profiling of unmodified retail `openCanvas 7.0.25` (`SHA-256: 07BD946D53368C103090F1CF49C710E1DBCF2C228C3C629AE9AF113A45F14FFC`).  
**Reference System:** 8-core / 16-thread Windows 11 x64 (`AMD Ryzen 9 6900HX`, `High performance` power plan, `1080 × 1790 px` disposable canvas).  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

---

## 1. Key Profiling Conclusions (`[Live oC7.exe]`)

1. **Severe Multi-Core Saturation Across Every Blur Size:** Continuous Blur strokes saturate **15 fixed worker threads** (`76.9–89.8%` of total 16-LP host CPU) regardless of brush radius or layer opacity. By contrast, `Pen 150 px` uses only `3.75–3.85%` host CPU with `0 ms` post-release backlog.
2. **Two Distinct Bottleneck Regimes:**
   - **Small Blur (`25 px`, `Effect 100`):** Dominated by Windows kernel waiting (`72.2–73.0%` of samples inside `ntoskrnl.exe`; only `22.2–22.7%` inside `oC7.exe`), proving that small Blur strokes burn nearly an entire 16-thread CPU waiting rather than computing pixels.
   - **Large Blur (`150–300 px`, `Effect 100`):** Dominated by application blur computation (`75.5–84.6%` inside `oC7.exe`, `13.2–21.3%` in `ntoskrnl.exe`), queuing `1.07–2.37 seconds` of post-release work after the pointer lifts.
3. **Zero Empty-Layer Optimization:** Blurring a completely empty transparent layer (`89.55%` Draw CPU, `2,178 ms` decay at `150 px E100`) performs virtually identical work to blurring an opaque painted layer.
4. **Brush `Effect` Scaling Is the Only Verified External Workload Reduction:** Lowering Blur `Effect` (`100 -> 50 -> 25 -> 10`) genuinely cuts Window CPU by up to **`-33.7%`** and post-release decay by up to **`-82.5%`**.

---

## 2. Verified Zero-Drop Workload & Brush `Effect` Table (`[Live oC7.exe]`)

All rows captured at `Normal` process priority, full system affinity (`0xFFFF`), `0` dropped ETW events, `4.0 s` continuous controlled sweep (`125 Hz`) across a `1080 × 1790 px` disposable canvas:

| Configuration | Layer (`P`=Painted, `T`=Transparent) | Repeats | Draw CPU (% of 16 LPs) | Window CPU (ms) | Post-Release Decay (ms) | `oC7.exe` Sample % | `ntoskrnl.exe` Sample % | Active Workers |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Idle (control) | T | `1` | `0.09%` | `234` | `0` | `34.6%` | `25.0%` | `0` |
| Pen `150 px` (control) | P | `1` | `3.75–3.85%` | `1,172–2,422` | `0` | `23.5–25.3%` | `63.7–68.1%` | `0` |
| **Blur `25 px`, `E100`** | **P** | **`3` (med)** | **`89.82%`** | **`81,469`** | **`1,695`** | **`22.7%`** | **`72.2%`** | **`15`** |
| **Blur `150 px`, `E10`** | **P** | **`1`** | **`76.93%`** | **`52,719` (`-33.7%`)** | **`310` (`-82.5%`)** | **`62.8%`** | **`34.0%`** | **`15`** |
| **Blur `150 px`, `E25`** | **P** | **`1`** | **`80.75%`** | **`58,359` (`-26.6%`)** | **`554` (`-68.7%`)** | **`71.7%`** | **`25.2%`** | **`15`** |
| **Blur `150 px`, `E50`** | **P** | **`1`** | **`85.24%`** | **`68,500` (`-13.8%`)** | **`1,271` (`-28.1%`)** | **`76.0%`** | **`20.9%`** | **`15`** |
| **Blur `150 px`, `E50`** | **T** | **`1`** | **`83.05%`** | **`67,297`** | **`1,202`** | **`73.7%`** | **`23.2%`** | **`15`** |
| **Blur `150 px`, `E100`** | **P** | **`1` (2 runs)** | **`86.29–89.0%`** | **`72,844–79,469`** | **`1,068–1,768`** | **`75.5–76.6%`** | **`20.0–21.3%`** | **`15`** |
| **Blur `150 px`, `E100`** | **T** | **`1`** | **`89.55%`** | **`87,078`** | **`2,178`** | **`77.0%`** | **`19.5%`** | **`15`** |
| Blur `300 px`, `E100` | P | `3` (med) | `86.6%` | `87,422` | `2,371` | `84.6%` | `13.2%` | `15` |

---

## 3. Isolated Paired Priority Comparison (`Normal` vs. `Below Normal`, `[Live oC7.exe]`)

Measured under strict single-workload isolation (`n=3` counterbalanced `AB/BA` pairs on Painted `Blur 25 px E100`, full system affinity `0xFFFF`, uniform thread priorities):

| Priority Class (`0xFFFF`) | Window CPU Median (ms) | Post-Release Decay Median (ms) | UI Drain Median (ms) | Foreground Wake p95 Median (ms) | Foreground Work p95 Median (ms) |
|---|---:|---:|---:|---:|---:|
| **`Normal`** | `81,469` | `1,695` | `527.0` | `17.6` | `14.2` |
| **`Below Normal`** | `86,094` (`+5.7%`) | `2,014` (`+18.8%`) | `433.7` (`-17.7%`) | `11.5` (`-34.7%`) | **`2.7` (`-81.0%`)** |

### Contamination Audit & Retraction Record
An earlier exploratory run had suggested that `Below Normal` lowered total CPU (`-9.3%`) and post-release decay (`-23.6%`). A cross-process ETW audit proved those earlier trials were contaminated by concurrent background compilation activity on the test machine, demonstrating that zero dropped WPR events alone do not guarantee experimental isolation. Those earlier claims were **formally retracted**. Subsequent clean replicated testing confirmed:
- `Below Normal` reduces foreground desktop contention (`work p95`) by **`78.8–81.0%`** (`-92%` to `-96%` in pre-init launch-profile trials).
- `Below Normal` does **not** reduce total CPU work and increases post-release Blur decay by **`+15.3%` to `+18.8%`**.

---

## 4. Statistical Boundaries

Live `Effect` steps (`E10`, `E25`, `E50`, `E100`) reflect single clean zero-drop captures (`n=1` per step) and paired priority benchmarks reflect `n=3` isolated pairs on one 16-LP laptop. See [KNOWN_LIMITATIONS.md](KNOWN_LIMITATIONS.md) for full statistical scope.
