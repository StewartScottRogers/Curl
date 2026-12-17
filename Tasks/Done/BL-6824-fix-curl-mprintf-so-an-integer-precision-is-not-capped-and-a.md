---
id: BL-6824
title: Fix curl_mprintf so an integer precision is not capped and a star width followed by digits is invalid, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Libcurl/Libcurl/Misc/Printf, Hosts/Libcurl/Libcurl.UnitTests/Misc/Printf/CurlPrintfTests.Curl8240.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6824 — Fix curl_mprintf so an integer precision is not capped and a star width followed by digits is invalid, as curl 8.24.0

## Goal

curl_mprintf in Libcurl prints an integer precision of any size and refuses a width that is both '*' and digits, as curl 8.24.0.

## Context

Found by BL-6788 (curl 8.24.0 fixes, `Documentation/Planning/Curl-8.24.0-Fixes.md`). Upstream `mprintf: do not cap integer precision at the work buffer size [261]` (commit 2422492830) and `mprintf: reject a '*' width followed by digits [259]` (fb7b4b8a5a) added checks to `tests/libtest/lib557.c`. Probed against `Libcurl` on 2026-12-16 with `CurlPrintf.MSNPrintf` into a 1024-byte buffer:

- `"%.400d"` with 7 must return 400 (399 zeros then `7`); Libcurl returns 325.
- `"%410.400x"` with 0xab must return 410 (10 spaces, 398 zeros, `ab`); Libcurl returns 335.
- `"%*128d"` and `"%*2147483647d"` with arguments 1, 2 must return 0 (the format is invalid, nothing is written); Libcurl throws `IndexOutOfRangeException` from `PrintfFormatParser.ClaimSizeArgument` (PrintfFormatParser.cs line 263).

Start in `Hosts/Libcurl/Libcurl/Misc/Printf` (`PrintfNumberWriter.cs`, `PrintfFormatParser.cs`).

## Acceptance criteria

- [x] A test in `Libcurl.UnitTests` (`CurlPrintfTests.Curl8240.cs`) shows `CurlPrintf.MSNPrintf(buffer, "%.400d", 7)` returns 400 and writes 399 zeros then `7`.
- [x] A test shows `MSNPrintf(buffer, "%410.400x", 0xab)` returns 410 and writes 10 spaces, 398 zeros and `ab`.
- [x] A test shows `MSNPrintf(buffer, "%*128d", 1, 2)` and `MSNPrintf(buffer, "%*2147483647d", 1, 2)` each return 0 and throw nothing.
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on the changed libraries reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

The existing lib557 port (`CurlPrintfTests.Lib557.cs`) pins none of these.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 325f98a7 7dc5ae4c b8da7adc b65a25f1.
- 2026-12-16: Doing -> Done. curl_mprintf prints uncapped integer precision and rejects '*' width followed by digits, as curl 8.24.0
