---
id: BL-6142
title: Send no Accept-Encoding under --compressed for an ftp URL forwarded through a proxy, as curl sends none
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/EngineTransferSettings.cs, Curl.Engine.UnitLibrary/HttpRequestOptionsMapping.cs, Curl.Console/EasyOptionsFromCommandLine.cs, Curl.Console.UnitTests/FtpCompressedTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6142 — Send no Accept-Encoding under --compressed for an ftp URL forwarded through a proxy, as curl sends none

## Goal

An `ftp` URL forwarded through an HTTP proxy under `--compressed` is requested with no `Accept-Encoding` header, as curl requests it.

## Context

Measured while doing BL-6127 (2026-11-29, Windows, real curl 8.22.0) with `Record-CurlExchange.ps1`: `-s -x http://127.0.0.1:PORT -H "X-A: 1" -e http://ref.test/ --compressed -d a=1 ftp://example.test/f` sends the same request from both except that Curl adds `Accept-Encoding: deflate, gzip, br, zstd` after `Accept`; curl sends none (`-H`, `-e` and `-d` are sent). curl's tool sets some HTTP options only for an `http` or `https` URL (ADR-1500); `EngineTransferSettings.IgnoresFollowLocation` does the same for `-L`. Measure `--tr-encoding` and `--raw` too, and whether a compressed response is then decoded.

## Acceptance criteria

- [x] The command line above sends what real curl sends.
- [x] A focused unit test in the fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-29 (Windows, real curl 8.22.0, `Record-CurlExchange.ps1`), forwarded `ftp` URL:
  `--compressed` sends no `Accept-Encoding` and writes a `Content-Encoding: gzip` body undecoded;
  `--tr-encoding` sends no `TE`/`Connection: TE` and fails an unasked gzip transfer coding with
  exit 61; `--raw` applies (chunked body written as it arrived).
- Fix (ADR-1501): `EngineTransferSettings.IgnoresEncodingRequests`, set by `Curl.Console` for an
  `ftp` URL; `HttpRequestOptionsMapping` then sets neither `Compressed` nor `TransferEncoding`.
- Checked: the Context command line's request equals real curl's but for the version in
  `User-Agent`; `dotnet build` 0 warnings; fast tests pass; `Measure-CodeQuality.ps1 -Library
  Curl.Engine.UnitLibrary,Curl.Console` reports 0 failing members.
- Found beside it, filed as a follow-up: curl also drops `--http1.0`, `--proxy-header`,
  `--http0.9` and `--aws-sigv4`'s parameters for an `ftp` URL; Curl does not.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 64a08bc4 48cc034b d08bff81 3d836d5e.
- 2026-11-29: Doing -> Done. An ftp URL forwarded through a proxy asks for no encoding under --compressed or --tr-encoding, as curl (ADR-1501)
