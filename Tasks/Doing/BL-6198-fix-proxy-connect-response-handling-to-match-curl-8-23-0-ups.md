---
id: BL-6198
title: Fix proxy CONNECT response handling to match curl 8.23.0 (upstream 750, 1428)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6191]
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-02
completed:
---
# BL-6198 — Fix proxy CONNECT response handling to match curl 8.23.0 (upstream 750, 1428)

## Goal

Curl's proxy CONNECT matches curl 8.23.0, and upstream cases 750 and 1428 pass again.

## Context

BL-6191 re-vendored the upstream test data at `curl-8_23_0` and took upstream cases 750, 1428 off `PassingUpstreamCases.txt` because their expectations changed in 8.23.0. test750 expects `curl: (8) Invalid response header` where Curl exits 43; test1428's `<verify><proxy>` expects a blank line where Curl sends a ` : ignored` header line. Measure real curl 8.23.0 with `Record-CurlExchange.ps1` before pinning output; the touches are a best guess from the symptom, widen them as the lane rules allow.

## Acceptance criteria

- [ ] Upstream cases 750, 1428 pass and are back on `PassingUpstreamCases.txt`.
- [ ] Each fix has a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- [ ] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 4bd9e9c7 02de8c5f 44447f62.
