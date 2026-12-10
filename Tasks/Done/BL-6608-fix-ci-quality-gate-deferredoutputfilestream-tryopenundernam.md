---
id: BL-6608
title: Fix CI quality gate: DeferredOutputFileStream.TryOpenUnderNameAsync branch coverage on Windows
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console/DeferredOutputFileStream.cs, Hosts/Curl/Curl.Console.UnitTests/DeferredOutputFileStreamOpenUnderNameTests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6608 — Fix CI quality gate: DeferredOutputFileStream.TryOpenUnderNameAsync branch coverage on Windows

## Goal

`DeferredOutputFileStream.TryOpenUnderNameAsync` is at 100% line and branch coverage on Windows, so the CI `Quality gates (windows-latest)` job passes.

## Context

CI runs 48421548575, 48425430410, 48438149714 and 48447396376 on `work/dark-factory` fail the quality job with one member: `DeferredOutputFileStream.TryOpenUnderNameAsync (async)` at `Hosts/Curl/Curl.Console/DeferredOutputFileStream.cs:498`, line 100%, branch 87.5%. BL-6599 added its tests. The uncovered branch is the false side of `OperatingSystem.IsWindows()` in `if (OperatingSystem.IsWindows() && RawByteFileName.HoldsEscapedByte(newPath))`: the quality job runs only on Windows, so that side never runs there. `DiskWriteOutFileOpener` already solves the same problem with an injected `isWindows` flag (`isWindows || !RawByteFileName.HoldsEscapedByte(path)`); follow that pattern, with production callers passing `OperatingSystem.IsWindows()`, so behaviour is unchanged.

## Acceptance criteria

- [x] `TryOpenUnderNameAsync` no longer calls `OperatingSystem.IsWindows()` directly; whether names holding an escaped byte are refused is decided by a value given to `DeferredOutputFileStream`, and every production construction passes `OperatingSystem.IsWindows()`.
- [x] `DeferredOutputFileStreamOpenUnderNameTests` has tests for both values on every platform: refused (no warning, no file, failed write length recorded) and not refused (the file is opened under that name).
- [x] `Measure-CodeQuality.ps1 -Library Curl.Console` reports 0 failing members.
- [x] `dotnet build` is clean and the `Curl.Console.UnitTests` fast tests pass.

## Notes

New constructor parameter `refusesEscapedByteNames` (default false, no branch); `CreateOutputFileStream` passes `OperatingSystem.IsWindows()`. FitnessStd381Tests used the old Windows-only default, so both its tests now pass the value explicitly and lost their OSCondition.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 8559a24d 5fd04205 55505c5d 3499aedf.
- 2026-12-09: Doing -> Done. Escaped-byte refusal is injected; Measure-CodeQuality Curl.Console reports 0 failing members
