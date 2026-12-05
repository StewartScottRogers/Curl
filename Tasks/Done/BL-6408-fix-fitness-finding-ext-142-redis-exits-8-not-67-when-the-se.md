---
id: BL-6408
title: Fix fitness finding EXT-142: redis exits 8, not 67, when the server accepts `HELLO 3` and then answers the command with `NOAUTH`
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/Redis/Curl.Extended.Protocol.Redis.UnitLibrary/Client/RedisClientFlow.cs, Extended/Protocols/Redis/Curl.Extended.Protocol.Redis.UnitTests/RedisNoauthOnCommandExitCodeTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6408 — Fix fitness finding EXT-142: redis exits 8, not 67, when the server accepts `HELLO 3` and then answers the command with `NOAUTH`

## Goal

EXT-142 from the outside fitness review of 2026-12-04T2128 no longer reproduces: redis exits 8, not 67, when the server accepts `HELLO 3` and then answers the command with `NOAUTH`. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `EXT-142`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** extended protocol `redis`, authentication
- **Server:** `docker run -d --name x-kvrocks -p 127.0.0.1:39653:6666 apache/kvrocks:2.17.0 --requirepass smokepw`
- **Repro:** `curl -sS redis://127.0.0.1:39653/PING; echo rc=$?`
- **Expected (port's own rule):** a refused login exits 67 — the redis library states "NOAUTH or WRONGPASS ... end with exit 67" (`RedisClientFlow`, conformance case Redis:HELLO-4). valkey 9.2, redis 8.8.4 and dragonfly 2.1 answer HELLO with NOAUTH and the port already exits 67 there. NOAUTH on the command itself is the same condition.
- **Actual (.NET):** `curl: (8) Redis server answered PING with error: NOAUTH Authentication required.`, exit 8.
- **Likely location:** `Extended/Protocols/Redis/Curl.Extended.Protocol.Redis.UnitLibrary/Client/RedisClientFlow.cs` (the NOAUTH/WRONGPASS check covers only the HELLO reply, around line 67).
- **Acceptance check:** the repro prints `curl: (67) …NOAUTH…` and `rc=67`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `curl: (67) …NOAUTH…` and `rc=67`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Redis/Curl.Extended.Protocol.Redis.UnitTests/RedisNoauthOnCommandExitCodeTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 58d5ce74 530f2d21 06ae493a efc6e1b7.
- 2026-12-05: Repro (PowerShell mock accepting HELLO 3, answering PING with NOAUTH): before 'curl: (8) ...' rc=8, after 'curl: (67) Redis server answered PING with error: NOAUTH Authentication required.' rc=67.
- 2026-12-05: Doing -> Done. Repro (PowerShell mock accepting HELLO 3, answering PING with NOAUTH): before 'curl: (8) ...' rc=8, after 'curl: (67) Redis server answered PING with error: NOAUTH Authentication required.' rc=67.
