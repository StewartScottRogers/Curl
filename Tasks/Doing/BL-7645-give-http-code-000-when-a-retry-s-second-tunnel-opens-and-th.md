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
completed:
---
# BL-7645 — Give http_code 000 when a retry's second tunnel opens and the server says nothing

## Goal

`%{http_code}` is 000, as curl 8.24.0 prints, when a retry's second CONNECT opens the tunnel and the server then closes without answering.

## Context

Measured in BL-7640 on Windows: `--anyauth -u u:p -p -x <proxy> http://h.invalid/`, 401 with `Connection: close`, second CONNECT answered `HTTP/1.1 200 F` with no headers, then close: curl `000 200 148 0` (`http_code http_connect size_header num_headers`), exit 52; Curl `401 200 148 0`. `StatusSoFar` in `HttpProtocolHandler.Exchange.cs` keeps the 401's status; BL-7518 measured that for a retry on the same connection (read from the code), so measure both.

## Acceptance criteria

- [ ] Unit tests pin `%{http_code}` for a silent server on a second tunnel and on the same connection, as measured.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: bbf6cca6 c271975f.
