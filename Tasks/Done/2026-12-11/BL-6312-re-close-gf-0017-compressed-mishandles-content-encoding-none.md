---
id: BL-6312
title: Re-close GF-0017: --compressed mishandles 'Content-Encoding: none' and a broken deflate header
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Protocol.Http.UnitLibrary, Curl.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6312 — Re-close GF-0017: --compressed mishandles 'Content-Encoding: none' and a broken deflate header

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0017 (--compressed mishandles 'Content-Encoding: none' and a broken deflate header), so a later gap analysis measures each of `behaviour:test223`, `behaviour:test328` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0017 ([BL-1810]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0017, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test223`, `behaviour:test328`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Both items expect 'upstream test<N> passes'. test328 (Content-Encoding: none): the --output file against <reply><data> differs at byte 119 (line 7): expected 'Q- What did 0 say to 8? A- Nice Belt!', got the end. test223 (broken deflate header): stderr differs from the reference curl, which exits 61. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 223,328

Suggestion, copied from the finding:

In Curl.Protocol.Http.UnitLibrary's HttpContentCoding / HttpContentDecoder: treat 'none' (like 'identity') as no coding and pass the body through. For a deflate stream with a bad header, fail with exit 61 and curl 8.21.0's exact message ('Error while processing content unencoding: ...').

## Acceptance criteria

- [x] `behaviour:test223`: Curl answers what curl 8.23.0 answers, `reference curl exits 61; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test328`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (CURL_GAP_REFERENCE_CURL=C:\Windows\System32\curl.exe, curl 8.23.0 Schannel, no PSL/HTTP2/HTTP3): the in-process harness (Gap/Tools/Measure-UpstreamCases.cs, 8.23.0 tests/data) passes every named case, but Gap/Tools/Measure-ReferenceCrossCheck.ps1 (both real binaries through Record-CurlExchange) still records a gap for test223 (request differs at byte 110); test328 (request differs at byte 116). Check first whether the difference is the reference build (this reference lacks PSL, HTTP/2 and built-in manual) before changing Curl; the other named items match.

BL-6312 finding (2026-12-11): the request difference for test223 and test328 is only the Accept-Encoding line. Curl sends 'deflate, gzip, br, zstd'; the reference System32 curl 8.23.0 (Features: libz, no brotli, no zstd) sends 'deflate, gzip'. Upstream strips that header and the in-process harness measures both match. No product change; recorded in ADR-1622. Cases 220, 221, 224 (BL-6332) are not changed by this; the same reference-build difference likely explains any Accept-Encoding-only gap there. No code changed, so no coverage numbers apply.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 19138c90 ec8e39d9 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Reference build lacks brotli and zstd; ADR-1622.
- 2026-12-11: Doing -> Done. Reference build lacks brotli and zstd; request differs only in Accept-Encoding; ADR-1622, no product change
