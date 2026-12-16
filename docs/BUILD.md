# Reproducible Build Instructions — OpenCanvas 7 Performance Companion

**Developer & Project Maintainer:** `goth-enby`  
**Official Repository:** https://github.com/goth-enby/OpenCanvas7-Performance-Fix  
**Source License:** MIT License ([../LICENSE](../LICENSE)) · **Documentation License:** CC BY 4.0 ([LICENSE-DOCS.md](LICENSE-DOCS.md))  
**Binary Release Status:** Plain-text source code is published; pre-built `.exe` / portable ZIP releases remain held pending manual verification ([MANUAL_VERIFICATION_REGISTER.md](MANUAL_VERIFICATION_REGISTER.md)).

---

## 1. Prerequisites

- **Operating System:** Windows 10 or Windows 11 (64-bit).
- **Compiler:** Built-in Windows `.NET Framework 4.x` C# compiler (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`).
- **External Dependencies:** **None.** Zero NuGet packages, zero third-party DLLs, zero Visual Studio SDKs, and zero paid dependencies are required.

---

## 2. Building from Source

From Windows PowerShell in the directory containing `src\OC7Companion.cs`:

```powershell
New-Item -ItemType Directory -Force -Path .\build | Out-Null
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /optimize+ `
  /r:System.Windows.Forms.dll `
  /r:System.Drawing.dll `
  /out:.\build\OC7Companion.exe `
  .\src\OC7Companion.cs
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }
```

---

## 3. Verifying Your Build

### 3.1 Verify Assembly Metadata & SHA-256 Checksum

```powershell
Get-FileHash -Algorithm SHA256 .\src\OC7Companion.cs, .\build\OC7Companion.exe
[System.Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path .\build\OC7Companion.exe)) |
  Select-Object ProductName, CompanyName, FileVersion, ProductVersion, LegalCopyright
```

Expected metadata for `v0.2.0-rc2`:
- `ProductName`: `OpenCanvas 7 Performance Companion`
- `CompanyName`: `goth-enby`
- `FileVersion`: `0.2.0.2`
- `ProductVersion`: `0.2.0-rc2`
- `LegalCopyright`: `Copyright (c) 2026 goth-enby. Unaffiliated with PGN Inc. (portalgraphics).`

*(Note: `.NET` PE timestamps and MVIDs vary slightly across independent compilations; verify source integrity via the SHA-256 of `src\OC7Companion.cs` and compare any future published ZIP executable against the release `CHECKSUMS.sha256` file.)*

### 3.2 Run Built-In Multi-Topology Self-Test

```powershell
.\build\OC7Companion.exe --self-test-topology
```
Expected output concludes with `TOPOLOGY_SUMMARY=11/11` and exit code `0`.

### 3.3 Confirm Zero Runtime Priority-Switching or Input-Hook Imports

```powershell
Select-String -Path .\src\OC7Companion.cs -Pattern 'DllImport.*(SetPriorityClass|SetProcessAffinityMask|TerminateProcess|SetWindowsHookEx)'
```
Expected output: empty (`0` matches).

---

## 4. Command-Line Options

- `--oc7 "<path\to\oC7.exe>"` — Override the configured openCanvas executable path for the current session.
- `--settings-file "<path\to\settings.json>"` — Use a portable settings JSON file instead of `%LOCALAPPDATA%\OpenCanvas7PerformanceCompanion\settings.json`.
- `--diag-dir "<path>"` — Override output directory for read-only hang diagnostic JSON exports.
- `--poll-ms <int>` — Override polling interval in milliseconds (minimum `250`, default `1000`).
- `--launch-profile standard|multitasking` — Headless pre-initialization launcher (exit `0` launched, `10` refused because target is already running, `12` missing executable, `13` refused because companion inherited restricted CPU affinity).
- `--self-test-topology` — Runs the 11-case multi-topology affinity formatter self-test.

---

## 5. Building the Independent Clean-Room Research Prototypes

The standalone clean-room research prototypes in `research-prototypes/` are separate engineering benchmarks (they do **not** touch or modify `openCanvas 7`) and build with the same built-in `csc.exe` compiler:

```powershell
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:exe /optimize+ /out:.\build\SyncArchModel.exe .\research-prototypes\SyncArchModel.cs
& $csc /nologo /target:exe /optimize+ /unsafe+ /out:.\build\GpuBrushBench.exe .\research-prototypes\GpuBrushBench.cs
```
