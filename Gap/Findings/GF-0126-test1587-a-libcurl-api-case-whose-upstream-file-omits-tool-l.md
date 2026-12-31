---
id: GF-0126
title: test1587, a libcurl API case whose upstream file omits <tool>lib1587</tool>, is run as a curl command-line case and its libtest-only stdout is never written
area: behaviour
platform: linux
key: behaviour:libtest-case-without-tool-tag-run-as-tool-case
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-03_2252
closed: 2026-12-04_0119
regression: false
items: [behaviour:test1587]
touches: [Libcurl.UnitTests]
task: BL-6349
tasks: [BL-6349]
---
# GF-0126 - test1587, a libcurl API case whose upstream file omits <tool>lib1587</tool>, is run as a curl command-line case and its libtest-only stdout is never written

## Summary

Curl differs from upstream curl in behaviour on linux: test1587, a libcurl API case whose upstream file omits <tool>lib1587</tool>, is run as a curl command-line case and its libtest-only stdout is never written.

## Evidence

behaviour:test1587 expected 'upstream test1587 passes', actual '<verify><stdout> differs at byte 0 (line 1): expected "CURLINFO_TLS_SESSION: OK\r\n", got the end' (expected lines: 'CURLINFO_TLS_SESSION: OK', 'CURLINFO_TLS_SSL_PTR: OK'). The case file tests/data/test1587 (keywords HTTPS, CURLINFO_TLS_SESSION, libtest; features SSL, OpenSSL) has <command>https://%HOSTIP:%HTTPSPORT/</command> but no <tool> element, so the measurement ran it as a curl tool case. Its <verify><stdout> is printed only by upstream's tests/libtest/lib1587.c write callback, which calls curl_easy_getinfo(CURLINFO_TLS_SESSION / CURLINFO_TLS_SSL_PTR) and the OpenSSL SSL_CTX_get_options/SSL_get_options; neither curl nor Curl prints those lines from the command line. Reproduce on linux (OpenSSL reference): dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 1587

## Suggestion

No Curl command-line change closes this item: the case exercises the libcurl API, not the curl tool. Curl's Libcurl already defines CURLINFO_TLS_SESSION and CURLINFO_TLS_SSL_PTR (Libcurl/Info/CurlInfo.cs, CurlTlsSessionInfo.cs). Add a focused unit test to Libcurl.UnitTests that pins what lib1587.c relies on: after an HTTPS transfer, curl_easy_getinfo for CURLINFO_TLS_SESSION and CURLINFO_TLS_SSL_PTR returns CURLE_OK with a curl_tlssessioninfo whose backend matches the build (ADR-0482). The item itself closes once the measurement treats a libtest-keyword case whose tests/libtest/lib<N>.c exists as excluded libcurl-api, even without a <tool> tag. That classifier fix is gap-office work (ConvertTo-BehaviourMeasurement.ps1 rule 1), filed interactively, not a Curl task. Platform-specific: the case needs the OpenSSL feature, so only linux and macos run it.

## Measurements

- 2026-12-03_2252: 1 of 1 items are gaps.
- 2026-12-04_0119: 0 of 1 items are gaps.
- 2026-12-06_1618: 0 of 1 items are gaps.
- 2026-12-11_1627: 0 of 1 items are gaps.
- 2026-12-16_1923: 0 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-03_2252: Opened by gap-behaviour.
- 2026-12-04_0006: Filed BL-6349.
- 2026-12-04_0119: Closed: run 2026-12-04_0119 measured every item as match or excluded on linux.
