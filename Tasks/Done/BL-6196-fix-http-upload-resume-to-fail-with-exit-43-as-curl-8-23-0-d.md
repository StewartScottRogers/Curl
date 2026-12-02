---
id: BL-6196
title: Fix HTTP upload resume to fail with exit 43 as curl 8.23.0 does (upstream 33, 426, 1001, 1041)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6191]
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests, Curl.Cli.UnitLibrary, Curl.Cli.UnitTests, Curl.Console.UnitTests, Curl.Engine.UnitTests/ManagedEasyTransferTests.Callbacks.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6196 — Fix HTTP upload resume to fail with exit 43 as curl 8.23.0 does (upstream 33, 426, 1001, 1041)

## Goal

Curl rejects an HTTP upload resume (`-C` with `-T`, `--data`) the way curl 8.23.0 does, and upstream cases 33, 426, 1001 and 1041 pass again.

## Context

BL-6191 re-vendored the upstream test data at `curl-8_23_0` and took upstream cases 33, 426, 1001, 1041 off `PassingUpstreamCases.txt` because their expectations changed in 8.23.0. test33 and test1041 expect no request and exit 43 `curl: (43) HTTP upload cannot be resumed`; test426 expects that message where Curl prints `curl: cannot mix --continue-at with --data`; test1001 expects `Content-Range: bytes 0-4/0` where Curl sends `0-4/5`. Measure real curl 8.23.0 with `Record-CurlExchange.ps1` before pinning output; the touches are a best guess from the symptom, widen them as the lane rules allow.

## Acceptance criteria

- [x] Upstream cases 33, 426, 1001, 1041 pass and are back on `PassingUpstreamCases.txt`.
- [x] Each fix has a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Decided by Claude under Stewart's delegation, ADR-1531. Only curl 8.22.0 was available, so the upstream 8.23.0 expectations are the pin. `-T` with `-C N` or `-C -` fails exit 43 once connected (HttpUploadResume); `-d`/`-F` with `-C N` is refused at setup with the same message (CommandLineRefusal.ContinueAtWithBody); the Digest/NTLM probe sends `Content-Range: bytes R/0`. Touches widened to the CLI, Console and Engine tests that pinned the old exit 2 and resume behaviour (no other Doing task names them). Linux/macOS: no platform-dependent output. Measure-CodeQuality for the Http and Cli libraries: 0 failing members.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: e0e25180 02de8c5f 44447f62.
- 2026-12-02: Doing -> Done. Upload resume fails exit 43; cases 33, 426, 1001, 1041 back on the ratchet
