---
id: GF-0160
title: HTTPS_PROXY probe records a telemetry CONNECT to dc.services.visualstudio.com as the reference curl's request (measurement fault, not a Curl difference)
area: environment
platform: windows
key: environment:proxy-recorder-telemetry-measured-as-curl
severity: Low
status: closed
scope: target
introduced-in:
opened: 2026-12-28_2044
closed: 2026-12-28_2229
regression: false
items: [environment:HTTPS_PROXY]
touches: []
task: BL-7585
tasks: [BL-7585]
---
# GF-0160 - HTTPS_PROXY probe records a telemetry CONNECT to dc.services.visualstudio.com as the reference curl's request (measurement fault, not a Curl difference)

## Summary

Curl differs from upstream curl in environment: HTTPS_PROXY probe records a telemetry CONNECT to dc.services.visualstudio.com as the reference curl's request (measurement fault, not a Curl difference).

## Evidence

Item environment:HTTPS_PROXY (recipe: HTTPS_PROXY=<loopback recorder>, curl http://gap.invalid/ -s). Expected: "exit 6; stdout ''; stderr ''; request CONNECT dc.services.visualstudio.com:443 HTTP/1.1". Actual: "exit 6; stdout ''; stderr ''; request none". Exit code, stdout and stderr are identical; only the recorded request differs, and it names a host that is not in the command line. Gap/Tools/Measure-EnvironmentGap.ps1 (comment above $script:RecorderQuietVariables) records that pwsh 7 sends startup telemetry to that host through HTTPS_PROXY under an empty HOME (GF-0097, BL-4382). Separate check: reference curl 8.24.0 with HTTPS_PROXY=http://127.0.0.1:1 and URL http://gap.invalid/ exits 6 (could not resolve host), so it does not use HTTPS_PROXY for an http URL. Reproduce: powershell -NoProfile -File Gap\Tools\Measure-EnvironmentGap.ps1 -OutFile $env:TEMP\environment.json

## Suggestion

Make no change to Curl: its answer (no request at the proxy, exit 6) is what curl does for an http URL with only HTTPS_PROXY set. Through the gap branch, not a factory lane, change Gap/Tools/Measure-EnvironmentGap.ps1 so the recorder cannot count its host process's own traffic as curl's. The existing POWERSHELL_TELEMETRY_OPTOUT setting (BL-4382) did not prevent it in this run. One option is to set the recipe's proxy variables only on the curl child process, not on the process that launches Record-CurlExchange.ps1. Then re-measure. The variable is described in docs/cmdline-opts/_ENVIRONMENT.md.

## Measurements

- 2026-12-28_2044: 1 of 1 items are gaps.
- 2026-12-28_2229: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-28_2044: Opened by gap-environment.
- 2026-12-28_2224: Filed BL-7585.
- 2026-12-28_2229: Closed: run 2026-12-28_2229 measured every item as match or excluded on windows.
