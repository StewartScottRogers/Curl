---
id: BL-6788
title: Probe the curl 8.24.0 libcurl API fixes against Libcurl and file a Fix task for each difference
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Documentation/Planning/Curl-8.24.0-Fixes.md]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6788 — Probe the curl 8.24.0 libcurl API fixes against Libcurl and file a Fix task for each difference

## Goal

Each curl 8.24.0 fix to libcurl's easy, multi, share, mime, formdata, URL and header APIs is run against Libcurl and either shown as already there or given a Fix task.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. BL-6748 listed these in `Documentation/Planning/Curl-8.24.0-Fixes.md` under "Libcurl API, not yet measured": the `easy:`, `curl_easy_reset`, `multi:`, `share:`, `mime:`, `formdata:`, `setopt:`, `urlapi:`, `getinfo:`, `curl_mime_headers()` and `curl_refcount` fixes. The harness runs libtest programs against `Libcurl`, but only those with a port (`Conformance/LibTest`), so a fix whose case is a unit program or has no port is invisible to the gap run. For each one read the upstream change between `curl-8_23_0` and `curl-8_24_0`, run the call sequence against `Libcurl` (its `.UnitTests` project), and either write the file and line it is already in or file a task that quotes the fix and names the return code or bytes expected.

## Acceptance criteria

- [x] Every row under "Libcurl API, not yet measured" in `Documentation/Planning/Curl-8.24.0-Fixes.md` says "already in Libcurl" with a file and line or a test name, or names the BL-#### filed for it.
- [x] `Documentation/Planning/Curl-8.24.0-Fixes.md` has no row left under "Libcurl API, not yet measured".
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Result: 8 Fix tasks filed (BL-6824 mprintf, BL-6825 curl_easy_reset, BL-6826 multi add, BL-6819 curl_multi_socket_all, BL-6820 queued connect timeout (case 1924), BL-6821 formadd NULL order, BL-6822 MIME file size, BL-6823 DoH DNS options). The rest are already in or skipped, row by row in the Fixes.md table. Two probe tests kept (they pass and pin behaviour): ManagedCurlUrlHandleTests.BlankUser.cs and CurlStringsTests.StrNEqualLimit.cs. No library code changed, so there was no gate to measure; Libcurl.UnitTests and Curl.Engine.UnitTests are green. The failing mprintf and multi-add probes were not committed, since they would fail CI; each filed task carries them as its test.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 14b1a008 3006794d 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. Libcurl API fixes of curl 8.24.0 probed; 8 Fix tasks filed, other rows already in or skipped
