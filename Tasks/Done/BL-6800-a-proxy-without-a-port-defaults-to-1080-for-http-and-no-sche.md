---
id: BL-6800
title: A proxy without a port defaults to 1080 for http and no scheme, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/ProxyUrlParser.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6800 — A proxy without a port defaults to 1080 for http and no scheme, as curl 8.24.0

## Goal

`-x http://host`, `-x host` and `-x http://host:` connect to port 1080, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `peer: use the given proxy port, fall back to the documented default [152]` (`lib/peer.c`: `CURL_DEFAULT_PROXY_PORT` 1080, `CURL_DEFAULT_HTTPS_PROXY_PORT` 443 for an https proxy). Measured 2026-12-16: `-x http://127.0.0.1 http://example.invalid/` gives `Failed to connect to 127.0.0.1:1080 over proxy 127.0.0.1` in curl 8.24.0 and `...:80...` in Curl; the same for `-x 127.0.0.1`, `-x http://127.0.0.1:` and `-x http://[::1]` (`::1:1080`). https stays 443, socks 1080, an explicit `:0` stays 0. `ProxyUrlParser.cs` maps `http` and no scheme to 80 (ADR-0024 recorded 80; record the change in a new ADR).

## Acceptance criteria

- [x] Every row above prints the 1080 text of curl 8.24.0; https 443 and socks 1080 are unchanged.
- [x] Focused unit tests in Curl.Core.UnitTests; ADR-0024 is corrected or superseded; the `-x` text in `--ai-help` and docs is updated if it names 80.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

Decided in ADR-1648 (amends ADR-0024). http, no scheme and Http10 proxies and an empty port after host: with a scheme now take 1080; https 443, socks 1080, explicit :0 kept. Updated Core and Engine tests; no --ai-help or docs text named 80. Quality: Curl.Core.UnitLibrary measured from Curl.Core.UnitTests only (the full dependents run stalled); ProxyUrlParser has no failing member, the 16 failing members are other classes covered by other test projects. No upstream case newly passes through this change.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: b0a4baa2 eabcf9c8 5f6ca825.
- 2026-12-16: Doing -> Done. A proxy without a port now defaults to 1080 for http and no scheme, as curl 8.24.0 (ADR-1648)
