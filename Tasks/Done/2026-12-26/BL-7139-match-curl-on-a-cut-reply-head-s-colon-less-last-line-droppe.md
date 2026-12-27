---
id: BL-7139
title: Match curl on a cut reply head's colon-less last line, dropped folded line and lone-CR header count
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-23
completed: 2026-12-26
---
# BL-7139 — Match curl on a cut reply head's colon-less last line, dropped folded line and lone-CR header count

## Goal

The three differences BL-7127 left in a reply head the peer's close cuts off no longer differ from curl 8.24.0.

## Context

Measured in BL-7127 (ADR-1778) against the official curl 8.24.0 Windows build: (1) over HTTP/1.1, `200 OK`, `bad`, close is exit 0 with `bad` left out of `-D`; Curl exits 8 (`ws` already matches). (2) over `ws`, `101`, `Upgrade: websocket`, a space, close: curl's `-v` shows the header with no line ending, Curl shows none; over both, curl's `-v` also shows any unfinished line (`< Z: par`), Curl does not. (3) over HTTP/1.1, `103`, a lone carriage return, close: exit 52 in both, but `%{num_headers}` is 0 in curl and 1 in Curl.

## Acceptance criteria

- [x] Each of the three cases gives curl 8.24.0's exit code, `-v` lines, `-D` file and `-w` numbers through `curl.exe`.
- [x] A focused unit test in each changed library's `.UnitTests` project, seen to fail first.

## Notes

- 2026-12-25: Matched 8.24.0 (39 of 50 case/scheme runs byte-identical apart from trace lines). A colon-less last line at close is exit 0 with `< bad` and `* Invalid response header`; unfinished and dropped folded lines show in -v with no line ending, over http and ws.
- The claimed num_headers 0 against 1 for `103` + lone CR did not reproduce (both 0; with `A: 1` both 1). The HTTP difference found there was the missing `< \r` -v line, now shown.
- Fail first: with the old libraries 9 of 32 Http and 9 of 35 Ws cut-head tests failed.
- Remaining differences, filed: held-open connection (BL-7401), cut status line (BL-7402), `103` + empty line + CR (BL-7403), refused last line at close (BL-7404).
- `dotnet format` on the Ws tests fails only on WsProtocolHandlerStopsAtCloseTests.cs import order, not touched here (BL-7405).
- Decision recorded in ADR-1965 (amends ADR-1778). Commits: the two `fix(http,ws): BL-7139` ones and `docs(adr): BL-7139`.

## Log

- 2026-12-23: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: 273f4c3f 9382e6d3.
- 2026-12-26: Doing -> Done. CI run 51965601730 passed
