---
id: BL-6409
title: Fix fitness finding EXT-143: amqp (0-9-1) exits 8, not 67, on a wrong password when the broker closes with reply code 530
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ClientFlow.cs, Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitTests/Amqp0ConnectionCloseDuringLoginExitCodeTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6409 — Fix fitness finding EXT-143: amqp (0-9-1) exits 8, not 67, on a wrong password when the broker closes with reply code 530

## Goal

EXT-143 from the outside fitness review of 2026-12-04T2128 no longer reproduces: amqp (0-9-1) exits 8, not 67, on a wrong password when the broker closes with reply code 530. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `EXT-143`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** extended protocol `amqp`, authentication
- **Server:** `docker run -d --name x-qpid -p 127.0.0.1:39682:5672 apache/qpid-broker-j:10.1.1-alpine` (valid user admin/admin)
- **Repro:** `curl -sS -u admin:bad -d x amqp://127.0.0.1:39682/%2F/q91; echo rc=$?`
- **Expected:** exit 67 (login denied), as the port already gives for LavinMQ's 403 and for wrong passwords on stomp, amqp1, nats, mqtt5 and xmpp. Any `connection.close` that arrives after `connection.start-ok` and before `connection.open-ok` is a refused login, whatever its reply code.
- **Actual (.NET):** `curl: (8) AMQP server sent connection.close: reply code 530, Authentication failed`, exit 8.
- **Likely location:** `Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ClientFlow.cs`, line 244 (`replyCode == AccessRefused ? LoginDenied : WeirdServerReply`).
- **Acceptance check:** the repro exits 67; a missing vhost after a good login (404) still exits 8.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro exits 67; a missing vhost after a good login (404) still exits 8.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitTests/Amqp0ConnectionCloseDuringLoginExitCodeTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 0ab14e07 53ca07c3 06ae493a efc6e1b7.
- 2026-12-05: Repro (PowerShell AMQP mock closing with 530 after start-ok): before rc=8, after 'curl: (67) AMQP server sent connection.close: reply code 530, NOT_ALLOWED - Authentication failed' rc=67; a 530 after tune-ok (bad vhost) still rc=8.
- 2026-12-05: Doing -> Done. Repro (PowerShell AMQP mock closing with 530 after start-ok): before rc=8, after 'curl: (67) AMQP server sent connection.close: reply code 530, NOT_ALLOWED - Authentication failed' rc=67; a 530 after tune-ok (bad vhost) still rc=8.
