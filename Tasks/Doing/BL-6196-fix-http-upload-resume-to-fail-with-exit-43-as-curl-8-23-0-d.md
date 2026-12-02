---
id: BL-6196
title: Fix HTTP upload resume to fail with exit 43 as curl 8.23.0 does (upstream 33, 426, 1001, 1041)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6191]
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-02
completed:
---
# BL-6196 — Fix HTTP upload resume to fail with exit 43 as curl 8.23.0 does (upstream 33, 426, 1001, 1041)

## Goal

Curl rejects an HTTP upload resume (`-C` with `-T`, `--data`) the way curl 8.23.0 does, and upstream cases 33, 426, 1001 and 1041 pass again.

## Context

BL-6191 re-vendored the upstream test data at `curl-8_23_0` and took upstream cases 33, 426, 1001, 1041 off `PassingUpstreamCases.txt` because their expectations changed in 8.23.0. test33 and test1041 expect no request and exit 43 `curl: (43) HTTP upload cannot be resumed`; test426 expects that message where Curl prints `curl: cannot mix --continue-at with --data`; test1001 expects `Content-Range: bytes 0-4/0` where Curl sends `0-4/5`. Measure real curl 8.23.0 with `Record-CurlExchange.ps1` before pinning output; the touches are a best guess from the symptom, widen them as the lane rules allow.

## Acceptance criteria

- [ ] Upstream cases 33, 426, 1001, 1041 pass and are back on `PassingUpstreamCases.txt`.
- [ ] Each fix has a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- [ ] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: e0e25180 02de8c5f 44447f62.
