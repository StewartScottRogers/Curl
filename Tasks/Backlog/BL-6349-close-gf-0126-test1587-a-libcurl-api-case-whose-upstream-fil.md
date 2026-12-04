---
id: BL-6349
title: Close GF-0126: test1587, a libcurl API case whose upstream file omits <tool>lib1587</tool>, is run as a curl command-line case and its libtest-only stdout is never written (on linux)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Libcurl.UnitTests]
requirement: none
created: 2026-12-04
completed:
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

- [ ] `behaviour:test1587`: Curl answers what curl 8.23.0 answers on linux, `upstream test1587 passes`, so the item measures `match`.
- [ ] The gap-platforms workflow run on the branch (or the CI job on linux) passes for the named items; lanes test only on Windows, so a green Windows run alone does not close this task.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-04: Created.
