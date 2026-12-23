# TracePC

**Understand what your Windows PC is doing.**

TracePC is an offline, read-only desktop diagnostic utility built with C#,
.NET, WinUI 3, Windows APIs/WMI and SQLite. The interface presents measurements
with contextual explanations rather than claiming to optimize your PC.

> **0.1.0 source preview.** This repository contains working implementation code,
> not a dashboard mockup. A complete Windows build, visual QA and live hardware
> validation are still required before distributing binaries. No installer,
> portable EXE or screenshots of a running instance are included in this source
> archive; the build script and workflow generate distribution artifacts.

## Features

| View | Implementation |
| --- | --- |
| Overview | CPU time deltas, physical RAM, busiest GPU engine, dedicated GPU memory, busiest physical disk, combined disk I/O, combined interface throughput, ACPI thermal zones and uptime |
| Processes | CPU, working set, private bytes, executable metadata, parent PID on inspection, search, sorting, offline embedded signature trust and publisher |
| Memory | Physical used/available, commit/limit, cache, standby, hardware-reserved estimate, compressed memory if provider exposes it |
| Network | PID-owned TCP4/TCP6 connections and UDP4/UDP6 bound endpoints via IP Helper |
| Diagnostics | Evidence, severity, confidence and recommended next steps for memory pressure, sustained CPU/GPU/disk load, temperature and possible sustained private-memory growth; temporary-location activity heuristic |
| Startup | Run/RunOnce registry entries, Startup folders, visible Windows services, boot/logon scheduled tasks |
| Hardware | Windows build, CPU, GPU, disk, RAM modules, locally installed driver versions and reported signed status |
| History | SQLite aggregate metrics; local retention; pause, clear, ranges and CPU/RAM/GPU graph |
| Reports | Export an allowlisted redacted HTML or JSON snapshot with aggregate readings and finding categories |

The interface is dark by default with a light mode, compact sidebar, color-coded
findings, process inspection and time-series charts. Actual Windows screenshots
should be added after the first successful launch; this project does not include
fabricated screenshots.

## Requirements

- Windows 10 version 2004 (build 19041) or later, or Windows 11.
- x64 or ARM64 Windows. x64 is the intended first validation target.
- .NET 8 SDK for the source build; Visual Studio 2022 with the **WinUI application development** / **Windows application development** workload and Windows SDK.
- Inno Setup 6 (optional, for installation packaging).
- Internet access to restore NuGet packages and build; no internet needed by the app after installation.
- Use a standard non-elevated account. Some Windows counters or protected process metadata will be unavailable by design.

This branch pins .NET 8 and explicit package versions. Review runtime support and
dependency advisories before distributing a public production release.

## Build from source

Open PowerShell in the repository root:

```powershell
dotnet --info
dotnet run --project tests/TracePC.Tests -c Release
dotnet run --project tests/TracePC.Windows.Tests -c Release
dotnet build src/TracePC.App/TracePC.App.csproj -c Release -r win-x64 -p:Platform=x64
```

For a portable self-contained distribution:

```powershell
.\scripts\build.ps1 -Architecture x64
```

Unzip `dist/TracePC-x64-portable.zip` to a folder and launch
`TracePC.App.exe`. Keep the adjacent runtime files; it is not a single-file
EXE. To also build the user-level installer after installing Inno Setup:

```powershell
.\scripts\build.ps1 -Architecture x64 -Installer
```

The installer is written to `dist/TracePC-x64-setup.exe`. The generated
binaries are unsigned. Verify and sign release binaries before public
distribution; an unsigned installer may trigger SmartScreen.

The architecture parameter also accepts `arm64`. ARM64 packaging and
runtime must be validated on ARM64 hardware.

### GitHub Actions

Create a GitHub repository, extract this archive, commit the contents of the
TracePC directory (including hidden `.github` files), and push. The bundled
workflow runs the core checks on Ubuntu and Windows builds on Windows runners.
Successful workflow runs upload a portable ZIP and installer for each architecture.
The workflow has not been executed in this development environment.

```powershell
git init
git add .
git commit -m "Initial TracePC source preview"
git branch -M main
git remote add origin https://github.com/YOUR-USERNAME/TracePC.git
git push -u origin main
```

## Accuracy and limitations

- Missing or unsupported measurements display an unavailable value, never a
  simulated reading. CPU and network rate need two samples.
- CPU is normalized across all logical processors. GPU indicates the busiest
  reported engine, not a vendor-wide composite percentage. Dedicated GPU
  memory is the aggregate of returned adapter counters.
- The thermal collector uses ACPI zones, which are often unavailable or
  unrelated to CPU/GPU die temperature. TracePC does not assert thermal
  throttling from temperature alone.
- Per-process network **connections** are implemented; exact per-process byte
  rates/ETW accounting are not yet implemented. Interface traffic can include
  virtual adapters; aggregates are directional totals, not Internet speed.
- RAM counters have different definitions and may overlap. Compressed memory
  depends on the provider; installed-minus-usable RAM is only an estimate.
- Process metadata may be inaccessible or race with process exit. File
  descriptions and publishers are descriptive, not reputation scores.
  Embedded signature checks use WinVerifyTrust cache-only policy; catalog
  signatures and online revocation/reputation checks are not implemented.
- Startup entries and driver versions are inventory, not boot impact or
  verified latest-driver comparisons. A complete startup inventory can require
  additional privileges and providers.
- No malware classification, remote scanning, process termination, automatic
  optimization or similar system modification. Findings are heuristics, not
  proof of malware, leaks, bottlenecks, or device failure.
- No continuous per-process historical database: aggregate metrics persist; recent
  process samples are retained in memory while TracePC runs for growth analysis.
- Real Windows resource overhead, sensor coverage, accessibility, high-DPI
  layouts, and installer behavior have not been measured. WMI collection occurs
  off the UI thread and is paced; low overhead is a goal, not a verified claim.

## Privacy

Local database: `%LOCALAPPDATA%\TracePC\history.db`. Samples are saved
approximately every 15 seconds while recording and pruned after seven days
on subsequent writes. Pause stops new writes; clear removes saved history.
No automatic process identifiers or endpoints are persisted to the database.
Reports omit process labels, paths, PIDs, network endpoints and arbitrary
raw evidence. They still include timestamp and aggregate system capacity.
Review before sharing. The uninstaller does not automatically remove the local
history folder.

## Repository layout

- `src/TracePC.Core`: model types, deterministic diagnostic rules, reporting.
- `src/TracePC.Windows`: native collection, WMI, inventory, networking, SQLite.
- `src/TracePC.App`: WinUI 3 interface.
- `tests/`: executable deterministic checks and Windows smoke tests.
- `scripts/`: publish and Inno Setup packaging.
- `docs/VALIDATION.md`: verification record and Windows test checklist.

## Roadmap

1. Validate Windows launch, UI rendering, data fidelity and installer.
2. Migrate to a supported runtime for production; sign installer and binaries,
   audit dependencies, and capture real screenshots.
3. Add optional permission-aware ETW traffic rates, hardware sensor providers
   and measured clock-frequency throttling signals.
4. Add verified vendor driver information, catalog trust, richer historical
   views, startup timing evidence and accessibility/performance testing.

MIT licensed. Third-party dependencies retain their own licenses; review
redistribution requirements before publishing release binaries.
