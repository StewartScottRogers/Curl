---
id: BL-7629
title: Count a preemptive proxy Digest answer under -Z as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Hosts/Curl/Curl.Console.UnitTests/CurlCompositionProxyTests.ParallelDigest.cs]
requirement: none
created: 2026-12-29
completed: 2026-12-30
---
# BL-7629 — Count a preemptive proxy Digest answer under -Z as curl does

## Goal

Under `-Z`, a preemptive proxy Digest answer carries the `nc` curl 8.24.0 sends.

## Context

Measured during BL-7622: under `-Z` curl's preemptive proxy answer counts `nc=00000002`; Curl sends `00000001`.

## Acceptance criteria

- [x] The `nc` values of curl 8.24.0 and Curl are the same for two `-Z` transfers through one Digest proxy, pinned by a unit test.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Session lane 2, 2026-12-30. Does not reproduce; no product code changed, so no library's gates moved. Pinned in
`CurlCompositionProxyTests.ParallelDigest.cs` (2 tests pass).

Measured, curl 8.24.0 (Windows, official build) against Curl at e0205a296a: both send the same `nc` under `-Z` for two URLs (each transfer `00000001`
after its own 407, `--proxy-digest` and `--proxy-anyauth`, keep-alive and `Connection: close`, `--parallel-max 1`), and the preemptive answer is
`00000002` in both for `--retry` after a 503, an empty reply or a short body, and for a `-L` redirect. A refused reconnect gives `00000001` in both.
The scenario BL-7622 saw the difference in was not recorded and was not found. Linux was not measured (no platform-dependent code involved in the pin).
Separate difference in connection count filed as BL-7642.

## Log

- 2026-12-29: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 3fe8797a c271975f efc6e1b7.
- 2026-12-30: Doing -> Done. CI run 52744836850 passed
