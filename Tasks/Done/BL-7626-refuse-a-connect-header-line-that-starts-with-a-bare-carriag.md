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
completed: 2026-12-30
---
# BL-7626 — Refuse a CONNECT header line that starts with a bare carriage return, as curl does

## Goal

A stray carriage return in a CONNECT reply gives curl 8.24.0's exit code and output.

## Context

Found by the second review before `v1.0.1` (2026-12-29); `v1.0.0` has it too.

1. A header line that starts with a bare CR (`\r\n\rX: y`): curl ends with exit 8, "Carriage return found in header". Curl accepts the reply and ends with exit 0, because `HttpProxyTunnel.HoldsStrayCarriageReturn` returns early for a CR in the first place.
2. A stray CR in a line folded onto the status line: both end with exit 8, but curl writes no header and reports `%{http_connect}` 000. Curl writes the status line and reports 200.

## Acceptance criteria

- [x] Both cases are measured with curl 8.24.0 on Windows and Linux, and Curl's exit code, `-D` output, `%{http_connect}` and stderr are the same; a unit test pins each.
- [x] The empty line that ends a head, as CRLF and as a bare LF, still ends it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Cause 1: `HoldsStrayCarriageReturn` skipped a line whose first byte is the CR. Cause 2: a refused continuation line kept the line it continues; curl holds that line back, so `-D` and `%{size_header}` lose it, `-v` shows the two joined, and a lost status line leaves `%{http_connect}` 000. The same held for a NUL byte, fixed with it.
- Measured with curl 8.24.0 (official Windows build, and an OpenSSL build in WSL) against Curl built from this tree: 14 replies, identical on Linux; on Windows identical but for `Nul byte` against `NUL byte` (BL-7633).
- A close inside a folded line is BL-7632. No ADR: the behaviour is curl's.
- Commits `fix(networking): BL-7626 ...` (two). Networking tests 8495 passed, 39 skipped; gates 0 failing members.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: d2954e3e 06315927 c271975f efc6e1b7.
- 2026-12-30: Doing -> Done. CI run 52703436527 passed
