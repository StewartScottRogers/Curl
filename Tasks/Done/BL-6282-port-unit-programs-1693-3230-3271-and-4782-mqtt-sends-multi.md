---
id: BL-6282
title: Port unit programs 1693, 3230, 3271 and 4782 (MQTT sends, multi timer, resolve override, Schannel shutdown) and their cases to the ratchet
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitProgram.UnitLibrary/UnitPrograms.Transport.cs, Curl.Conformance.UnitProgram.UnitTests/UnitProgramsTransportTests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6282 — Port unit programs 1693, 3230, 3271 and 4782 (MQTT sends, multi timer, resolve override, Schannel shutdown) and their cases to the ratchet

## Goal

Upstream cases test1693, test3230, test3271, test4782 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: Curl has no port of unit1693 / unit3230 / unit3271 / unit4782.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test1693: test1693 is skipped: Curl has no port of unit1693
  - test3230: test3230 is skipped: Curl has no port of unit3230
  - test3271: test3271 is skipped: Curl has no port of unit3271
  - test4782: test4782 is skipped: Curl has no port of unit4782
- curl 8.23.0 source to compare: tests/unit/unit1693.c, unit3230.c, unit3271.c, unit4782.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [x] upstream test1693 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test3230 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test3271 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test4782 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

- Ported as `Curl.Conformance.UnitProgram.UnitLibrary/Transport/` (one file per program, registered in `UnitPrograms.Transport.cs`; tests in `Curl.Conformance.UnitProgram.UnitTests/Transport/`, one file per program rather than the guessed `UnitProgramsTransportTests.cs`). The csproj gained the `Curl.Original.Protocol.Mqtt.UnitLibrary` reference unit1693 needs.
- unit1693: `MqttProtocolHandler` over a scripted `IConnection` that drains each packet through the C program's four send scripts (a send is one awaited write in Curl, so would-block steps are retried inside the write); unit3230: the engine multi handle's timer callback (`ManagedCurlEngine.CreateMulti`) with a held transfer's `CURLOPT_TIMEOUT` standing in for the admin handle's expiry; unit3271: `ResolveOverrides` (long host names, replacement, permanence); unit4782: `SslStreamConnection` (Schannel-matching) closing a real in-process TLS session whose client writes are held, split, never completing or failing (`ScriptedWriteStream`).
- Each program has no Curl-side counterpart of some C internals (pollset direction, admin-handle expiry, SChannel token bookkeeping); the class docs say which check stands in for which.
- Upstream cases 1693, 3230, 3271, 4782 each ran through `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"`: passed 1, skipped 0. Appended to PassingUpstreamCases.txt.
- Measured: whole-solution `dotnet build` 0 warnings, 0 errors; `Curl.Conformance.UnitProgram.UnitTests` 326 passed, 7 skipped (the Windows-gated ones aside); `Curl.Conformance.UnitTests` fast 4450 passed, 109 skipped; `Measure-CodeQuality.ps1 -Library Curl.Conformance.UnitProgram.UnitLibrary`: the full script run reached its own test projects and all passed; the final scoring used the library's own test project coverage (`-SkipTestRun -ResultsDirectory`, because the full run takes about 7 minutes per attempt): line 100, branch 100, 552 members, 0 failing, max complexity 10.
- Unit programs sources read from curl-8_23_0 `tests/unit/unit<n>.c`.

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: af120e49 8df9d763 5f73825d 04dfa31d 3e765149.
- 2026-12-03: Doing -> Done. Four unit programs ported; upstream 1693, 3230, 3271, 4782 pass and are on the ratchet
