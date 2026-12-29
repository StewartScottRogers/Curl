---
id: BL-7585
title: Close GF-0160: HTTPS_PROXY probe records a telemetry CONNECT to dc.services.visualstudio.com as the reference curl's request (measurement fault, not a Curl difference)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7585 — Close GF-0160: HTTPS_PROXY probe records a telemetry CONNECT to dc.services.visualstudio.com as the reference curl's request (measurement fault, not a Curl difference)

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0160 (HTTPS_PROXY probe records a telemetry CONNECT to dc.services.visualstudio.com as the reference curl's request (measurement fault, not a Curl difference)), so a later gap analysis measures each of `environment:HTTPS_PROXY` as `match`.

## Context

- Finding: GF-0160, filed by the gap analysis office (ADR-0433).
- Area: environment. Severity: Low. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `environment:HTTPS_PROXY`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/_ENVIRONMENT.md`, `docs/libcurl/libcurl-env.md`, `docs/cmdline-opts/config.md` in the curl 8.24.0 release tarball.
- Touches: none. The finding named no Curl project outside the office, so this task has no touches and runs alone.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Item environment:HTTPS_PROXY (recipe: HTTPS_PROXY=<loopback recorder>, curl http://gap.invalid/ -s). Expected: "exit 6; stdout ''; stderr ''; request CONNECT dc.services.visualstudio.com:443 HTTP/1.1". Actual: "exit 6; stdout ''; stderr ''; request none". Exit code, stdout and stderr are identical; only the recorded request differs, and it names a host that is not in the command line. Gap/Tools/Measure-EnvironmentGap.ps1 (comment above $script:RecorderQuietVariables) records that pwsh 7 sends startup telemetry to that host through HTTPS_PROXY under an empty HOME (GF-0097, BL-4382). Separate check: reference curl 8.24.0 with HTTPS_PROXY=http://127.0.0.1:1 and URL http://gap.invalid/ exits 6 (could not resolve host), so it does not use HTTPS_PROXY for an http URL. Reproduce: powershell -NoProfile -File Gap\Tools\Measure-EnvironmentGap.ps1 -OutFile $env:TEMP\environment.json

Suggestion, copied from the finding:

Make no change to Curl: its answer (no request at the proxy, exit 6) is what curl does for an http URL with only HTTPS_PROXY set. Through the gap branch, not a factory lane, change Gap/Tools/Measure-EnvironmentGap.ps1 so the recorder cannot count its host process's own traffic as curl's. The existing POWERSHELL_TELEMETRY_OPTOUT setting (BL-4382) did not prevent it in this run. One option is to set the recipe's proxy variables only on the curl child process, not on the process that launches Record-CurlExchange.ps1. Then re-measure. The variable is described in docs/cmdline-opts/_ENVIRONMENT.md.

## Acceptance criteria

- [x] `environment:HTTPS_PROXY`: Curl answers what curl 8.24.0 answers, `exit 6; stdout ''; stderr ''; request CONNECT dc.services.visualstudio.com:443 HTTP/1.1`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

The CONNECT in criterion 1 was not curl's: the pwsh that runs Measure-EnvironmentGap.ps1 sent its telemetry through the recipe's proxy (16 calls in 42 s with telemetry on, none with it off). Measure-GapAreas.ps1 now starts every area tool with telemetry off; its self-test fails without that. Gap run 2026-12-28_2229 measured the item as match (39 of 39) and closed GF-0160. Merged with PR #529, whose CI run 52457458496 passed. No option was added or changed.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: f9d3e58b 1fd5de8c 28346828.
- 2026-12-28: Doing -> Done. Gap run 2026-12-28_2229 measured the item as match and closed GF-0160; merged with PR #529
