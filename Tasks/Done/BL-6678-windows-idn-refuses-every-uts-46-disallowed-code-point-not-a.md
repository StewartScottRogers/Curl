---
id: BL-6678
title: Windows IDN refuses every UTS 46 disallowed code point, not an approximation (STD-405 follow-up)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/CurlUrlHostNameMapping.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6678 — Windows IDN refuses every UTS 46 disallowed code point, not an approximation (STD-405 follow-up)

## Goal

On Windows, a host name containing any code point UTS #46 marks disallowed exits 3, as System32 curl (WinIDN `IdnToAscii`) does, not only the characters BL-6635 measured.

## Context

BL-6635 (fitness finding STD-405, review 2026-12-10T1200, ADR-1607) made the Windows path of `CurlUrlHostNameMapping.cs` turn the characters WinIDN refuses into U+FFFD, which `CurlUrlHost` refuses with exit 3. The repository has no UTS #46 disallowed table, so the refused set is the measured characters plus a Unicode-category approximation; a disallowed code point outside that approximation is still converted on Windows. Build the disallowed set by hand from the UTS #46 mapping table (IdnaMappingTable.txt, the Unicode version WinIDN on Windows 11 follows) as a compact range table, base class library only, and measure System32 curl.exe for a sample of code points the approximation misses before pinning them.

## Acceptance criteria

- [x] A compact range table of UTS #46 disallowed code points lives in its own file, with a comment naming the source table and its Unicode version.
- [x] On Windows, a host containing a disallowed code point outside BL-6635's approximation exits 3; at least three such code points are pinned in `FitnessStd405Tests` (or a new test file) after measuring System32 curl.exe.
- [x] Linux and macOS host handling is unchanged; `FitnessStd405Tests` still passes.
- [x] `dotnet build -warnaserror` is clean and the changed code keeps 100% line and branch coverage and complexity <= 10.

## Notes

Cause: approximation. Fix: CurlUrlHostNameDisallowedRanges (Unicode 15.1.0 disallowed ranges) plus U+180F; ADR-1607 updated. Test: FitnessStd405DisallowedTableTests. Measured System32 curl.exe 8.23.0: all sampled code points exit 3. Linux/macOS unchanged.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 128c3636 6aeca87d 69299baa ac2f57ed.
- 2026-12-10: Doing -> Done. Windows IDN refuses every UTS 46 disallowed code point via a Unicode 15.1 range table (ADR-1607)
