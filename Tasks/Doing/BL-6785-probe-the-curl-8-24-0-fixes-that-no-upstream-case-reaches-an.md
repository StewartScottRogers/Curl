---
id: BL-6785
title: Probe the curl 8.24.0 fixes that no upstream case reaches and file a Fix task for each difference
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Documentation/Planning/Curl-8.24.0-Fixes.md]
requirement: none
created: 2026-12-16
completed:
---
# BL-6785 - Probe the curl 8.24.0 fixes that no upstream case reaches and file a Fix task for each difference

## Goal

Each curl 8.24.0 fix that no vendored upstream case can run is measured against this repository's build and either shown as already in Curl or given a Fix task.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. BL-6748 measured the fixes it could reach with a loopback server and listed the remaining ones in `Documentation/Planning/Curl-8.24.0-Fixes.md` under "Not yet measured". Their upstream cases are skipped by the harness (a `<postcheck>` perl line, a libtest or unit program with no port) or do not exist, so the gap run cannot see them. For each one read the upstream change between `curl-8_23_0` and `curl-8_24_0`, run Curl (loopback servers, `Record-CurlExchange.ps1`, `file://`), and either write the file and line it is already in or file a task that quotes the fix and names the exit code or bytes expected.

## Acceptance criteria

- [ ] Every row under "Not yet measured" in `Documentation/Planning/Curl-8.24.0-Fixes.md` says "already in Curl" with a file and line or a probe command and its output, or names the BL-#### filed for it.
- [ ] `Documentation/Planning/Curl-8.24.0-Fixes.md` has no row left under "Not yet measured".
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [ ] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: bff455d6 a40cced6 095c3e65 b1ad44ec.
