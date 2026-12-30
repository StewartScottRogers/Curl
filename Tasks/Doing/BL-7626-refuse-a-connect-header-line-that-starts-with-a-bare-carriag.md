---
id: BL-7626
title: Refuse a CONNECT header line that starts with a bare carriage return, as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs]
requirement: none
created: 2026-12-29
completed:
---
# BL-7626 — Refuse a CONNECT header line that starts with a bare carriage return, as curl does

## Goal

A stray carriage return in a CONNECT reply gives curl 8.24.0's exit code and output.

## Context

Found by the second review before `v1.0.1` (2026-12-29); `v1.0.0` has it too.

1. A header line that starts with a bare CR (`\r\n\rX: y`): curl ends with exit 8, "Carriage return found in header". Curl accepts the reply and ends with exit 0, because `HttpProxyTunnel.HoldsStrayCarriageReturn` returns early for a CR in the first place.
2. A stray CR in a line folded onto the status line: both end with exit 8, but curl writes no header and reports `%{http_connect}` 000. Curl writes the status line and reports 200.

## Acceptance criteria

- [ ] Both cases are measured with curl 8.24.0 on Windows and Linux, and Curl's exit code, `-D` output, `%{http_connect}` and stderr are the same; a unit test pins each.
- [ ] The empty line that ends a head, as CRLF and as a bare LF, still ends it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: d2954e3e 06315927 c271975f efc6e1b7.
