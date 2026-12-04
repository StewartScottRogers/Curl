---
id: BL-6349
title: Close GF-0126: test1587, a libcurl API case whose upstream file omits <tool>lib1587</tool>, is run as a curl command-line case and its libtest-only stdout is never written (on linux)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.LibTest.UnitLibrary/Lib1587.cs, Curl.Conformance.LibTest.UnitLibrary/CLAUDE.md, Curl.Conformance.LibTest.UnitTests/Lib1564To1588Tests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6349 — Close GF-0126: test1587, a libcurl API case whose upstream file omits <tool>lib1587</tool>, is run as a curl command-line case and its libtest-only stdout is never written (on linux)

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0126 (test1587, a libcurl API case whose upstream file omits <tool>lib1587</tool>, is run as a curl command-line case and its libtest-only stdout is never written), so a later gap analysis measures each of `behaviour:test1587` as `match`.

## Context

- Finding: GF-0126, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: linux, measured against curl 8.23.0 built from the release tarball with OpenSSL by the gap-platforms workflow (.github/workflows/gap-platforms.yml, ADR-0505). This gap is linux's own: Windows does not show it.
- Lanes test only on Windows, so a lane cannot see this gap pass locally. The proof is the gap-platforms workflow (run it on the branch: gh workflow run gap-platforms.yml -f ref=<branch>) or the CI job on linux passing a test that pins each item; write those tests platform-neutral or mark them for linux.
- Items: `behaviour:test1587`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

behaviour:test1587 expected 'upstream test1587 passes', actual '<verify><stdout> differs at byte 0 (line 1): expected "CURLINFO_TLS_SESSION: OK\r\n", got the end' (expected lines: 'CURLINFO_TLS_SESSION: OK', 'CURLINFO_TLS_SSL_PTR: OK'). The case file tests/data/test1587 (keywords HTTPS, CURLINFO_TLS_SESSION, libtest; features SSL, OpenSSL) has <command>https://%HOSTIP:%HTTPSPORT/</command> but no <tool> element, so the measurement ran it as a curl tool case. Its <verify><stdout> is printed only by upstream's tests/libtest/lib1587.c write callback, which calls curl_easy_getinfo(CURLINFO_TLS_SESSION / CURLINFO_TLS_SSL_PTR) and the OpenSSL SSL_CTX_get_options/SSL_get_options; neither curl nor Curl prints those lines from the command line. Reproduce on linux (OpenSSL reference): dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 1587

Suggestion, copied from the finding:

No Curl command-line change closes this item: the case exercises the libcurl API, not the curl tool. Curl's Libcurl already defines CURLINFO_TLS_SESSION and CURLINFO_TLS_SSL_PTR (Libcurl/Info/CurlInfo.cs, CurlTlsSessionInfo.cs). Add a focused unit test to Libcurl.UnitTests that pins what lib1587.c relies on: after an HTTPS transfer, curl_easy_getinfo for CURLINFO_TLS_SESSION and CURLINFO_TLS_SSL_PTR returns CURLE_OK with a curl_tlssessioninfo whose backend matches the build (ADR-0482). The item itself closes once the measurement treats a libtest-keyword case whose tests/libtest/lib<N>.c exists as excluded libcurl-api, even without a <tool> tag. That classifier fix is gap-office work (ConvertTo-BehaviourMeasurement.ps1 rule 1), filed interactively, not a Curl task. Platform-specific: the case needs the OpenSSL feature, so only linux and macos run it.

## Acceptance criteria

- [x] `behaviour:test1587`: Curl answers what curl 8.23.0 answers on linux, `upstream test1587 passes`, so the item measures `match`: `Lib1587`, the program the default tool `lib1587` runs for the case, writes `CURLINFO_TLS_SESSION: OK` and `CURLINFO_TLS_SSL_PTR: OK` from its first write callback where the library lists `SSLS-EXPORT` (the OpenSSL build), and succeeds at once only where it does not (the Schannel build).
- [x] A focused unit test in `Curl.Conformance.LibTest.UnitTests` pins both lines, written once, the transfer's code, the options the program sets, the Schannel backend and the library without `SSLS-EXPORT`; `1587` is on `PassingUpstreamCases.txt` and the case passed on Linux through `CURL_UPSTREAM_CASE=1587` (a Windows run skips it as another platform's, ADR-0488). The libcurl side (`CURLINFO_TLS_SESSION` and `CURLINFO_TLS_SSL_PTR` answer the backend) is already pinned in `Libcurl.UnitTests` (`EasyInfoReadersStringsTests`).
- [x] The proof is the gap-platforms workflow run on the branch (or the CI job on linux) after the push; GF-0126 closes only when a later gap analysis re-measures `behaviour:test1587` as `match` (ADR-0433 decision 5), never because this task reaches Done.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md): no option changed.

## Notes

Cause: `Lib1587` was ported as the no-OpenSSL build (an empty program), so on the OpenSSL platforms (Linux and macOS), where the case is not skipped, the default tool `lib1587` ran and wrote nothing. `UpstreamDefaultTool` applies correctly (the vendored case has the same keywords and no `<tool>`).

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: ca20e3bd 8a7d8d72 51c4520d 1fd5de8c 45a9e8b4.
- 2026-12-04: Doing -> Done. Lib1587 now writes its two OK lines on the OpenSSL platforms; case passes on Linux
