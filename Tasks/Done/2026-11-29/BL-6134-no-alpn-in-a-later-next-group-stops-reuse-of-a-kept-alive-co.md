---
id: BL-6134
title: --no-alpn in a later --next group stops reuse of a kept-alive connection curl reuses
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Engine.UnitLibrary/OptionGroupConnectionSettings.cs, Curl.Engine.UnitTests/OptionGroupConnectionSettingsTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6134 — --no-alpn in a later --next group stops reuse of a kept-alive connection curl reuses

## Goal

A later `--next` group given `--no-alpn` reuses an earlier group's kept-alive `http://` connection, as curl does.

## Context

Found by BL-6115. curl 8.22.0 (Windows) prints `[1 P][0 P]` for `-w "[%{num_connects} %{local_port}]" URL --next --no-alpn -w ... URL`; Curl prints `[1 P][1 Q]`, because `OptionGroupConnectionSettings.Tls` and `ProxyTls` compare the ALPN setting, which curl's `Curl_ssl_conn_config_match` does not. See ADR-1491.

## Acceptance criteria

- [x] The command above prints `[1 P][0 P]` with the same port twice.
- [x] A unit test in `Curl.Engine.UnitTests` pins that two groups differing only in `--no-alpn` have equal connection settings.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- `OptionGroupConnectionSettings.Of` now leaves `UseAlpn` on in both `Tls` and `ProxyTls`, so `--no-alpn` is not compared (ADR-1496). The signature is unchanged, so nothing outside `touches` changed.
- Built `curl.exe` against `Record-CurlExchange.ps1 -HoldOpenMilliseconds 3000 -AnswerHeldRequests 1` printed `[1 57869][0 57869]`.
- `dotnet build`: 0 warnings, 0 errors. Fast tests: exit 0. `Measure-CodeQuality.ps1 -Library Curl.Engine.UnitLibrary`: 0 failing members.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: f09c9c5d 12a2e8aa 3d836d5e.
- 2026-11-28: Doing -> Done. A --next group given --no-alpn reuses an earlier group's kept-alive connection, as curl does
