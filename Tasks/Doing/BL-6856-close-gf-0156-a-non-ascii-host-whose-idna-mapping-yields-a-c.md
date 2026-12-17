---
id: BL-6856
title: Close GF-0156: A non-ASCII host whose IDNA mapping yields a character not allowed in a host name (fullwidth @ to @) is contacted instead of refused with exit 3 (on linux)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Protocol.Abstractions.UnitLibrary, Curl.Protocol.Abstractions.UnitTests]
requirement: none
created: 2026-12-16
completed:
---
# BL-6856 — Close GF-0156: A non-ASCII host whose IDNA mapping yields a character not allowed in a host name (fullwidth @ to @) is contacted instead of refused with exit 3 (on linux)

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0156 (A non-ASCII host whose IDNA mapping yields a character not allowed in a host name (fullwidth @ to @) is contacted instead of refused with exit 3), so a later gap analysis measures each of `behaviour:test2952` as `match`.

## Context

- Finding: GF-0156, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: linux, measured against curl 8.24.0 built from the release tarball with OpenSSL by the gap-platforms workflow (.github/workflows/gap-platforms.yml, ADR-0505). This gap is linux's own: Windows does not show it.
- Lanes test only on Windows, so a lane cannot see this gap pass locally. The proof is the gap-platforms workflow (run it on the branch: gh workflow run gap-platforms.yml -f ref=<branch>) or the CI job on linux passing a test that pins each item; write those tests platform-neutral or mark them for linux.
- Items: `behaviour:test2952`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

behaviour:test2952 (linux, curl 8.24.0 OpenSSL, libidn2, LC_ALL=C.UTF-8) expected 'upstream test2952 passes', actual '<verify><errorcode>: expected exit code 3, got 56'. Command: -x http://127.0.0.1:<port> http://prefix%EF%BC%A0suffix/echo --proxytunnel; U+FF20 maps under UTS #46 to '@', so the converted host is 'prefix@suffix'. Upstream 8.24.0 lib/peer.c runs Curl_hostname_check on the Curl_idn_decode result and fails 'Illegal hostname: prefix@suffix' with CURLE_URL_MALFORMAT (RELEASE-NOTES: 'urlapi: check host for bad content after IDN decode', hackerone 4129950); lib/urlapi.c does the same for CURLU_PUNYCODE gets (CURLUE_BAD_HOSTNAME). Curl sends CONNECT for the mapped host and the empty-reply server gives exit 56. The case is !win32, so it runs on linux and macos only. Reproduce on linux from the repository root: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TMPDIR/raw.json 2952

Suggestion, copied from the finding:

In Curl.Protocol.Abstractions.UnitLibrary, CurlUrlHost.NormalizeName: after ToPunycode converts a non-ASCII name, check the converted host as upstream's Curl_hostname_check does (any character of CharactersRejectedInName or <= space, two trailing dots, a lone dot) and refuse it - CurlUrlRejection.IdnConversionFailed (exit 3, 'URL using bad/illegal format or missing URL') for a transfer, with curl's verbose/error line 'Illegal hostname: <converted host>', and CURLUE_BAD_HOSTNAME for the URL API's CURLU_PUNYCODE get (ManagedCurlUrlHandle in Curl.Engine.UnitLibrary if it does not go through the same path). Today CurlUrlHostNameMapping keeps a disallowed_STD3_mapped character's ASCII mapping when the label becomes all ASCII (a℀b to aa/cb), which libidn2 does, but 8.24.0 then rejects that host. Add focused unit tests in Curl.Protocol.Abstractions.UnitTests for prefix＠suffix and a℀b (ADR-0482). Platform note: applies where curl uses libidn2/AppleIDN (linux, macos); the Windows case is excluded upstream.

## Acceptance criteria

- [ ] `behaviour:test2952`: Curl answers what curl 8.24.0 answers on linux, `upstream test2952 passes`, so the item measures `match`.
- [ ] The gap-platforms workflow run on the branch (or the CI job on linux) passes for the named items; lanes test only on Windows, so a green Windows run alone does not close this task.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 2f7a8b19 8b83e917 1fd5de8c 28346828.
