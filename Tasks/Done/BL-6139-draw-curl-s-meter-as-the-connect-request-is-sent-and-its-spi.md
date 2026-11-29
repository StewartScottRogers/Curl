---
id: BL-6139
title: Draw curl's meter as the CONNECT request is sent, and its -# spinner for a failed tunnel
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6131]
touches: [Curl.Console/CurlCommandRunner.cs, Curl.Console/ProxyConnectProgressTransferEvents.cs, Curl.Console/CLAUDE.md, Curl.Console.UnitTests/CurlCommandRunnerTunnelMeterTimingTests.cs, Curl.Engine.UnitLibrary/TransferProgressRecorder.cs, Curl.Engine.UnitTests/TransferProgressRecorderProxyConnectTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-29
---
# BL-6139 — Draw curl's meter as the CONNECT request is sent, and its -# spinner for a failed tunnel

## Goal

A transfer through an HTTP proxy's CONNECT tunnel draws its progress meter or `-#` bar when curl does: as the CONNECT request is sent.

## Context

Found by BL-6131 (ADR-1497), measured on Windows against curl 8.21.0 Schannel with `Record-CurlExchange.ps1 -Script`, `-p -x <proxy>`: under `-v` curl writes the meter's header and zero row between the CONNECT request lines and the proxy's `< HTTP/1.1 ...` lines; when the proxy never answers (`-m 1`) curl still draws them before `curl: (28)`; under `-#` a failed tunnel writes `\r#=#=#` padded with spaces, then `curl: (N)`. Curl draws the meter after the failure's `-v` lines, none for an unanswered CONNECT, and no `-#` bar. Widen `touches` if the connector needs a new report to the progress sink.

## Acceptance criteria

- [x] The stderr bytes of the three cases above match curl's for `https://` and `imaps://` on Windows, timing figures apart.
- [x] A focused unit test in each changed library's own `.UnitTests` project pins them (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- 2026-11-29: touches changed. The connector needed no new report (it already passes the CONNECT request and reply to the transfer's events), so the two Networking files were dropped; added the new console events class, Curl.Console/CLAUDE.md and the progress recorder with its test in Curl.Engine. No other task in Doing on origin/work/dark-factory named them.
- Measured curl 8.22.0 (Record-CurlExchange.ps1 -Script); decision and bytes in ADR-1501. Curl.exe matched them for -v refused, -m 1 and -m 3 unanswered, late refused meter, -# unanswered and -# refused after a delay. A reply sent at once draws no -# frame in either, only the newline.
- Left as it was: the -# bar is still written after the transfer (ADR-0082), so under -v -# the frames follow the -v lines.
- The fast tests pin platform-neutral bytes (line endings normalised) on a manual clock.
- Verified: build -warnaserror clean, format clean on changed files, fast tests pass (Console 3401, Engine 3356, none failed anywhere); Measure-CodeQuality for Curl.Console and Curl.Engine.UnitLibrary: 0 failing members.

## Log

- 2026-11-28: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 73b902ee 074e02de 3d836d5e.
- 2026-11-29: Doing -> Done. Curl draws the meter as a proxy CONNECT is sent, and the -# spinner while its reply is awaited, as curl does
