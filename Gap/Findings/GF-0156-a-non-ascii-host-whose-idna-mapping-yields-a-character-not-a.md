---
id: GF-0156
title: A non-ASCII host whose IDNA mapping yields a character not allowed in a host name (fullwidth @ to @) is contacted instead of refused with exit 3
area: behaviour
platform: linux
key: behaviour:idn-host-not-rechecked-after-conversion
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test2952]
touches: [Curl.Protocol.Abstractions.UnitLibrary, Curl.Protocol.Abstractions.UnitTests]
task: BL-6856
tasks: [BL-6856]
---
# GF-0156 - A non-ASCII host whose IDNA mapping yields a character not allowed in a host name (fullwidth @ to @) is contacted instead of refused with exit 3

## Summary

Curl differs from upstream curl in behaviour on linux: A non-ASCII host whose IDNA mapping yields a character not allowed in a host name (fullwidth @ to @) is contacted instead of refused with exit 3.

## Evidence

behaviour:test2952 (linux, curl 8.24.0 OpenSSL, libidn2, LC_ALL=C.UTF-8) expected 'upstream test2952 passes', actual '<verify><errorcode>: expected exit code 3, got 56'. Command: -x http://127.0.0.1:<port> http://prefix%EF%BC%A0suffix/echo --proxytunnel; U+FF20 maps under UTS #46 to '@', so the converted host is 'prefix@suffix'. Upstream 8.24.0 lib/peer.c runs Curl_hostname_check on the Curl_idn_decode result and fails 'Illegal hostname: prefix@suffix' with CURLE_URL_MALFORMAT (RELEASE-NOTES: 'urlapi: check host for bad content after IDN decode', hackerone 4129950); lib/urlapi.c does the same for CURLU_PUNYCODE gets (CURLUE_BAD_HOSTNAME). Curl sends CONNECT for the mapped host and the empty-reply server gives exit 56. The case is !win32, so it runs on linux and macos only. Reproduce on linux from the repository root: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TMPDIR/raw.json 2952

## Suggestion

In Curl.Protocol.Abstractions.UnitLibrary, CurlUrlHost.NormalizeName: after ToPunycode converts a non-ASCII name, check the converted host as upstream's Curl_hostname_check does (any character of CharactersRejectedInName or <= space, two trailing dots, a lone dot) and refuse it - CurlUrlRejection.IdnConversionFailed (exit 3, 'URL using bad/illegal format or missing URL') for a transfer, with curl's verbose/error line 'Illegal hostname: <converted host>', and CURLUE_BAD_HOSTNAME for the URL API's CURLU_PUNYCODE get (ManagedCurlUrlHandle in Curl.Engine.UnitLibrary if it does not go through the same path). Today CurlUrlHostNameMapping keeps a disallowed_STD3_mapped character's ASCII mapping when the label becomes all ASCII (a℀b to aa/cb), which libidn2 does, but 8.24.0 then rejects that host. Add focused unit tests in Curl.Protocol.Abstractions.UnitTests for prefix＠suffix and a℀b (ADR-0482). Platform note: applies where curl uses libidn2/AppleIDN (linux, macos); the Windows case is excluded upstream.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2325: Filed BL-6856.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on linux.
