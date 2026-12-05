---
id: BL-6292
title: Finish FTP multi PORT upload when no data connection arrives and no positive preliminary reply (case 594, libtest 591)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Ftp.UnitLibrary, Curl.Original.Protocol.Ftp.UnitTests, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed:
---
# BL-6292 — Finish FTP multi PORT upload when no data connection arrives and no positive preliminary reply (case 594, libtest 591)

## Goal

Upstream cases test594 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: curl did not finish within 20 seconds.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test594: test594 fails: curl did not finish within 20 seconds
- curl 8.23.0 source to compare: tests/libtest/lib591.c, lib/ftp.c (active mode accept timeout).
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [ ] upstream test594 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 793bf4d2 3e765149.
- 2026-12-03: Blocked by the lane. Case 594 is listed unconditionally in curl 8.23.0 tests/data/DISABLED (line 30; measured in the vendored 8.23.0 data), so upstream never runs it. ADR-0706 (BL-2795) found 8.22.0 cannot give its verify: exit 28 then QUIT contradicts lib/ftp.c (ftp_done_status clears ctl_valid for a timeout, so no QUIT), and real curl exits 12 after 120 s with no QUIT. Curl's own timing was fixed under BL-2796 and is pinned by FtpProtocolHandlerTimeLimitTests. Re-measured today: curl did not finish within 20 s because the accept timer plus the 60 s control-reply wait run, as curl's does. No product change makes it pass without a fake QUIT. Unblock: Stewart closes or rewords the first criterion (accept case 594 as upstream-disabled), or a later curl release drops 594 from DISABLED.
- 2026-12-03: Doing -> Blocked. Upstream disables case 594 (DISABLED line 30 in 8.23.0, ADR-0706); its verify contradicts curl's source. Needs Stewart to close or reword the criterion.
- 2026-12-03: Blocked -> Deferred. Decided by Claude under Stewart's delegation: upstream 8.23.0 tests/data/DISABLED lists 594, so curl never runs it and faking a QUIT after a timeout would break libcurl parity (ADR-0706). The gap item should measure excluded; the gap tool will be taught to skip DISABLED cases.
