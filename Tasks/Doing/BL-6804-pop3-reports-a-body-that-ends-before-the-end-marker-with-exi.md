---
id: BL-6804
title: POP3 reports a body that ends before the end marker with exit 18, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3BodyDecoder.cs]
requirement: none
created: 2026-12-16
completed:
---
# BL-6804 — POP3 reports a body that ends before the end marker with exit 18, as curl 8.24.0

## Goal

A POP3 download whose connection ends before the CRLF.CRLF end marker fails with `curl: (18) POP3 response ended before the end-of-body marker`, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `pop3: report premature EOF [372]`. Measured 2026-12-16 with a Record-CurlExchange script server (greeting, CAPA -ERR, USER, PASS, then `+OK` CRLF `line1` CRLF `line2` CRLF and close; also without the final CRLF; also `+OK` CRLF only): curl 8.24.0 writes the lines received and exits 18 with the message; Curl writes the same and exits 0. A complete body ending with a dot line exits 0 in both. See `Pop3BodyDecoder.cs` and the handler that drains it.

## Acceptance criteria

- [ ] The three truncated answers exit 18 with the message; the complete one exits 0.
- [ ] A focused unit test in Curl.Original.Protocol.Pop3.UnitTests pins it.
- [ ] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 8bc3925b 158f37de 5f6ca825.
