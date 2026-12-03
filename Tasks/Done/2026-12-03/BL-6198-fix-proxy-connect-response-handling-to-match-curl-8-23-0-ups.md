---
id: BL-6198
title: Fix proxy CONNECT response handling to match curl 8.23.0 (upstream 750, 1428)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6191]
touches: [Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Curl.Networking.UnitLibrary/HttpProxyTunnelHeader.cs, Curl.Networking.UnitTests/HttpProxyTunnelTests.cs, Curl.Networking.UnitTests/Cgr081Tests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6198 — Fix proxy CONNECT response handling to match curl 8.23.0 (upstream 750, 1428)

## Goal

Curl's proxy CONNECT matches curl 8.23.0, and upstream cases 750 and 1428 pass again.

## Context

BL-6191 re-vendored the upstream test data at `curl-8_23_0` and took upstream cases 750, 1428 off `PassingUpstreamCases.txt` because their expectations changed in 8.23.0. test750 expects `curl: (8) Invalid response header` where Curl exits 43; test1428's `<verify><proxy>` expects a blank line where Curl sends a ` : ignored` header line. Measure real curl 8.23.0 with `Record-CurlExchange.ps1` before pinning output; the touches are a best guess from the symptom, widen them as the lane rules allow.

## Acceptance criteria

- [x] Upstream cases 750, 1428 pass and are back on `PassingUpstreamCases.txt`.
- [x] Each fix has a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause was in Curl.Networking (not Http); no other Doing task touches it, so touches widened. Fix 750: a CONNECT reply header line without a colon is exit 8 (WeirdServerReply), not 43, as 8.23.0. Fix 1428: a --proxy-header whose name is only blanks (" : ignored") sends nothing. Unit tests updated in HttpProxyTunnelTests/Cgr081Tests; 750, 1428 back on the ratchet; Networking quality run clean. Linux/macOS: change is platform-neutral.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 4bd9e9c7 02de8c5f 44447f62.
- 2026-12-02: Doing -> Done. CONNECT bad header exit 8; blank proxy-header name dropped; 750, 1428 ratcheted
