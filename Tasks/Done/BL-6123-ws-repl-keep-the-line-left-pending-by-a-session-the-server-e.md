---
id: BL-6123
title: ws-repl: keep the line left pending by a session the server ended for the next URL's session
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extension.WebSocketRepl.UnitLibrary/Transfer, Curl.Extension.WebSocketRepl.UnitLibrary/Session, Curl.Extension.WebSocketRepl.UnitTests, Curl.Extension.WebSocketRepl.UnitLibrary/WebSocketReplExtension.cs, Curl.Extension.WebSocketRepl.UnitLibrary/CLAUDE.md, Documentation/Planning/Decisions/ADR-1482-the-websocket-repl-reads-lines-off-the-session-thread-and-closes-1007-on-a-bad-reason.md]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6123 — ws-repl: keep the line left pending by a session the server ended for the next URL's session

## Goal

With `--ws-repl` on two URLs, the first line typed after the server ends the first session is sent on the second session.

## Context

BL-6120 made `WebSocketReplSession` await each line on a thread-pool thread and abandon that wait when the session
ends (ADR-1482). The abandoned read of `Console.In` stays pending, takes the next line typed and drops it, so the next
URL's session never sees it. The pending read has to be carried by something that outlives one session, such as a
line reader `WebSocketReplTransferHook` holds and hands to each session.

## Acceptance criteria

- [x] A unit test in `Curl.Extension.WebSocketRepl.UnitTests` runs two sessions from one hook, the server closing the first while a line is awaited, and the second session sends that line when it arrives.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Delivered in this session without pipeline subagents (small change, run cost cap).
- `WebSocketReplLineReader` (Session) holds the pending read; a line is used up only once sent (ADR-1492, amends ADR-1482).
- `WebSocketReplExtension` shares one reader of standard input across hooks, so `--next` groups keep the line too.
  Parallel sessions take turns at it, so no line is sent twice.
- Added to `touches`: `WebSocketReplExtension.cs`, the library's `CLAUDE.md` and ADR-1482. No other task in Doing named them.
- Test: `ExecuteAsync_ServerClosesWhileALineIsAwaited_TheNextSessionSendsThatLine`.
- Checks: `dotnet build` clean; fast tests green; format clean; quality 100% line and branch, 0 failing members. The full
  solution run preceded the last edit (`&&` to `&`, plus one reader test); the quality run rebuilt and passed that project (71 tests).

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: acf316f2 3d836d5e.
- 2026-11-28: Doing -> Done. --ws-repl keeps the line a server-ended session was awaiting and sends it on the next URL's session (ADR-1492)
