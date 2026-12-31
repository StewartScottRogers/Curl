---
id: GF-0154
title: Request bytes differ on proxy, CA bundle, netrc and key-log recipes because the linux reference is curl 8.23.0 and Curl reports 8.24.0
area: environment
platform: linux
key: environment:reference-version-behind-target-user-agent
severity: Low
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-16_1923
regression: false
items: [environment:ALL_PROXY, environment:CURL_CA_BUNDLE, environment:NETRC, environment:SSLKEYLOGFILE, environment:[scheme]_proxy, environment:http_proxy]
touches: []
task: BL-6853
tasks: [BL-6853]
---
# GF-0154 - Request bytes differ on proxy, CA bundle, netrc and key-log recipes because the linux reference is curl 8.23.0 and Curl reports 8.24.0

## Summary

Curl differs from upstream curl in environment on linux: Request bytes differ on proxy, CA bundle, netrc and key-log recipes because the linux reference is curl 8.23.0 and Curl reports 8.24.0.

## Evidence

Expected and actual print identically for all six. ALL_PROXY and http_proxy: 'exit 0; stdout ''; stderr ''; request GET http://gap.invalid/ HTTP/1.1'. [scheme]_proxy: 'exit 0; ...; request GET ftp://gap.invalid/ HTTP/1.1'. CURL_CA_BUNDLE and NETRC: 'exit 0; ...; request GET / HTTP/1.1'. SSLKEYLOGFILE: 'exit 0; ...; request GET / HTTP/1.1; written CLIENT_RANDOM x1'. The reference line is 'curl 8.23.0 (x86_64-pc-linux-gnu)', while the tree's CurlVersionText and default User-Agent say 8.24.0. All 9 gap items in this measurement recorded a request, and every matching item recorded 'request none'. The User-Agent cause is inferred, because only the first request line is printed. Each item's evidence field reads 'recipe run through the reference and Curl.Console'. Reproduce on linux: pwsh -NoProfile -File Gap/Tools/Measure-EnvironmentGap.ps1 -OutFile $env:TEMP/environment.json

## Suggestion

Make no product change: Curl already reports the targeted version, 8.24.0 (ADR-1641). Re-measure linux with a reference curl 8.24.0 built with OpenSSL and confirm that all six items match. Do not lower Curl's User-Agent to 8.23.0. This applies to the linux measurement run, not to how Curl reads any of these variables (docs/cmdline-opts/_ENVIRONMENT.md).

## Measurements

- 2026-12-16_1923: 6 of 6 items are gaps.
- 2026-12-17_1320: 0 of 6 items are gaps.
- 2026-12-18_1134: 0 of 6 items are gaps.
- 2026-12-18_2049: 0 of 6 items are gaps.
- 2026-12-28_2044: 0 of 6 items are gaps.
- 2026-12-31_0906: 0 of 6 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-environment.
- 2026-12-16_2109: Filed BL-6853.
- 2026-12-16_1923: Closed: run 2026-12-16_1923 measured every item as match or excluded on linux.
