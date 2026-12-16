# Draft Release Notes — OpenCanvas 7 Performance Companion `v0.2.0`

> **STATUS: DRAFT — NOT PUBLISHED.**  
> No public executable release is authorized yet. Publication requires completion or formal disposition of the 13 outstanding manual verification items ([MANUAL_VERIFICATION_REGISTER.md](MANUAL_VERIFICATION_REGISTER.md)) and completion of the final provenance, licensing, and distribution audit.

---

## Overview

**OpenCanvas 7 Performance Companion (`v0.2.0`)** is a free, lightweight, portable, non-administrator Windows desktop **mitigation utility** for `openCanvas 7.0.25`.

This utility does **not** patch or modify `openCanvas 7` and does **not** eliminate internal Blur brush CPU saturation. Instead, it provides safe pre-initialization launch profiles, ultra-lightweight read-only process telemetry, non-destructive hang diagnostics, and evidence-backed brush guidance.

---

## Included Features

- **Safe Pre-Initialization Launch Profiles (`CreateProcessW`):**
  - **Standard (`Normal` priority, full CPU affinity)**
  - **Multitasking (`Below Normal` priority, full CPU affinity)** — protects concurrent desktop apps (`~79–81%` lower foreground `work p95` latency on the 16-LP reference system; honest trade-off: `+15–19%` longer post-release Blur decay, zero CPU reduction).
  - Automatically refuses launch if `oC7.exe` is already running (`exit=10`) or if the companion itself inherited a restricted CPU affinity mask (`exit=13`).
- **Ultra-Lightweight Read-Only Monitoring:**
  - Verified at **`0.03998%`** average steady-state host CPU over a 5-minute live endurance run (`< 0.05%` target), `0.062 ms` average UI ping, `0` handle leaks, and `100.00%` (`299/299`) observer accuracy.
  - Dynamic multi-topology logical-processor and processor-group detection (no hardcoded core counts or affinity masks).
  - Configurable `oC7.exe` path saved locally in `%LOCALAPPDATA%\OpenCanvas7PerformanceCompanion\settings.json`.
- **Non-Destructive Hang Diagnostics:** Exports a valid RFC-8259 JSON thread snapshot without modifying or terminating openCanvas.
- **Accessibility & High-DPI Support:** WCAG-AA contrast (`>= 6.5:1`), dynamic Windows High-Contrast `SystemColors` adaptation, explicit non-color status prefixes (`[OK]`, `[INFO]`, `[WARNING]`, `[ERROR]`, `[FAULT]`, `[BLOCKED]`), keyboard navigation and shortcuts, and scrollable responsive layout (`100%–200%`).
- **Strict Safety Architecture:** Zero binary/memory/driver modification, zero DLL injection, zero runtime priority switching (`SetPriorityClass` omitted), zero input/stylus hooks (`SetWindowsHookEx` omitted), and zero automatic termination of user artwork.

---

## Key Reliability & Accessibility Fixes Since Initial Candidate (`rc1 -> rc2`)

- Fixed absent-target telemetry returning `IDENTITY_UNVERIFIED` between 3-second scans (`D1`).
- Fixed malformed JSON float formatting in exported hang diagnostics (`D2`).
- Added pre-launch inherited restricted-affinity refusal guard (`exit=13` / `[BLOCKED]`) (`D3`).
- Upgraded standard colors to WCAG-AA, added High-Contrast `SystemColors` support, and added explicit text prefixes (`D4`).
- Fixed `150%` and `200%` DPI control wrapping and scrolling across all tabs (`D5`).

---

## Transparent Unsigned Executable Notice & Verification

Pre-built portable ZIP releases (if published) contain an **unsigned** community `.NET Framework 4.x` executable (`OC7Companion.exe`), which may display a Windows Defender SmartScreen "Unknown Publisher" notice.

- **Do NOT disable SmartScreen, Windows Defender, or any Windows security protection.**
- Verify the release archive and binary against the published `CHECKSUMS.sha256` file:
  ```powershell
  Get-FileHash -Algorithm SHA256 .\OC7Companion.exe
  ```
- Or compile directly from the plain-text `src\OC7Companion.cs` source file using Windows's built-in `csc.exe` compiler ([BUILD.md](BUILD.md)).

*(Candidate `v0.2.0-rc2` reference hashes — subject to final binary release audit:)*
- `src/OC7Companion.cs` (published SPDX-MIT source): `D0D5F4DF314BCB78465F9854A87EEA3490F63B7AFD66F4A9E9D7BF18D90C0067`
- `build/OC7Companion.exe` (`v0.2.0-rc2` internal RC — **NOT PUBLISHED YET**): held pending manual verification (`M01`–`M13`) and separate executable release authorization.

---

## Known Limitations & Pending Verification

- See [KNOWN_LIMITATIONS.md](KNOWN_LIMITATIONS.md) for hardware/statistical scope and upstream boundaries.
- Before finalizing public distribution, verify resolution status of the 13 manual checks tracked in [MANUAL_VERIFICATION_REGISTER.md](MANUAL_VERIFICATION_REGISTER.md).

---

## Unofficial Project Disclaimer & Optional Support

Developed and maintained independently by **goth-enby**, unaffiliated with **PGN Inc. (portalgraphics)** or the developers of openCanvas. Free to download and use; optional voluntary donations via [Ko-fi](https://ko-fi.com/goth_enby) do not unlock additional functionality.
