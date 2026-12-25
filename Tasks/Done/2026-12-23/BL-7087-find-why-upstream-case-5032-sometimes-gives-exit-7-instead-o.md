---
id: BL-7087
title: Find why upstream case 5032 sometimes gives exit 7 instead of 28
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitTests, Conformance/Harness/Curl.Conformance.UnitLibrary]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7087 — Find why upstream case 5032 sometimes gives exit 7 instead of 28

## Goal

Upstream case 5032 gives exit 28 on every run on Windows.

## Context

Seen by the lane on BL-7071 (2026-12-22): in 3 of 11 full runs of `Curl.Conformance.UnitTests` on Windows, both attempts gave exit 7. The cause is unknown; the machine was loaded on purpose in some of those runs. That lane also reports that the fix of BL-6294 (thread-pool starvation) stops helping under high memory load, so check that first.

## Acceptance criteria

- [x] The cause is named in Notes, with how it was reproduced.
- [x] The case passes in 20 full runs in a row on Windows.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Commit 3538a03402. Cause: a fault of the harness, not of Curl. The sws stand-in's `stream` mode filled every read at memory speed and completed it synchronously, so `HttpProxyTunnel.DiscardBodyAsync` could read case 5032's whole 1,000,000,000-byte `407` body; the tunnel then failed as refused (exit 7). Only the `-m 2` timer firing before the drain ended gave exit 28, and a timer is run by the thread pool, so on a loaded machine it can be late. Reproduced on Windows with the unfixed stand-in built in Release and the case's `--max-time` temporarily raised to 18: exit 7 after about 7 s. (A Debug build of the same did not finish the drain within 20 s on a loaded machine.) That the timer was late in the three failing runs is inferred, not observed. Fix: each streamed read now takes at least 1 ms of the server's clock and carries one 30-byte string, as sws's socket write does, so the body cannot be read whole; the case still checks that `-m` ends a CONNECT while the body keeps arriving. 20 full `Curl.Conformance.UnitTests` runs in a row passed. No ADR.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 7e8e7dbf 24812316 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51253904162 passed on Windows, Linux and quality; macOS tests are skipped
