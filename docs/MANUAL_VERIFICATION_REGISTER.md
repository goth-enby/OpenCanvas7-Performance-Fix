# Outstanding Manual Verification Register (`OC7Companion` `v0.2.0-rc2`)

**Maintainer:** `goth-enby`  
**Release Candidate:** `OC7Companion.exe` `v0.2.0-rc2` (`SHA-256: E9940544EBFC6DF14FC7EDE231BC92491A5DA826A818F8ED7824C420EC267053`)  
**Current Status:** **`13 / 13` ITEMS REMAIN `PENDING`** *(None of the items below have been executed manually or marked as passed.)*

> **Verification Policy:** Automated tests and architectural inspection cannot substitute for physical drawing-tablet interaction, human screen-reader evaluation, live Windows display/theme switches, physical power state transitions, or interactive UAC elevation. Every item below remains explicitly **`PENDING`** until executed on physical hardware with disposable canvases.

---

## Manual Verification Matrix

| ID | Category | Test Requirement | Status | Automated / Architectural Context |
|---|---|---|---|---|
| **M01** | Stylus | Windows Ink pressure-sensitive drawing (Pen & Blur, Standard & Multitasking profiles) | **`PENDING`** | Binary contains `0` input/pointer hooks (`SetWindowsHookEx=False`); physical pen test not yet run. |
| **M02** | Stylus | Wintab mode drawing & cursor alignment *(if a Wintab driver is installed; N/A otherwise)* | **`PENDING`** | Binary contains `0` `Wintab32.dll` imports; no Wintab driver present on reference host during automated testing. |
| **M03** | Stylus | Rapid brush strokes & intermittent stippling (60 s continuous test) | **`PENDING`** | Background polling runs passively at `1 Hz` (`0.040%` CPU); physical tap/stroke feel requires human check. |
| **M04** | Stylus | Extended drawing session (15–30 minutes on disposable canvas) | **`PENDING`** | 5-minute automated idle endurance run passed (`0` leaks); live extended drawing session not yet run. |
| **M05** | Stylus | Canvas navigation (Spacebar pan, zoom, rotation, undo, tablet express keys) | **`PENDING`** | Zero keyboard/mouse hooks exist in binary; live navigation ergonomics not yet tested. |
| **M06** | Stylus | Multi-application focus switching (openCanvas <-> browser/reference <-> Companion) | **`PENDING`** | Uses read-only `GetForegroundWindow()`; stylus focus resumption requires live tablet confirmation. |
| **M07** | Accessibility | Complete keyboard-only walkthrough across all 3 tabs (`Tab`, `Ctrl+Tab`, `F5`, mnemonics, `Esc`) | **`PENDING`** | Sequential `TabIndex` and mnemonics verified in code; visual focus traversal requires human check. |
| **M08** | Accessibility | Windows Narrator (`Win+Ctrl+Enter`) full announcement audit across all 3 tabs & status log | **`PENDING`** | `AccessibleName`/`AccessibleDescription` verified in code; live Narrator listening pass not yet run (evaluate `.NET 4.8` UIA config switch). |
| **M09** | Accessibility | NVDA screen-reader pass *(optional — NVDA not installed on reference host)* | **`PENDING`** | Not installed during automated session; test if available or mark N/A with disclosure. |
| **M10** | Accessibility | Live Windows OS Contrast Theme (before launch and live theme toggle while running) | **`PENDING`** | Simulated High-Contrast mode verified (`SystemColors` + `UserPreferenceChanged`); live OS Contrast Theme not yet toggled. |
| **M11** | Display / DPI | Live Windows OS Display Scaling (`125%`, `150%`, `200%`, `PerMonitorAwareV2`) | **`PENDING`** | Simulated `125%`, `150%`, and `200%` font scaling visually verified with `0` clipping; live OS DPI switch not yet run. |
| **M12** | Power Lifecycle | Physical system Sleep (S3 / Modern Standby `>= 45 s`) and Resume while monitoring disposable `oC7.exe` | **`PENDING`** | 30-second wall-clock jump guard implemented in observer; physical sleep/resume not executed. |
| **M13** | Permissions | Live UAC-elevated disposable `oC7.exe` monitored by non-elevated Companion | **`PENDING`** | Simulated Error `5` (`ACCESS_DENIED_ELEVATED`) passed (`R10`); live interactive UAC target not yet run. |
