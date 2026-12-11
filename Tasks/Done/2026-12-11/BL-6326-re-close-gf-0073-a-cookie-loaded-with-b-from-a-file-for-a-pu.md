---
id: BL-6326
title: Re-close GF-0073: A cookie loaded with -b from a file for a public suffix domain (.co.uk) is sent, where curl drops it
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cookies.UnitLibrary, Curl.Cookies.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6326 — Re-close GF-0073: A cookie loaded with -b from a file for a public suffix domain (.co.uk) is sent, where curl drops it

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0073 (A cookie loaded with -b from a file for a public suffix domain (.co.uk) is sent, where curl drops it), so a later gap analysis measures each of `behaviour:test409` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0073 ([BL-2165]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0073, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test409`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

behaviour:test409 (http://foo.co.uk:%HTTPPORT/409 -b cookies.txt --resolve foo.co.uk:%HTTPPORT:%HOSTIP; the file holds a '.co.uk' cookie bad=not-allowed and a 'foo.co.uk' cookie good=allowed): expected 'reference curl exits 0; stdout 0 bytes', actual '<verify><protocol> differs at byte 99 (line 5): expected Cookie: good=allowed<CR><LF>, got Cookie: good=allowed; bad=not-allowed<CR><LF>'. CookieStore.LoadCookieFile (Curl.Cookies.UnitLibrary/CookieStore.cs line 230) stores every cookie NetscapeCookieFile.Read accepts, without the PublicSuffixList check RefusalOf applies to Set-Cookie. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- $env:LOCALAPPDATA/Curl/gap/upstream/8.22.0/tests/data $env:TEMP/raw.json 409

Suggestion, copied from the finding:

In Curl.Cookies.UnitLibrary, apply the Public Suffix List to cookies loaded from a cookie file as curl 8.22.0 does: in CookieStore.LoadCookieFile (or NetscapeCookieFile.Read) drop a tailmatching cookie whose domain is a public suffix (PublicSuffixList.Embedded), so it is neither sent nor written back by -c, with the -v line curl gives for it. Add a unit test loading '.co.uk' and 'foo.co.uk' cookies.

## Acceptance criteria

- [x] `behaviour:test409`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (CURL_GAP_REFERENCE_CURL=C:\Windows\System32\curl.exe, curl 8.23.0 Schannel, no PSL/HTTP2/HTTP3): the in-process harness (Gap/Tools/Measure-UpstreamCases.cs, 8.23.0 tests/data) passes every named case, but Gap/Tools/Measure-ReferenceCrossCheck.ps1 (both real binaries through Record-CurlExchange) still records a gap for test409 (request differs at byte 100). Check first whether the difference is the reference build (this reference lacks PSL, HTTP/2 and built-in manual) before changing Curl; the other named items match.

## Notes (2026-12-11 lane)

Re-measured with Record-CurlExchange on Windows: test2305 differs only at Accept-Encoding (reference lacks br/zstd), test316 reference exit 61 (no brotli), test409 reference sends the PSL cookie (no PSL). Reference-build artefacts; no product change. Decision: ADR-1624. Exclusion line for the audit branch: `{ "key": "behaviour:test<N>", "platform": "windows", "reason": "decided:ADR-1624" }` for N = 2305, 316, 409. Gap/ not committed here (guarded path). No code changed, so no coverage gate applies.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 1d65a237 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Reference-build artefacts (no brotli, zstd or PSL in the System32 curl); no product change; ADR-1624, exclusion line left for the audit branch.
