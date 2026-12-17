---
id: BL-6853
title: Close GF-0154: Request bytes differ on proxy, CA bundle, netrc and key-log recipes because the linux reference is curl 8.23.0 and Curl reports 8.24.0 (on linux)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-16
completed:
---
# BL-6853 — Close GF-0154: Request bytes differ on proxy, CA bundle, netrc and key-log recipes because the linux reference is curl 8.23.0 and Curl reports 8.24.0 (on linux)

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0154 (Request bytes differ on proxy, CA bundle, netrc and key-log recipes because the linux reference is curl 8.23.0 and Curl reports 8.24.0), so a later gap analysis measures each of `environment:ALL_PROXY`, `environment:CURL_CA_BUNDLE`, `environment:NETRC`, `environment:SSLKEYLOGFILE`, `environment:[scheme]_proxy`, `environment:http_proxy` as `match`.

## Context

- Finding: GF-0154, filed by the gap analysis office (ADR-0433).
- Area: environment. Severity: Low. Introduced in: not stated upstream.
- Platform: linux, measured against curl 8.24.0 built from the release tarball with OpenSSL by the gap-platforms workflow (.github/workflows/gap-platforms.yml, ADR-0505). This gap is linux's own: Windows does not show it.
- Lanes test only on Windows, so a lane cannot see this gap pass locally. The proof is the gap-platforms workflow (run it on the branch: gh workflow run gap-platforms.yml -f ref=<branch>) or the CI job on linux passing a test that pins each item; write those tests platform-neutral or mark them for linux.
- Items: `environment:ALL_PROXY`, `environment:CURL_CA_BUNDLE`, `environment:NETRC`, `environment:SSLKEYLOGFILE`, `environment:[scheme]_proxy`, `environment:http_proxy`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/_ENVIRONMENT.md`, `docs/libcurl/libcurl-env.md`, `docs/cmdline-opts/config.md` in the curl 8.24.0 release tarball.
- Touches: none. The finding named no Curl project outside the office, so this task has no touches and runs alone.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Expected and actual print identically for all six. ALL_PROXY and http_proxy: 'exit 0; stdout ''; stderr ''; request GET http://gap.invalid/ HTTP/1.1'. [scheme]_proxy: 'exit 0; ...; request GET ftp://gap.invalid/ HTTP/1.1'. CURL_CA_BUNDLE and NETRC: 'exit 0; ...; request GET / HTTP/1.1'. SSLKEYLOGFILE: 'exit 0; ...; request GET / HTTP/1.1; written CLIENT_RANDOM x1'. The reference line is 'curl 8.23.0 (x86_64-pc-linux-gnu)', while the tree's CurlVersionText and default User-Agent say 8.24.0. All 9 gap items in this measurement recorded a request, and every matching item recorded 'request none'. The User-Agent cause is inferred, because only the first request line is printed. Each item's evidence field reads 'recipe run through the reference and Curl.Console'. Reproduce on linux: pwsh -NoProfile -File Gap/Tools/Measure-EnvironmentGap.ps1 -OutFile $env:TEMP/environment.json

Suggestion, copied from the finding:

Make no product change: Curl already reports the targeted version, 8.24.0 (ADR-1641). Re-measure linux with a reference curl 8.24.0 built with OpenSSL and confirm that all six items match. Do not lower Curl's User-Agent to 8.23.0. This applies to the linux measurement run, not to how Curl reads any of these variables (docs/cmdline-opts/_ENVIRONMENT.md).

## Acceptance criteria

- [ ] `environment:ALL_PROXY`: Curl answers what curl 8.24.0 answers on linux, `exit 0; stdout ''; stderr ''; request GET http://gap.invalid/ HTTP/1.1`, so the item measures `match`.
- [ ] `environment:CURL_CA_BUNDLE`: Curl answers what curl 8.24.0 answers on linux, `exit 0; stdout ''; stderr ''; request GET / HTTP/1.1`, so the item measures `match`.
- [ ] `environment:NETRC`: Curl answers what curl 8.24.0 answers on linux, `exit 0; stdout ''; stderr ''; request GET / HTTP/1.1`, so the item measures `match`.
- [ ] `environment:SSLKEYLOGFILE`: Curl answers what curl 8.24.0 answers on linux, `exit 0; stdout ''; stderr ''; request GET / HTTP/1.1; written CLIENT_RANDOM x1`, so the item measures `match`.
- [ ] `environment:[scheme]_proxy`: Curl answers what curl 8.24.0 answers on linux, `exit 0; stdout ''; stderr ''; request GET ftp://gap.invalid/ HTTP/1.1`, so the item measures `match`.
- [ ] `environment:http_proxy`: Curl answers what curl 8.24.0 answers on linux, `exit 0; stdout ''; stderr ''; request GET http://gap.invalid/ HTTP/1.1`, so the item measures `match`.
- [ ] The gap-platforms workflow run on the branch (or the CI job on linux) passes for the named items; lanes test only on Windows, so a green Windows run alone does not close this task.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Deferred. Finding closed on the 8.24.0 re-measure (gap run 2026-12-16_1923, gap-platforms run 49976025154); filed from a stale 8.23.0 target. Revisit only if the finding reopens.
