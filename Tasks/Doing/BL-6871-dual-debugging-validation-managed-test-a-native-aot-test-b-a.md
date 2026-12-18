---
id: BL-6871
title: Dual debugging validation (managed Test A, Native AOT Test B) and developer documentation of NuGet debugging and Native AOT limits
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6868, BL-6869, BL-6870]
touches: [Validation/DebuggingChecks, Documentation/Developer/Debugging-NuGet-And-Native-AOT.md]
requirement: none
created: 2026-12-17
completed:
---
# BL-6871 — Dual debugging validation (managed Test A, Native AOT Test B) and developer documentation of NuGet debugging and Native AOT limits

## Goal

Two independent, repeatable debugging checks exist and pass — Test A (managed: NuGet symbols, Source Link, stepping, breakpoints, managed disassembly) and Test B (Native AOT: native compile, run, native symbols, disassembly, source-level where supported) — and developer documentation explains NuGet debugging, Native AOT publishing and its limits.

## Context

Part 4 of 4 of Stewart's "Native AOT compatibility + NuGet debugging" requirement (2026-12-17); depends on BL-6868 (snupkg + Source Link), BL-6869 (native symbols) and BL-6870 (AOT consumer). Test A must not stand in for Test B.

Automate everything a script can prove, and document the interactive steps precisely:
- Test A (`Validation/DebuggingChecks/Test-ManagedDebugging.ps1`): a normal (JIT) consumer referencing the packed packages; verify the `.snupkg` PDB matches the assembly (PDB id / CodeView), the PDB's Source Link JSON maps a known source file to a raw.githubusercontent URL for the commit, and the URL resolves for a pushed commit; document Visual Studio / VS Code / `dotnet-dump`-free steps for breakpoints, stepping and managed disassembly.
- Test B (`Validation/DebuggingChecks/Test-NativeAotDebugging.ps1`): publish the BL-6870 consumer AOT; verify the native symbol file matches (BL-6869 identifiers), the binary runs, and disassembly is available with the platform tool (`dumpbin /disasm` on Windows, `objdump -d` on Linux, `otool -tV` on macOS) for a known Curl symbol; document native debugger steps (VS / WinDbg, gdb/lldb) including source-level where supported.
- Scripts are PowerShell with `.sh` launchers; no Python; no new packages.
- `Documentation/Developer/Debugging-NuGet-And-Native-AOT.md`: how consumers debug Surly packages, where symbols live (nuget.org symbol server, release assets), Native AOT publishing (`dotnet publish` only, never build/pack), supported OS/architectures for native assets, and every Native AOT limitation found. Link it from the README's NuGet section and `DOWNLOAD.md`.
- Add the release rule to `release.yml` or the release skill: no package ships unless Test A, Test B (automated parts) and BL-6870 pass.

## Acceptance criteria

- [ ] `Test-ManagedDebugging.ps1` and `Test-NativeAotDebugging.ps1` exist, run on Windows, and pass (output in Notes); Linux/macOS parts run in `release.yml`.
- [ ] Each script fails if symbols are missing or mismatched, or Source Link / disassembly is unavailable.
- [ ] The developer document exists, covers managed and native debugging and Native AOT limits, and is linked from README and DOWNLOAD.md.
- [ ] The release workflow refuses to push packages when either test fails.

## Notes

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 27eecc62 7c53f1aa dc55733d fdfb1087.
