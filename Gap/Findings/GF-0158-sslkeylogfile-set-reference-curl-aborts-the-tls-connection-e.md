---
id: GF-0158
title: SSLKEYLOGFILE set: reference curl aborts the TLS connection (exit 56), Curl completes the GET (exit 0)
area: environment
platform: windows
key: environment:sslkeylogfile
severity: Medium
status: closed
scope: target
introduced-in:
opened: 2026-12-18_1134
closed: 2026-12-28_2044
regression: false
items: [environment:SSLKEYLOGFILE]
touches: [Curl.Tls.UnitLibrary, Curl.Tls.UnitTests]
task: BL-6879
tasks: [BL-6879]
---
# GF-0158 - SSLKEYLOGFILE set: reference curl aborts the TLS connection (exit 56), Curl completes the GET (exit 0)

## Summary

Curl differs from upstream curl in environment: SSLKEYLOGFILE set: reference curl aborts the TLS connection (exit 56), Curl completes the GET (exit 0).

## Evidence

Recipe SSLKEYLOGFILE=<temp>/gap-keylog.txt with a loopback TLS server, curl --no-progress-meter --cacert <root> --ssl-revoke-best-effort https://127.0.0.1:<port>/. Expected (reference): exit 56; stdout ''; stderr 'curl: (56) Recv failure: Connection was aborted'; request none; keylog file absent. Actual (Curl): exit 0; stdout ''; stderr ''; request 'GET / HTTP/1.1'; keylog file absent. Reproduce: powershell -NoProfile -File Gap\Tools\Measure-EnvironmentGap.ps1 -OutFile $env:TEMP\environment.json

## Suggestion

Make the variable's effect match the reference. In both builds the key log file is absent afterwards, so Curl does not write one either. The difference is that the reference's connection is aborted with exit 56 (Recv failure) when SSLKEYLOGFILE is set, and Curl's succeeds. First confirm in Curl.Console's TLS path (Curl.Tls.UnitLibrary and the code that builds the TLS connection options) how SSLKEYLOGFILE is read. Then make Curl's handling of the variable match the reference's observable result for this recipe, as docs/cmdline-opts/_ENVIRONMENT.md (SSLKEYLOGFILE) describes. Add a focused unit test in the fixed library's .UnitTests project.

## Measurements

- 2026-12-18_1134: 1 of 1 items are gaps.
- 2026-12-18_2049: 1 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-28_2229: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-18_1134: Opened by gap-environment.
- 2026-12-18_1441: Filed BL-6879.
- 2026-12-28_2044: Closed: run 2026-12-28_2044 measured every item as match or excluded on windows.
