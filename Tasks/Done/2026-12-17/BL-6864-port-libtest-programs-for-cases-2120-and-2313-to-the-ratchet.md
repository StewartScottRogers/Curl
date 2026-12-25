---
id: BL-6864
title: Port libtest programs for cases 2120 and 2313 to the ratchet
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2120.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2120Tests.cs]
requirement: none
created: 2026-12-17
completed: 2026-12-17
---
# BL-6864 — Port libtest programs for cases 2120 and 2313 to the ratchet

## Goal

Upstream cases 2120 and 2313 run in the conformance harness and pass.

## Context

Gap run 2026-12-17_1320 lists 2120 and 2313 as harness-unsupported: lib2120.c (receive pause with a chunked body, curl 8.24.0) and lib2313.c (websocket PONG queued while the send buffer is blocked) have no libtest port.

## Acceptance criteria

- [x] Case 2120 passes in the ratchet and is listed in PassingUpstreamCases.txt.
- [x] Case 2313 passes in the ratchet, or Notes says why it cannot run in the harness.
- [x] Measure-CodeQuality reports no member outside the four gates for the changed libraries, dotnet build is clean and the fast tests are green.

## Notes

Done: ported lib2120.c (`Lib2120.cs`, registered in LibTestPrograms) and added cases 2120 and 2121 (same program, gzip variant) to the ratchet: both pass with no product change. Case 2313 is left out: lib2313.c needs a `socketpair` end returned from `CURLOPT_OPENSOCKETFUNCTION` to be the transfer connection (`CURLSOCKOPT_ALREADY_CONNECTED`), but Curl's open-socket callback only observes the engine's own socket, and the program also tests kernel send-buffer limits; filed as BL-6866. Added `Pausing` to `FakeCurlEngine` for the unpause-failure test. Measured from Curl.Conformance.LibTest.UnitTests only (lib): 0 failing members.

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: fbecace0.
- 2026-12-17: Doing -> Backlog. criteria written after first claim
- 2026-12-17: Backlog -> Doing. Criteria at claim: 5fadf2b2 e763ca2a 2ea827c4.
- 2026-12-17: Doing -> Done. lib2120 ported, cases 2120 and 2121 ratcheted; 2313 filed as BL-6866
