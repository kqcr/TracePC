# Validation record

## Executed in Linux development environment

- .NET SDK 8.0.428: compiled core and ran all 13 deterministic checks.
- Cross-target compiled the Windows collector library.
- Compiled application C# code against actual WinUI projection assemblies using
  a temporary generated-member shim outside this repository. This only verifies
  C# type/member compatibility; it does not compile XAML or prove launch.
- Ran database tests with actual SQLite through a temporary Linux-compatible
  harness referencing the Windows collector assembly: all three checks passed.
- Attempted full Windows app compilation; it did not complete on Linux.
  No Windows UI was executed. No screenshot or Windows binary is claimed.

## Windows acceptance checklist (not executed)

1. Build Release x64 on Windows and launch as a standard user. Confirm each
   navigation item, dark/light mode, resize behavior, scroll, buttons and search.
2. Compare CPU and physical memory to Task Manager across idle and controlled load.
   Allow for sample-window differences. Confirm unknown counters are shown as such.
3. Verify GPU engine and memory against Task Manager GPU engines; check
   integrated-only, discrete and dual-GPU cases separately.
4. Transfer a local file and run a disk operation. Confirm disk rates and
   network rates respond; validate interface inclusion.
5. Compare TCP/UDP entries to `Get-NetTCPConnection` and
   `Get-NetUDPEndpoint` as permitted. Test IPv6 and rapid process exit.
6. Verify a known embedded-signed Windows executable and an unsigned local
   executable. Confirm no malware verdict or hidden trust failures.
7. Compare startup entries and services to Task Manager and Task Scheduler.
   Verify that read-only access cannot accidentally change system state.
8. Open hardware and memory on restricted accounts with missing sensors.
9. Run application for 10+ minutes under ordinary load; inspect history, pause,
   clear, restart and export. Review report for identifying details.
10. Measure idle overhead and worst-case collection latency, UI accessibility,
    100–200% DPI, keyboard navigation, and high process-count machines.
11. Install and uninstall the generated installer in a clean Windows VM; launch
    the self-contained portable distribution without a preinstalled .NET runtime.
12. Repeat on ARM64 actual hardware; sign packages before public release.

Record screenshots and observed values in a new issue/PR, never in a simulated
UI. Revisit any discrepancy before marking the release production-ready.
