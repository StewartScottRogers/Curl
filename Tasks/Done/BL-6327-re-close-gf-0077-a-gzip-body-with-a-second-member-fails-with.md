---
id: BL-6327
title: Re-close GF-0077: A gzip body with a second member fails with exit 23 and 'Failed writing received data to disk/application' where curl says 'Multi-member gzip response not supported'
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Protocol.Http.UnitLibrary, Curl.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6327 — Re-close GF-0077: A gzip body with a second member fails with exit 23 and 'Failed writing received data to disk/application' where curl says 'Multi-member gzip response not supported'

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0077 (A gzip body with a second member fails with exit 23 and 'Failed writing received data to disk/application' where curl says 'Multi-member gzip response not supported'), so a later gap analysis measures each of `behaviour:test2305` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0077 ([BL-2169]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0077, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Medium. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test2305`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

behaviour:test2305 (--compressed --silent --show-error, two concatenated gzip members): expected 'reference curl exits 23; stdout 0 bytes', actual '<verify><stderr> differs at byte 11 (line 1): expected curl: (23) Multi-member gzip response not supported, got curl: (23) Failed writing received data to disk/application'. The exit code matches; only the message differs. HttpContentCodingDecoder (Curl.Protocol.Http.UnitLibrary/HttpContentCodingDecoder.cs lines 29 and 188) stops before the second member and fails with the generic write-failure message. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- $env:LOCALAPPDATA/Curl/gap/upstream/8.22.0/tests/data $env:TEMP/raw.json 2305

Suggestion, copied from the finding:

In Curl.Protocol.Http.UnitLibrary, when HttpContentCodingDecoder finds a second gzip member after the first one's trailer, fail with exit 23 and a new HttpTransferMessages constant 'Multi-member gzip response not supported', as curl 8.22.0 does; keep 'Failed writing received data to disk/application' for other trailing bytes (zlib, Brotli) after checking each against the reference.

## Acceptance criteria

- [x] `behaviour:test2305`: Curl answers what curl 8.23.0 answers, `reference curl exits 23; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (CURL_GAP_REFERENCE_CURL=C:\Windows\System32\curl.exe, curl 8.23.0 Schannel, no PSL/HTTP2/HTTP3): the in-process harness (Gap/Tools/Measure-UpstreamCases.cs, 8.23.0 tests/data) passes every named case, but Gap/Tools/Measure-ReferenceCrossCheck.ps1 (both real binaries through Record-CurlExchange) still records a gap for test2305 (request differs at byte 111). Check first whether the difference is the reference build (this reference lacks PSL, HTTP/2 and built-in manual) before changing Curl; the other named items match.

## Notes (2026-12-11 lane)

Re-measured with Record-CurlExchange on Windows: test2305 differs only at Accept-Encoding (reference lacks br/zstd), test316 reference exit 61 (no brotli), test409 reference sends the PSL cookie (no PSL). Reference-build artefacts; no product change. Decision: ADR-1624. Exclusion line for the audit branch: `{ "key": "behaviour:test<N>", "platform": "windows", "reason": "decided:ADR-1624" }` for N = 2305, 316, 409. Gap/ not committed here (guarded path). No code changed, so no coverage gate applies.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 8291542c 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Reference-build artefacts (no brotli, zstd or PSL in the System32 curl); no product change; ADR-1624, exclusion line left for the audit branch.
