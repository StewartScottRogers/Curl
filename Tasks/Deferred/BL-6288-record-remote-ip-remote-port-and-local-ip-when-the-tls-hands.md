---
id: BL-6288
title: Record remote_ip, remote_port and local_ip when the TLS handshake fails or times out (cases 5029 and 5030)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.cs, Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.EndPoints.cs, Curl.Engine.UnitTests, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed:
---
# BL-6288 — Record remote_ip, remote_port and local_ip when the TLS handshake fails or times out (cases 5029 and 5030)

## Goal

Upstream cases test5029, test5030 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: -w remote_ip is empty after a failed TLS handshake.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test5029: test5029 fails: <verify><stdout> differs at byte 13 (line 1): expected "remote_ip == 127.0.0.1\n", got "remote_ip == \n" - 1: "remote_ip == 127.0.0.1\n" - 2: "remote_port == 8990\n" - 3: "local ip == 127.0.0.1\n" - 4: "time_connec...
  - test5030: test5030 fails: <verify><stdout> differs at byte 13 (line 1): expected "remote_ip == 127.0.0.1\n", got "remote_ip == \n" - 1: "remote_ip == 127.0.0.1\n" - 2: "remote_port == 8993\n" - 3: "local ip == 127.0.0.1\n" + 1: "remote_ip =...
- curl 8.23.0 source to compare: lib/connect.c, lib/url.c (conn->primary), tests/data/test5029, test5030.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [ ] upstream test5029 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test5030 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Deferred. Duplicate of BL-6266 (in Doing), which closes test5029 and test5030 for GF-0113.
