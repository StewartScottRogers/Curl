---
id: BL-6126
title: Forward an ftp URL through an HTTPS proxy without -p, as curl does, and report %{scheme} https
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/RoutingFtpProtocolHandler.cs, Curl.Engine.UnitTests/RoutingFtpProtocolHandlerTests.cs, Curl.Engine.UnitTests/RoutingFtpProtocolHandlerSchemeTests.cs, Curl.Engine.UnitLibrary/ProxyTransferModeType.cs, Curl.Engine.UnitTests/ProxyTransferModeTypeTests.cs, Curl.Engine.UnitLibrary/EngineComposition.cs, Curl.Engine.UnitLibrary/CLAUDE.md, Curl.Console/CLAUDE.md]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6126 — Forward an ftp URL through an HTTPS proxy without -p, as curl does, and report %{scheme} https

## Goal

An `ftp` URL sent through an HTTPS proxy without `-p` is performed as curl performs it, and reports `%{scheme}` as curl does.

## Context

Found while doing BL-6098 (2026-11-28, Windows, real curl 8.22.0 Schannel): `-s -x https://nonexistent.invalid:1 -w "%{exitcode}|%{scheme}" ftp://example.test/` prints `5|https` from real curl and `5|ftp` from Curl, so curl appears to forward it as HTTP. Measure the request curl sends to a TLS proxy with `Record-CurlExchange.ps1` first. `RoutingFtpProtocolHandler` forwards only `Http` and `Http10` proxies (ADR-0323, ADR-1485).

## Acceptance criteria

- [x] The command line above prints `5|https`, matching real curl.
- [x] The request Curl sends to an HTTPS proxy for an `ftp` URL without `-p` matches the one measured from real curl, which Notes records.
- [x] A focused unit test in `Curl.Engine.UnitTests` pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured on Windows, real curl 8.22.0 (Schannel), `Record-CurlExchange.ps1 -Tls`, with `--proxy-insecure -x https://127.0.0.1:18461 -U pu:pp -u a:b -B ftp://example.test/dir/f.txt`. The TLS proxy is sent:
  `GET ftp://a:b@example.test/dir/f.txt HTTP/1.1`, `Host: example.test:21`, `Proxy-Authorization: Basic cHU6cHA=`, `Authorization: Basic YTpi`, `User-Agent: curl/8.22.0`, `Accept: */*`, `Proxy-Connection: Keep-Alive`, then a blank line (CRLF endings). Without `-U`, `-u` and a path: `GET ftp://example.test/ HTTP/1.1`, `Host`, `User-Agent`, `Accept`, `Proxy-Connection`. Both print `hello|0|https`.
- Curl's `request.bin` and `stdout.bin` are byte-identical to curl's for both, and `-x https://nonexistent.invalid:1` prints `5|https`.
- `--proxy-http2` is refused by the reference build ("the installed libcurl version does not support this"), so an HTTP/2 proxy was not measured.
- Plan: `RoutingFtpProtocolHandler` forwards through `Https` too and names `https` as the result's scheme (ADR-1489). The HTTP handler already served an `ftp` URL through an HTTPS forward proxy, so it did not change.
- Widened `touches`: `ProxyTransferModeType` (and its test) limited `;type=` to `Http`/`Http10`, which would have left it off the newly forwarded HTTPS case; `EngineComposition.cs`'s doc comment and the Engine and Console `CLAUDE.md` said only an HTTP proxy forwards. No other task in Doing named any of them.
- Quality: the full `Measure-CodeQuality.ps1 -Library Curl.Engine.UnitLibrary` run (44 minutes) reported one failing member, the new `ForwardingProxyOf` (complexity 12). It was split (`IsHttpOrHttps`). No time for a second full run, so the recheck collected coverage from `Curl.Engine.UnitTests` alone and ran the script with `-SkipTestRun`: no member of `RoutingFtpProtocolHandler` or `ProxyTransferModeType` is listed (the other members it lists are covered by other test projects, and passed the full run).
- The fast tests pass on the final code (59272 passed). The new tests use in-memory fakes, so they are platform-neutral.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 40304072 bc52a673 31332653 d08bff81 3d836d5e.
- 2026-11-28: Doing -> Done. An ftp URL through an HTTPS proxy without -p is forwarded to it as curl does and reports %{scheme} https
