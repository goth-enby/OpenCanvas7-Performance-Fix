# Community Frequently Asked Questions (FAQ)

**Maintainer:** `goth-enby`  
**Repository:** https://github.com/goth-enby/OpenCanvas7-Performance-Fix  
**Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))

---

### Q1: Does this project fix or patch openCanvas 7's Blur CPU bug?
**No.** This project has **not** repaired openCanvas 7's underlying brush engine and does **not** distribute modified executables, DLL injectors, hooks, or binary patches (`NO-GO`). Eliminating the internal worker busy-wait saturation requires an authorized source-code update from **PGN Inc. (portalgraphics)**. The Performance Companion is strictly a non-invasive **mitigation and monitoring utility**.

### Q2: Why isn't an executable available to download yet?
Because the Performance Companion (`v0.2.0-rc2`) is currently classified **`CONDITIONALLY READY`** pending **13 manual verification items** ([Outstanding Manual Verification Register](MANUAL_VERIFICATION_REGISTER.md))—including physical drawing tablet tests, Windows Narrator testing, live Windows scaling/High Contrast checks, and physical sleep/resume testing—plus a final provenance, privacy, and distribution audit.

### Q3: Is the Performance Companion safe for my unsaved artwork?
Yes, by architecture:
- It never modifies `oC7.exe`, never injects code, and never alters process memory or Windows drivers.
- It never switches process priority on an already-running `oC7.exe` (`SetPriorityClass` is completely absent from the binary's P/Invoke imports).
- It refuses to launch a new profile if `oC7.exe` is already running, and refuses to launch if the companion itself inherited a restricted CPU affinity mask.
- It never automatically closes or terminates openCanvas.

### Q4: Why can't the Companion automatically switch priority between strokes?
In controlled experiments, calling `SetPriorityClass` while openCanvas workers were active triggered a **permanent application freeze** (`M07`). Even idle-gated runtime switching (`GENUINE_IDLE`) proved unsafe in synthetic boundary tests (`53–100%` TOCTOU race collisions against rapid brush input, delayed post-stroke flushes, stippling, and observer stalls). Setting priority *only once before process initialization* via `CreateProcessW` avoids every runtime transition race completely.

### Q5: Why does lowering Blur `Effect` help when `Below Normal` priority does not reduce CPU?
- **`Below Normal` priority** changes *when Windows schedules openCanvas relative to other apps*—so your browser, music player, or screen reader stays responsive (`-79%` to `-81%` foreground latency)—without changing how much work openCanvas's Blur routine performs.
- **Lowering `Effect` (`100 -> 50 -> 25 -> 10`)** actually reduces the blur computation work itself (`-13.8%` to `-33.7%` CPU and `-28.1%` to `-82.5%` post-stroke lag at `150 px`).

### Q6: Can Windows GPU settings or a faster graphics card speed up openCanvas 7.0.25?
**No.** Zero-drop GPU and ETW profiling proved `openCanvas 7.0.25` performs **100% of brush computation on the CPU** (`0` Direct3D 11, DXGI, OpenGL, OpenCL, or Vulkan calls; `0.00%` hardware GPU usage; `0.00 MB` VRAM) and presents through Win32 GDI redirection into Windows DWM (which already runs smoothly at `< 5%` GPU). External Windows graphics settings cannot redirect CPU software loops onto a GPU.

### Q7: Will the Companion interfere with my drawing tablet or stylus (Windows Ink / Wintab)?
Architecturally, `OC7Companion.exe` contains **zero** input hooks (`SetWindowsHookEx` absent), zero `RegisterRawInputDevices`, zero `WM_POINTER` interception, and zero `Wintab32.dll` imports. However, physical drawing tablet verification (`M01`–`M06`) is still **`PENDING`** and is not claimed from code inspection alone.

### Q8: Will Windows Defender SmartScreen warn about an unsigned executable if a ZIP is released later?
Yes—any newly compiled unsigned `.NET` executable downloaded from the internet typically triggers a Windows Defender SmartScreen "Unknown Publisher" notice. **Never disable SmartScreen or Windows Security.** Once a public release is approved, you will be able to verify the official `CHECKSUMS.sha256` file or compile `OC7Companion.exe` directly from the single plain-text `src/OC7Companion.cs` file using Windows's built-in `csc.exe` compiler ([BUILD.md](BUILD.md)).

### Q9: Why was AI used during this project, and how can I trust the numbers?
AI tools were used extensively under human direction by `goth-enby` for implementation, profiling scripts, automated testing, and documentation (see the **Development Transparency** notice in [README.md](../README.md)). Every reported performance figure comes from zero-drop WPR/ETW captures and scripted test logs, contaminated early claims were explicitly audited and retracted rather than hidden, and unexecuted manual tests (`M01`–`M13`) are openly flagged as `PENDING`.

### Q10: Is this project free? Do donations unlock extra features?
Everything in this repository is **100% free to download and use**. Optional Ko-fi donations ([https://ko-fi.com/goth_enby](https://ko-fi.com/goth_enby)) are entirely voluntary and never unlock extra features or restrict functionality.
