---
id: GF-0155
title: Reference build lists NTLM in its Features line; Curl's Linux/macOS FeaturesLine does not
area: features
platform: linux
key: features:ntlm-missing
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-16_1923
regression: false
items: [features:NTLM]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-6854
tasks: [BL-6854]
---
# GF-0155 - Reference build lists NTLM in its Features line; Curl's Linux/macOS FeaturesLine does not

## Summary

Curl differs from upstream curl in features on linux: Reference build lists NTLM in its Features line; Curl's Linux/macOS FeaturesLine does not.

## Evidence

Measurement item features:NTLM: state gap, expected listed, actual not listed (evidence: curl -V Features: line). Curl's FeaturesLine in CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs:49 is 'Features: alt-svc AsynchDNS brotli GSS-API HSTS HTTP2 HTTP3 HTTPS-proxy IDN IPv6 Kerberos Largefile libz PSL SPNEGO SSL SSLS-EXPORT threadsafe UnixSockets zstd', which has no NTLM. Reproduce on Linux from the repository root: curl -V | Select-String '^Features:' (then check for NTLM). Whole tool: powershell -NoProfile -File Gap\Tools\Measure-VersionGap.ps1 -OutDirectory $env:TEMP\gap

## Suggestion

Curl already serves NTLM, so the line should list it: the hand-built Curl.Ntlm.UnitLibrary (Security/Ntlm) is used by the hand-built factory in Transfer/Engine/Curl.Engine.UnitLibrary/HandBuiltNtlmSecurityContextFactory.cs, and Networking's proxy NTLM tests cover the proxy side. Add NTLM to the Linux/macOS FeaturesLine in Curl.Cli.UnitLibrary's CurlVersionText.cs at the position upstream's Features line uses, and pin the Linux line in Curl.Cli.UnitTests. Leave WindowsFeaturesLine to the Windows analyst. Confirm the Linux probe passes before listing it.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-features.
- 2026-12-16_2109: Filed BL-6854.
- 2026-12-16_1923: Closed: run 2026-12-16_1923 measured every item as match or excluded on linux.
