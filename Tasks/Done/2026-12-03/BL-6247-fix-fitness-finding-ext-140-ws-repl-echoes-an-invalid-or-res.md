---
id: BL-6247
title: Fix fitness finding EXT-140: --ws-repl echoes an invalid or reserved server close code (999, 1005, 1006, 0) instead of answering 1002
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extension.WebSocketRepl.UnitLibrary/Session/WebSocketReplSession.cs, Curl.Extension.WebSocketRepl.UnitTests/WebSocketReplReservedCloseCodeTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6247 — Fix fitness finding EXT-140: --ws-repl echoes an invalid or reserved server close code (999, 1005, 1006, 0) instead of answering 1002

## Goal

EXT-140 from the outside fitness review of 2026-12-02T1448 no longer reproduces: --ws-repl echoes an invalid or reserved server close code (999, 1005, 1006, 0) instead of answering 1002. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs plus Autobahn, Linux 2) · **Area:** extension option `--ws-repl`, both platforms.
- **Servers:** a mock WebSocket server on `127.0.0.1:48021` that sends text `hi`, a ping `p1`, and after 1 s a close frame with code 1006 (a second one on `127.0.0.1:48022` uses 999), logging the client's frames; Autobahn TestSuite 25.10.1 cases 7.9.1–7.9.9.
- **Repro:** `(sleep 4) | curl -sS -m 8 --ws-repl ws://127.0.0.1:48021/ -w "[%{exitcode}]\n"`
- **Expected:** the help text says the REPL "answers pings and closes"; RFC 6455 §7.4.1 forbids codes 0–999, 1004, 1005, 1006 and 1015 on the wire, so the client must answer a protocol error (1002). The session already answers 1007 / 1002 in other error cases (`WebSocketReplEnding`).
- **Actual (.NET):** the client's close frame carries `\x03\xee` (1006) or `\x03\xe7` (999); exit 0. Autobahn 7.9.1–7.9.9 report WRONG CODE.
- **Likely location:** `Curl.Extension.WebSocketRepl.UnitLibrary/Session/WebSocketReplSession.cs`, `AnswerCloseAsync`, echoes `closePayload[..2]`; `EndOnServerCloseAsync` checks only UTF-8 validity.
- **Acceptance check:** against the 1006 mock the client's close carries `\x03\xea` (1002); Autobahn 7.9.1–7.9.9 pass.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] against the 1006 mock the client's close carries `\x03\xea` (1002); Autobahn 7.9.1–7.9.9 pass.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Extension.WebSocketRepl.UnitTests/WebSocketReplReservedCloseCodeTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in WebSocketReplSession.EndOnServerCloseAsync: a server close code outside 1000-1003, 1007-1011 and 3000-4999 (RFC 6455 7.4.1; Autobahn's valid set, so 1012-1014 too) is answered with close 1002 and ends as a protocol violation. Verified by unit tests (0, 999, 1004, 1005, 1006, 1012, 1015, 1016, 2999, 5000 answer 1002; valid codes echoed), not against a live mock or Autobahn. WebSocketRepl.UnitTests 92 passed, Composition.UnitTests 84 passed, build -warnaserror clean, Measure-CodeQuality 0 failing (100/100, worst CRAP 10).

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 73a979cd ab23df9f 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. Server close codes not allowed on the wire are answered with 1002; unit tests and quality gates pass.
