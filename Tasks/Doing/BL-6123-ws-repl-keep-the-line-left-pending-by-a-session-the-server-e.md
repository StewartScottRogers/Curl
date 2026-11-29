---
id: BL-6123
title: ws-repl: keep the line left pending by a session the server ended for the next URL's session
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extension.WebSocketRepl.UnitLibrary/Transfer, Curl.Extension.WebSocketRepl.UnitLibrary/Session, Curl.Extension.WebSocketRepl.UnitTests]
requirement: none
created: 2026-11-28
completed:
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

- [ ] A unit test in `Curl.Extension.WebSocketRepl.UnitTests` runs two sessions from one hook, the server closing the first while a line is awaited, and the second session sends that line when it arrives.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: acf316f2 3d836d5e.
