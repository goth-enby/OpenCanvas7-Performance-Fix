# Community Troubleshooting Guide — openCanvas 7 Blur Performance

**Maintainer:** `goth-enby`  
**Applies To:** Unmodified `openCanvas 7.0.25` (64-bit Windows 10 / Windows 11)  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

> **Transparency Note:** No external utility or Windows setting can eliminate openCanvas 7's internal Blur brush CPU saturation. This guide covers every safe, verified workflow adjustment and warns against common Windows tweaks that were proven to **freeze or worsen** openCanvas 7.

---

## 1. Safe Mitigations Verified to Help Today

### 1.1 Lower the Blur Brush `Effect` Setting (Strongest Verified Improvement)
Reducing the Blur brush `Effect` slider is the **only verified non-invasive change that genuinely reduces total CPU work and post-stroke lag**:

| Blur `150 px` `Effect` Setting | Measured Window CPU (`[Live oC7.exe]`) | Post-Release Lag (`[Live oC7.exe]`) | Practical Feel |
|---|---:|---:|---|
| **`Effect 100`** (default max) | `79.5 s` (baseline) | `1,768 ms` | Heavy multi-second trailing lag after pen lift |
| **`Effect 50`** | `68.5 s` (`-13.8%`) | `1,271 ms` (`-28.1%`) | Noticeably shorter post-stroke recovery |
| **`Effect 25`** | `58.4 s` (`-26.6%`) | `554 ms` (`-68.7%`) | Much snappier strokes; less queue buildup |
| **`Effect 10`** | `52.7 s` (`-33.7%`) | `310 ms` (`-82.5%`) | Fastest recovery; ideal for soft layered blending |

**Practical tips:**
- Prefer `Effect 10–25` with multiple gentle passes rather than long continuous sweeps at `Effect 100`.
- Keep Blur diameters moderate (`25–150 px`) when possible; very large diameters (`300 px`) queue `2.4+ seconds` of CPU work per continuous stroke.
- Avoid sweeping the Blur tool over large empty transparent areas—`openCanvas 7.0.25` does **not** skip transparent pixels and runs full multi-core work even on an empty layer.

### 1.2 Launch openCanvas at `Below Normal` Priority (For Multitasking Artists)
If openCanvas Blur strokes cause your music player, Discord/voice chat, reference viewer, web browser, streaming encoder, or screen reader to stutter:

- **Safe Method:** Launch `oC7.exe` at **`Below Normal`** priority **before openCanvas initializes** (for example via the future Performance Companion's `Multitasking` profile, or via a standard Windows shortcut using `cmd.exe /c start "" /belownormal "C:\Program Files\PGN\openCanvas7\oC7.exe"` while leaving CPU affinity unrestricted).
- **Verified Benefit (`[Live oC7.exe]`):** Cuts foreground desktop contention (`work p95`) by **`79–81%`** on the 16-thread reference system.
- **Honest Trade-Offs:**
  - Does **not** reduce total CPU usage or fan noise.
  - Increases Blur post-release recovery time by **`~15–19%`** under heavy strokes.
  - If a `Normal`-priority background task (such as a Windows Defender scan or video render) starts running heavily, openCanvas will yield CPU cleanly and feel slower until that background task finishes.

---

## 2. Tweaks to AVOID (Empirically Proven Unsafe or Useless)

Do **not** apply the following commonly suggested Windows performance tweaks to `openCanvas 7.0.25`:

| Common Tweak | Measured Result on `openCanvas 7.0.25` | Why You Should Avoid It |
|---|---|---|
| **Task Manager -> "Set Affinity" (restricting CPU cores)** | **`14–21×` higher Pen CPU**, `4.6–6.3 s` input ghosting, **permanent hang at 14/16 logical CPUs** | openCanvas keeps a fixed worker pool (`15` workers on a 16-thread CPU) that ignores affinity masks and deadlocks/livelocks when threads outnumber available cores. |
| **Changing Priority in Task Manager or Process Lasso WHILE openCanvas is running** | **Reproducible permanent application freeze** | Windows updates threads sequentially during `SetPriorityClass`, creating a brief priority gap that can permanently lock openCanvas's spinning workers—risking unsaved artwork! |
| **Setting Priority to `Idle` (`Low`)** | Severe stroke-drain regression | Starves openCanvas's UI and workers excessively. |
| **Setting Priority to `Above Normal`, `High`, or `Realtime`** | Zero Blur improvement; worse desktop responsiveness (`High`/`Realtime` risk total OS input lockup) | Blur already saturates all workers; raising priority only starves Windows input, tablet drivers, and desktop apps. |
| **Windows Efficiency Mode (`EcoQoS`)** | `<= 1.1%` difference, `+36%` more preemptions | Does not throttle busy-waiting or lower CPU work. |
| **Windows Graphics Settings -> "High Performance GPU" or HAGS** | **Zero effect (`0.00%` GPU usage)** | `openCanvas 7.0.25` does 100% CPU software brush math and Win32 GDI presentation (`0` Direct3D/DXGI calls). |
| **Third-party DLL injectors, unofficial binary patches, or disabling Windows Security** | High crash, corruption, and security risk | Permanently out of scope (`NO-GO`). Never disable Windows Defender or SmartScreen. |

---

## 3. What to Do If openCanvas Freezes

1. **Wait 5–10 seconds first:** Heavy `150–300 px` Blur strokes normally queue `1–3 seconds` of CPU work after you lift the pen. Do not force-close immediately.
2. **Check whether affinity or a third-party process manager interfered:** If you run an automated CPU-management utility (such as a game booster, affinity manager, or dynamic priority switcher), add `oC7.exe` to its **exclusion list** so it never changes `oC7.exe`'s affinity or priority at runtime.
3. **Never change priority to try to "unstick" a frozen session:** In testing, restoring affinity or priority externally could **not** break a worker-synchronization deadlock once triggered.
4. **Save frequently (`Ctrl+S`)** and use backup copies when working extensively with large Blur brushes.
