---
id: BL-6309
title: Re-close GF-0014: --max-filesize stops on a redirect body that is not kept, and does not stop a decompressed body that grows past the limit
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Protocol.Http.UnitLibrary, Curl.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6309 — Re-close GF-0014: --max-filesize stops on a redirect body that is not kept, and does not stop a decompressed body that grows past the limit

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0014 (--max-filesize stops on a redirect body that is not kept, and does not stop a decompressed body that grows past the limit), so a later gap analysis measures each of `behaviour:test477`, `behaviour:test1618` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0014 ([BL-1807, BL-2007]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0014, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test477`, `behaviour:test1618`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Both items expect 'upstream test<N> passes'. test477 (--max-filesize 5 -L, 301 with a 26-byte body): <verify><protocol> differs at byte 81 (line 6): expected 'GET /4770002 HTTP/1.1', got the end. test1618 (brotli bomb, --compressed --max-filesize=1000): the --output file against <reply><data> differs at byte 121: expected the end, got NUL bytes. The reference curl exits 63. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 477,1618

Suggestion, copied from the finding:

In Curl.Protocol.Http.UnitLibrary's HttpDownloadConditions / HttpContentLength: apply --max-filesize only to the body that is kept, not to a redirect response -L follows. Also count the decoded bytes (HttpContentDecoder) against the limit and fail with exit 63 as soon as they pass it.

## Acceptance criteria

- [x] `behaviour:test477`: Curl answers what curl 8.23.0 answers, `upstream test477 passes`, so the item measures `match`.
- [x] `behaviour:test1618`: Curl answers what curl 8.23.0 answers, `reference curl exits 63; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (CURL_GAP_REFERENCE_CURL=C:\Windows\System32\curl.exe, curl 8.23.0 Schannel, no PSL/HTTP2/HTTP3): the in-process harness (Gap/Tools/Measure-UpstreamCases.cs, 8.23.0 tests/data) passes every named case, but Gap/Tools/Measure-ReferenceCrossCheck.ps1 (both real binaries through Record-CurlExchange) still records a gap for test1618 (exit code 63, reference 61). Check first whether the difference is the reference build (this reference lacks PSL, HTTP/2 and built-in manual) before changing Curl; the other named items match.

Resolved 2026-12-11 as a reference-build artefact, no code change (ADR-1611). Upstream test1618 declares `<features>brotli</features>`: it is run only by a curl built with brotli. The System32 reference (`curl -V` 8.23.0 Schannel) lists Features `alt-svc AsynchDNS HSTS HTTPS-proxy IDN IPv6 Kerberos Largefile libz SPNEGO SSL SSPI threadsafe Unicode UnixSockets`: no `brotli`, so it does not know `Content-Encoding: br` and exits 61 (unrecognized content encoding). Curl implements brotli, decodes the 14-byte bomb, stops at the 1000-byte --max-filesize and exits 63, which is what upstream expects (the in-process harness against 8.23.0 tests/data passes test1618 and test477). No Curl library changed, so no coverage or complexity numbers apply.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Doing -> Done. test1618's 63 vs 61 is the reference lacking brotli; recorded in Notes, no code change.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 3cda6578 fed4f0a5 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Reference curl lacks brotli (test1618 needs it): exit 61 vs 63 is a reference-build artefact; no code change (ADR-1611).
