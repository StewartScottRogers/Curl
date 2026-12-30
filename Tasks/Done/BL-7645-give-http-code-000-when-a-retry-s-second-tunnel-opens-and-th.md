---
id: BL-7645
title: Give http_code 000 when a retry's second tunnel opens and the server says nothing
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7645 — Give http_code 000 when a retry's second tunnel opens and the server says nothing

## Goal

`%{http_code}` is 000, as curl 8.24.0 prints, when a retry's second CONNECT opens the tunnel and the server then closes without answering.

## Context

Measured in BL-7640 on Windows: `--anyauth -u u:p -p -x <proxy> http://h.invalid/`, 401 with `Connection: close`, second CONNECT answered `HTTP/1.1 200 F` with no headers, then close: curl `000 200 148 0` (`http_code http_connect size_header num_headers`), exit 52; Curl `401 200 148 0`. `StatusSoFar` in `HttpProtocolHandler.Exchange.cs` keeps the 401's status; BL-7518 measured that for a retry on the same connection (read from the code), so measure both.

## Acceptance criteria

- [x] Unit tests pin `%{http_code}` for a silent server on a second tunnel and on the same connection, as measured.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
## Notes

Session lane 3, 2026-12-30. Fixed in 0e24677d08. No ADR.

Measured with curl 8.24.0 on Windows: a new tunnel that meets silence gives 000 (version and content type kept); a direct retry keeps 401, on a new
connection or after a kept one says nothing. curl retries a silent kept connection on a new one, so through a tunnel "the same connection" also ends 000.
Curl built here matches. Tests: `HttpTunnelAuthRetryReportTests.cs`. All four gates: CI run 52799682607.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: bbf6cca6 c271975f.
- 2026-12-30: Doing -> Done. CI run 52799682607 passed
