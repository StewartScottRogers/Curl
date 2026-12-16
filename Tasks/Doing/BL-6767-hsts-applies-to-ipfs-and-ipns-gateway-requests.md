---
id: BL-6767
title: --hsts applies to ipfs:// and ipns:// gateway requests
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.Ipfs.cs, Hosts/Curl/Curl.Console.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed:
---
# BL-6767 - --hsts applies to ipfs:// and ipns:// gateway requests

## Goal

The gateway URL an ipfs:// or ipns:// URL becomes is upgraded by HSTS, so test722 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `curl: apply --hsts to ipfs:// and ipns:// gateway requests [70]`.

Measured: test722 (changed) runs `-x http://HOST:PORT --ipfs-gateway http://this.hsts.example ipfs://bafy... --hsts FILE` with `this.hsts.example "99991001 04:47:41"` in the HSTS file. Upstream sends `CONNECT this.hsts.example:443 HTTP/1.1` (the proxy answers 403, the transfer fails); Curl sends `CONNECT this.hsts.example:80`.

## Acceptance criteria

- [ ] test722 passes (the second transfer CONNECTs to port 443).
- [ ] Case 722 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [ ] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: c087cef9 f8f3afd4 095c3e65 b1ad44ec.
