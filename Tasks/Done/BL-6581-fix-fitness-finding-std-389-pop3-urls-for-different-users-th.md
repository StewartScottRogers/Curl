---
id: BL-6581
title: Fix fitness finding STD-389: POP3 URLs for different users: the port QUITs the earlier user's connection; curl keeps it and reuses it
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3ProtocolHandler.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitTests/FitnessStd389Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6581 — Fix fitness finding STD-389: POP3 URLs for different users: the port QUITs the earlier user's connection; curl keeps it and reuses it

## Goal

STD-389 from the outside fitness review of 2026-12-08T2149 no longer reproduces: POP3 URLs for different users: the port QUITs the earlier user's connection; curl keeps it and reuses it. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-389`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows twice, Linux once; WSL 8.18 agrees with System32) · **Area:** POP3 connection reuse (IMAP and SMTP already match)
- **Mock:** a POP3 server: greeting `+OK mock <1.2@x>`; CAPA `USER` / `SASL PLAIN LOGIN`; `AUTH PLAIN` answered `+ ` then `+OK`; RETR returns a short message ending `.\r\n`; QUIT answered `+OK`; it logs each connection and its commands.
- **Repro:** `curl -sS "pop3://u:p@127.0.0.1:<p>/1" "pop3://v:q@127.0.0.1:<p>/3" "pop3://u:p@127.0.0.1:<p>/4" -o NUL -o NUL -o NUL -w "%{num_connects} "`
- **Expected (System32 curl 8.23.0):** `1 1 0`. Two connections: conn1 logs in as u (RETR 1, later RETR 4), conn2 as v (RETR 3); both QUIT at exit.
- **Actual (.NET):** `1 1 1`. Three connections: conn1 (u, RETR 1, then QUIT before conn2 opens), conn2 (v, RETR 3, QUIT), conn3 (u again, RETR 4, QUIT). The same with `-u u:p URL1 --next -u v:q URL2`.
- **Likely location:** `Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3ProtocolHandler.cs`, `ConnectAsync` (lines 183–193): the pool hands back the kept connection for the other login and the loop disposes it (sending QUIT) instead of leaving it pooled and opening a new one beside it.
- **Acceptance check:** the repro prints `1 1 0`, the mock sees two connections, and both QUITs come at the end.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `1 1 0`, the mock sees two connections, and both QUITs come at the end.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitTests/FitnessStd389Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: POP3 `ConnectAsync` disposed (QUIT) a pooled connection kept for another login. Fix: like IMAP and SMTP, it now marks it reusable and hands it back to the cache after the connect loop, so it stays pooled and QUITs at exit. Tests: new FitnessStd389Tests (u, v, u: 2 connections, u reused, both QUIT at end); Pop3ProtocolHandlerKeptConnectionTests another-user test updated (it pinned the old QUIT-early behaviour). Not verified against live curl 8.23.0 (the finding's measurement trusted).

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 571dd984 0eef1dc1 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. POP3 keeps the other login's connection pooled, as curl does
