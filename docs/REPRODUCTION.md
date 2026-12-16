# Non-Invasive Reproduction Instructions (`[Observed on Unmodified openCanvas 7.0.25]`)

**Maintainer:** `goth-enby`  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

These steps allow independent reviewers and PGN engineers to reproduce the verified Blur CPU saturation, brush `Effect` scaling, and `Normal` vs. `Below Normal` priority trade-offs using **standard built-in Windows tools only** (`wpr.exe` / Windows Performance Analyzer), without modifying `openCanvas 7.0.25` or risking user artwork.

---

## 1. Prerequisites & Isolation Safeguards

- **Software:** Unmodified retail `openCanvas 7.0.25` (64-bit Windows, e.g., `C:\Program Files\PGN\openCanvas7\oC7.exe`) and built-in Windows Performance Recorder (`wpr.exe`, included in Windows 10/11).
- **Use a Disposable Canvas Only:** Never benchmark on personal artwork.
- **Ensure Experimental Isolation:**
  - Close concurrent builds, media encoders, games, virtual-controller utilities, and input-remapping apps.
  - Keep Windows Defender enabled (do **not** disable security software); simply check via Task Manager / ETW that no active scan overlaps the 12-second capture window.
  - Keep full system processor affinity (`0xFFFF` on 16-LP systems) and do **not** test affinity restrictions or mid-stroke priority switching on any session with unsaved work.
  - **Remember:** `0` dropped WPR events does **not** prove isolation—always inspect per-process CPU totals in the resulting trace to verify no unrelated process ran during the window.

---

## 2. Disposable Canvas Setup

1. Launch `openCanvas 7.0.25` at default `Normal` priority (full affinity).
2. Create a new blank canvas: **`1080 × 1790 px`**, **`350 dpi`**, zoom **`100.0%`**.
3. On the bottom layer (**`Painted`**), draw five horizontal solid black bars across the center using `Pen 80 px`.
4. Add a completely empty layer on top (**`Transparent`**).
5. Select the **Blur** tool (test `25 px E100`, `150 px E100`, `150 px E50`, `150 px E25`, `150 px E10`, and `Pen 150 px` as control).

---

## 3. Lean Zero-Drop WPR Profile & Capture Procedure

Heavy built-in WPR profiles (such as `GPU.Verbose` with `SystemCall` floods) can drop millions of events during busy-wait Blur storms. Use a lean custom `.wprp` profile capturing:
- Kernel providers: `Loader`, `ProcessThread`, `CSwitch`, `SampledProfile` (with stacks enabled)
- Optional non-SystemCall graphics providers (for GPU/DWM verification): `Microsoft-Windows-Direct3D11`, `Microsoft-Windows-DXGI`, `Microsoft-Windows-D3D10Level9`, `Microsoft-Windows-Dwm-Core`, `Microsoft-Windows-Win32k` (without full `SystemCall` flood).

### Capture Steps (Per Trial — Elevated PowerShell Prompt for `wpr.exe`)
1. Start recording:
   ```powershell
   wpr.exe -start ".\ZeroDropOC7.wprp!CPUProfile" -filemode
   ```
2. Ensure `openCanvas 7` has foreground focus and wait **`2.0–2.5 s`** idle.
3. Perform a **`4.0 s`** continuous smooth figure-8 / Lissajous sweep across the center of the canvas (`~125 Hz` pointer motion).
4. Release the pointer and wait **`>= 4.5 s`** untouched so post-release CPU backlog drains completely.
5. Stop and save the trace:
   ```powershell
   wpr.exe -stop ".\trial_blur150_e100.etl"
   ```
6. Press `Ctrl+Z` in openCanvas to restore the disposable canvas before the next trial.

---

## 4. What to Verify in Windows Performance Analyzer (WPA)

1. **Event Integrity:** Confirm **`0` dropped events** in trace properties and inspect `CPU Usage (Sampled)` by process to verify no competing process ran during the capture window.
2. **Active Worker Count:** Expand `oC7.exe` thread CPU breakdown; verify **`15` busy worker threads** on a 16-LP host during Blur strokes vs. `0` saturated workers during `Pen 150 px`.
3. **Kernel vs. Application Split:** Inspect module attribution inside `oC7.exe`:
   - `Blur 25 px E100`: majority of samples (`~72%`) inside `ntoskrnl.exe`.
   - `Blur 150 px E100`: majority of samples (`~76%`) inside `oC7.exe`.
4. **Post-Release Decay:** Measure elapsed milliseconds from pointer release until `oC7.exe` total CPU drops back to `< 5%`.
5. **Pre-Initialization `Below Normal` Comparison:** Close `openCanvas`, relaunch via `cmd.exe /c start "" /belownormal "C:\Program Files\PGN\openCanvas7\oC7.exe"` (full affinity, counterbalanced `AB/BA` pairs), and run a lightweight foreground responsiveness probe alongside Blur `25 px E100` to observe foreground `work p95` improvement alongside post-release decay change.

---

## 5. Reproducing Performance Companion Validation

See [BUILD.md](BUILD.md) for single-command compilation of `OC7Companion.cs` and built-in `--self-test-topology` (`11/11` PASS) and P/Invoke safety verification.
