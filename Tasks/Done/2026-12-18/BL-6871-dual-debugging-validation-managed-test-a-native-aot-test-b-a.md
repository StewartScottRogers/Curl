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
completed: 2026-12-17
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

- [x] `Test-ManagedDebugging.ps1` and `Test-NativeAotDebugging.ps1` exist, run on Windows, and pass (output in Notes); Linux/macOS parts run in `release.yml`.
- [x] Each script fails if symbols are missing or mismatched, or Source Link / disassembly is unavailable.
- [x] The developer document exists, covers managed and native debugging and Native AOT limits, and is linked from README and DOWNLOAD.md.
- [x] The release workflow refuses to push packages when either test fails.

## Notes

- Test A: `Validation/DebuggingChecks/Test-ManagedDebugging.ps1` (+ `.sh`). Packs Curl.Api and Libcurl, then per package: .snupkg beside .nupkg; every assembly has a PDB at the same path; PDB id (GUID+stamp) equals the assembly CodeView record; Source Link JSON maps to raw.githubusercontent.com/StewartScottRogers/Curl/<commit>/* and the commit equals the nuspec commit; main assembly PDB has sequence points; with `-ResolveSourceUrl` a real source URL answers 200; a JIT (non-AOT) consumer built from the packed packages is run with DOTNET_JitDisasm and must print listings for Curl.Api.CurlClient and Libcurl.Easy.CurlEasy methods.
- Test A found a real defect in BL-6868's snupkg: the bundled UnitLibrary PDBs were at the root of the .snupkg (TargetPath "/%(Filename).pdb"), not under lib/net10.0/ beside their DLLs (the earlier check matched by name only). Fixed in Directory.Build.props (TargetPath="%(Filename).pdb"); the PDBs now sit at lib/net10.0/<name>.pdb.
- Test A Windows run: "Surly.Curl.Api: 104 of 104 assemblies have a matching PDB with Source Link to commit 0997587ce2e2f3431a4982bedbf5f2d28ec31c18 / Surly.Libcurl: 35 of 35 ... / Source Link URL answered 200 / JIT disassembly: 45 methods listed / PASS: Test A".
- Test B: `Validation/DebuggingChecks/Test-NativeAotDebugging.ps1` (+ `.sh`). Reuses Test-AotConsumer.ps1 (new `-PublishDirectory` parameter keeps the publish folder) to pack, publish with PublishAot and -warnaserror, and run the native binary; then Save-NativeSymbols.ps1 (BL-6869, ADR-1655) must find the symbol file and match its identifier; then a Curl method is found through the symbols and disassembled with the platform tool (Windows dumpbin /disasm via vswhere; Linux readelf -sW on the .dbg then objdump -d on the range; macOS nm on the dSYM then otool -tV at the address). Fails with no symbol or no instructions. Source line records are reported as information only.
- Test B Windows run: "AotConsumer.exe identifier: 7A29E858-4FAA-4C27-8016-D8C0C8FDEEFD-3 / AotConsumer.pdb identifier: 7A29E858-4FAA-4C27-8016-D8C0C8FDEEFD-3 / Disassembly of Curl_Api_Curl_Api_CurlClient__CreateEasy (24 instructions): push r15 ... / PASS: Test B: the native AOT binary for win-x64 runs, its native symbols match it, and a Curl method disassembles." The Linux (readelf/objdump) and macOS (nm/otool) branches could not run locally; they run in release.yml on their runners.
- Failure paths: Test A failed (137 problems, then the JIT pattern problem) while being developed, so the "missing PDB" and "no JIT disassembly" failures are exercised; Save-NativeSymbols' mismatch and missing-file failures were shown in BL-6869.
- Document: Documentation/Developer/Debugging-NuGet-And-Native-AOT.md (managed and native debugging steps, symbol locations, supported platforms, Native AOT limits); linked from README.md (.NET section) and DOWNLOAD.md (Debug the native binaries).
- release.yml: new job `validate-debugging` (win-x64, linux-x64, osx-arm64) runs Test A (with -ResolveSourceUrl on tags and master) and Test B; the `release` job (GitHub release and nuget.org push) `needs` it with validate-aot-consumer. Root `dotnet build Curl.slnx`: 0 warnings, 0 errors.

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 27eecc62 7c53f1aa dc55733d fdfb1087.
- 2026-12-17: Doing -> Done. Test A and Test B debugging checks, developer document and release gates done
