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
completed: 2026-12-16
---
# BL-6767 - --hsts applies to ipfs:// and ipns:// gateway requests

## Goal

The gateway URL an ipfs:// or ipns:// URL becomes is upgraded by HSTS, so test722 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `curl: apply --hsts to ipfs:// and ipns:// gateway requests [70]`.

Measured: test722 (changed) runs `-x http://HOST:PORT --ipfs-gateway http://this.hsts.example ipfs://bafy... --hsts FILE` with `this.hsts.example "99991001 04:47:41"` in the HSTS file. Upstream sends `CONNECT this.hsts.example:443 HTTP/1.1` (the proxy answers 403, the transfer fails); Curl sends `CONNECT this.hsts.example:80`.

## Acceptance criteria

- [x] test722 passes (the second transfer CONNECTs to port 443).
- [x] Case 722 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: IpfsGatewayRewriter always wrote the gateway's port, even the default one, so an HSTS upgrade left https://host:80. Upstream [70] keeps only a port the gateway URL wrote (CURLUPART_PORT without CURLU_DEFAULT_PORT), so the new scheme gets its own default port. Fixed in Curl.Core IpfsGatewayRewriter (CurlUrl.PortWasWritten); the rewriter's four rows that pinned :21/:443/:80 now pin the 8.24.0 URL, and a row pins an explicit :80. Upstream's second change (CURLOPT_HSTS set for non-http protocols too) needs nothing here: Curl's HSTS cache is run-wide and read before the switch.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: c087cef9 f8f3afd4 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. Gateway port kept only when written; test722 passes
