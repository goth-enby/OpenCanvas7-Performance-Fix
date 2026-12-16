# User Guide — OpenCanvas 7 Performance Companion

**Maintainer:** `goth-enby`  
**Official Repository:** https://github.com/goth-enby/OpenCanvas7-Performance-Fix  
**Optional Support:** https://ko-fi.com/goth_enby

> **Unofficial Community Project:** This is an independent personal community project developed and maintained by `goth-enby`. It is **not affiliated with, endorsed by, or supported by PGN Inc. (portalgraphics)** or the developers of openCanvas.
>
> **Source vs. Executable Availability:** Plain-text source code ([src/OC7Companion.cs](../src/OC7Companion.cs)) is published for review and local compilation ([BUILD.md](BUILD.md)). **No pre-built executable (`.exe`) or portable ZIP package is published yet** pending manual verification ([MANUAL_VERIFICATION_REGISTER.md](MANUAL_VERIFICATION_REGISTER.md)) and separate release authorization.

---

## 1. What This Utility Does (and Does Not Do)

The **OpenCanvas 7 Performance Companion** is a free, lightweight, portable Windows utility designed to help digital artists monitor `openCanvas 7` safely and launch it with verified pre-initialization priority profiles.

### Included Features
- **Safe Pre-Initialization Launch Profiles:**
  - **Standard (`Normal` priority, full CPU affinity):** Launches `oC7.exe` with default Windows scheduling.
  - **Multitasking (`Below Normal` priority, full CPU affinity):** Sets `Below Normal` priority *before* `oC7.exe` initializes so every worker thread starts cleanly at uniform priority. Reduces foreground desktop latency (`~79–81%` lower foreground `work p95` on the reference host) when running music, browsers, streaming software, or assistive tools alongside openCanvas, with the honest trade-off of `~15–19%` longer post-release Blur decay on heavy strokes.
- **Read-Only Telemetry:** Displays verified process identity (PID, start time, `7.0.25` SHA-256 check), priority class, full processor affinity check across your system's logical processors, CPU utilization, absolute CPU time, working memory, thread count, background UI ping, and advisory workload state.
- **Non-Destructive Hang Diagnostics:** Captures a read-only JSON snapshot of openCanvas thread activity (`Export Hang Diagnostics`) without ever closing or modifying an openCanvas session containing artwork.
- **Practical Brush Guidance:** Built-in `Guidance & Limits` tab documenting verified brush `Effect` reductions and unsafe external tweaks to avoid.

### Strict Safety Guarantees
- Never modifies `oC7.exe`, never injects DLLs, never modifies process memory, and never installs drivers.
- Never installs mouse, keyboard, or stylus hooks.
- Never switches process priority while openCanvas is already running (`SetPriorityClass` is omitted completely because mid-stroke switching can deadlock `oC7.exe`).
- Never restricts openCanvas processor affinity (and refuses to launch if the companion itself was started with restricted affinity).
- Never automatically closes or terminates openCanvas.

---

## 2. Building Locally & Future Portable Installation

- **Available Today (Build from Source):** Compile [src/OC7Companion.cs](../src/OC7Companion.cs) locally with built-in Windows `csc.exe` using the single command in [BUILD.md](BUILD.md) (zero third-party dependencies, no Administrator privileges required).
- **Future Portable ZIP Release (Currently Held):** Once manual verification and release authorization are completed:
  1. **Install:** Extract the portable ZIP archive into any user-writable folder (no installer and no Administrator privileges required).
  2. **Configure Path:** Launch `OC7Companion.exe`. If `oC7.exe` is installed in a custom folder, click **Browse...** (`Alt+B`) to select `oC7.exe`. Your path is saved locally in `%LOCALAPPDATA%\OpenCanvas7PerformanceCompanion\settings.json`.
  3. **Remove:** Close `OC7Companion.exe`, delete the extracted folder, and optionally delete `%LOCALAPPDATA%\OpenCanvas7PerformanceCompanion\`. Zero Windows registry keys, services, or system drivers are created.

---

## 3. Transparent Unsigned Executable Notice

If pre-built portable ZIP releases are distributed in the future, `OC7Companion.exe` is currently an **unsigned** community `.NET` executable (no commercial Authenticode certificate).

- Because the binary is unsigned, Windows Defender SmartScreen may display an "Unknown Publisher" notice when downloaded from the internet.
- **Do NOT disable Windows Defender SmartScreen, Windows Security, or antivirus protections.**
- Instead, you are encouraged to:
  1. Verify the downloaded file's SHA-256 checksum against the published `CHECKSUMS.sha256` file from the official GitHub Release (`Get-FileHash -Algorithm SHA256 .\OC7Companion.exe`), **or**
  2. Build `OC7Companion.exe` directly from the audited plain-text C# source file (`src\OC7Companion.cs`) using Windows's built-in `csc.exe` compiler as documented in `BUILD.md`.

---

## 4. Keyboard Shortcuts & Accessibility

- `Tab` / `Shift+Tab` — Move logically across all interactive controls.
- `Ctrl+Tab` / `Ctrl+Shift+Tab` — Switch between `Monitor & Launch`, `Guidance & Limits`, and `About & Credits`.
- `F5` — Refresh telemetry immediately.
- `Alt+B` (`Browse...`), `Alt+S` (`Launch Standard`), `Alt+M` (`Launch Multitasking`), `Alt+D` (`Export Hang Diagnostics`), `Alt+R` (`Refresh`), `Esc` / `Alt+C` (`Close`).
- Supports Windows High Contrast themes dynamically and displays explicit text prefixes (`[OK]`, `[INFO]`, `[WARNING]`, `[ERROR]`, `[FAULT]`, `[BLOCKED]`) alongside color cues.

---

## 5. Optional Voluntary Support

This utility is free to download and use. If you find it helpful, optional donations support independent software development, accessibility initiatives, and future engineering research:

- **Ko-fi:** https://ko-fi.com/goth_enby

*Donations are entirely voluntary and do not unlock additional functionality.*
