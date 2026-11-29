---
id: BL-6127
title: Do not follow a redirect answered to a forwarded ftp transfer under -L, as curl does not
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/EngineTransferSettings.cs, Curl.Engine.UnitLibrary/HttpRequestOptionsMapping.cs, Curl.Engine.UnitTests/HttpRequestOptionsMappingFollowLocationTests.cs, Curl.Console/EasyOptionsFromCommandLine.cs, Curl.Console.UnitTests/FtpFollowLocationTests.cs, Curl.Console/CLAUDE.md]
requirement: none
created: 2026-11-28
completed: 2026-11-29
---
# BL-6127 — Do not follow a redirect answered to a forwarded ftp transfer under -L, as curl does not

## Goal

Under `-L`, a redirect answered to an `ftp` transfer forwarded through an HTTP proxy is not followed, as curl does not follow it.

## Context

Measured while doing BL-6098 (2026-11-28, Windows, real curl 8.22.0 Schannel) with `Record-CurlExchange.ps1`: `-s -L -x http://127.0.0.1:PORT -w "%{exitcode}|%{scheme}|%{url_effective}|%{response_code}" ftp://example.test/f` answered `302` with `Location: http://example.test/g` prints `0|http|ftp://example.test/f|302` after one request; Curl requests the target and prints `0|http|http://example.test/g|200`. With `--proto-redir =http` and `Location: ftp://example.test/g` curl prints the same `0|...|302`; Curl exits 1 with `1|ftp|ftp://example.test/g|302`. A redirect from an `http` URL to an `ftp` one through the proxy is followed by both. A forwarded result is marked by `TransferResult.ConnectionScheme` (ADR-1485).

## Acceptance criteria

- [x] Both command lines above print what real curl prints and send one request.
- [x] A focused unit test in the fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Cause (ADR-1500): the curl tool sets `CURLOPT_FOLLOWLOCATION` by the transfer URL's scheme, so an
  `ftp` URL gets none. libcurl itself follows: measured, `-L` from `http://example.test/start`
  through `ftp://example.test/f` (302) to `http://example.test/g` follows both redirects.
- Measured with curl 8.22.0 and `Record-CurlExchange.ps1` on Windows, first URL `ftp`: `-L`,
  `--follow`, `-L --max-redirs 0`, `-L --proto-redir =http`, a relative `Location` and a
  `foo://` one all write the 3xx body, exit 0, report the target as `%{redirect_url}` and send one
  request. Curl's `-s` output (stdout) and request count matched curl's for each, and for the chain.
- Fix: `EngineTransferSettings.IgnoresFollowLocation`, set by `Curl.Console` for an `ftp` URL.
  `RedirectFollower` and `RoutingFtpProtocolHandler` are unchanged, because a rule there would also
  stop a library handle following, and the HTTP handler would still drop the 3xx body. `touches`
  was changed to the files the fix needs (plus `Curl.Console/CLAUDE.md`); none was named by another
  task in Doing.
- Verified: `dotnet build` 0 warnings, fast tests exit 0, `dotnet format --verify-no-changes` on the
  changed files, `Measure-CodeQuality.ps1` for `Curl.Engine.UnitLibrary` and `Curl.Console`: 0
  failing members.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 5f0d3459 48cc034b d08bff81 3d836d5e.
- 2026-11-29: Doing -> Done. Redirects answered to a forwarded ftp URL are not followed, as curl does not follow them (ADR-1500)
