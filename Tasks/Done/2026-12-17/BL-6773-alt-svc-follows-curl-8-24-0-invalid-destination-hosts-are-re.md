---
id: BL-6773
title: Alt-Svc follows curl 8.24.0: invalid destination hosts are refused, ma is capped at two years
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/AltSvc, Transfer/Core/Curl.Core.UnitTests/AltSvc, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6773 - Alt-Svc follows curl 8.24.0: invalid destination hosts are refused, ma is capped at two years

## Goal

The Alt-Svc cache rejects what curl 8.24.0 rejects, so test1654 and test1997 pass.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fixes: `altsvc: reject invalid destination hostnames [179]`, `altsvc: cap 'ma' values at two years maximum [17]`, `altsvc: flush origin entries across ALPNs [178]` and `altsvc: percent-decode the protocol-id before mapping [164]`.

Measured: test1654 (changed) fails at line 7 of the written file: Curl keeps `h2 example.com 443 h3 ../../admin?x= 8443 "20191231 00:00:00" 0 0`, an entry whose destination is not a host name; upstream drops it. test1997 (new) sends `Alt-Svc` with a huge `ma` and expects the cache file to show the value capped at two years (63072000 seconds past the time of the transfer).

## Acceptance criteria

- [x] test1654 and test1997 pass.
- [x] A destination such as `../../x:443` is refused, an `ma` above 63072000 is stored as 63072000 and a percent-encoded protocol-id maps like its decoded form, each shown by a unit test.
- [x] Cases 1654 and 1997 are added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Destination hosts are checked by the new AltSvcDestinationHost (curl's Curl_hostname_check character table, or an IPv6 address), in the header parser (skip reason BadHostname) and the file line parser. ma is capped at 63072000. A protocol-id with % is percent-decoded before mapping (AltSvcAlpnToken.ParseProtocolId). Also taken from 8.24.0: a header or clear now flushes the origin's entries over every ALPN (altsvc_flush has no ALPN), so three existing cache tests changed. test1997 needed the runner's CURL_TIME clock passed to the per-transfer alt-svc cache (TransferPerformer.OpenAltSvcCacheAsync gained an optional clock; Engine and Console, outside touches, one-line plumbing). Cases 1654 and 1997 added to the ratchet.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 3f5d98de eab0074c 94a30c98 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. Alt-Svc refuses invalid destination hosts, caps ma at two years, percent-decodes protocol-ids, flushes across ALPNs; cases 1654 and 1997 pass
