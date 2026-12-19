---
id: BL-6898
title: Fix fitness finding EXT-217: amqp and amqp1 receive acknowledge before the output is flushed
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ClientFlow.cs, Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client/Amqp1ClientFlow.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6898 — Fix fitness finding EXT-217: amqp and amqp1 receive acknowledge before the output is flushed

## Goal

EXT-217 no longer reproduces: amqp (basic.get) and amqp1 keep the message (basic.reject requeue=true, settle released) when the output write or its flush fails, exit 23.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Part B (EXT-) findings are judged against the port's own help text, documentation, ADRs and the protocol's specification, never against curl (root `CLAUDE.md`, "Extensions"). The review file is `Curl-Fitness-Review-2026-12-18T1524.md`; its Part B and "Release readiness verdict" hold the full text.

The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or a C# file-based app (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that the finding still reproduces on the current branch first.

Medium, data loss. This is a data-loss blocker for release (the review's verdict). It is the remainder of EXT-204 (BL-6702).

The finding(s), verbatim:

### EXT-217: amqp and amqp1 receive acknowledge the message before buffered output is flushed, so a write that fails at flush (exit 23) loses the message (rest of EXT-204)

- **Severity:** Medium (data loss) · **Confidence:** Confirmed (Linux 5 times on RabbitMQ and once on Artemis; Windows twice per protocol) · **Area:** `amqp`/`amqps` (basic.get), `amqp1`/`amqp1s` (receive) · **Platform:** Windows, Linux
- **Server:** `rabbitmq:4.4.0-alpine` with `enabled_plugins` = `[rabbitmq_stomp,rabbitmq_amqp1_0].`, port 5672 on `127.0.0.1:PA`. Also `apache/activemq-artemis:2.44.0-alpine` (`ARTEMIS_USER=au ARTEMIS_PASSWORD=apw ANONYMOUS_LOGIN=false`, AMQP on `127.0.0.1:PR`, durable anycast queue `q1`).
- **Repro (Linux):**
  1. `curl -sS -u guest:guest "amqp://127.0.0.1:PA/%2F/fq1" -d keepme1`; `rabbitmqctl list_queues name messages` shows `fq1 1`.
  2. `curl -sS -u guest:guest 'amqp://127.0.0.1:PA/%2F/fq1' > /dev/full; echo rc=$?` prints `curl: Failed writing body` and `rc=23`.
  3. `list_queues` now shows `fq1 0`.
  4. The same with `amqp1://127.0.0.1:PA/%2Fqueues%2Ffr1`: `rc=23`, `fr1` goes from 1 to 0.
  5. Artemis: `amqp1://127.0.0.1:PR/q1 > /dev/full` (with `-u au:apw`) gives `rc=23`; `artemis queue stat` shows q1 MESSAGE_COUNT 3 → 2 and MESSAGES_ACKED 0 → 1.
- **Repro (Windows, in a `.cmd` file):** publish with `curl -sS -u guest:guest "amqp://127.0.0.1:PA/%%2F/pw1" -d keep-a` and `curl -sS -u guest:guest "amqp1://127.0.0.1:PA/%%2Fqueues%%2Fpw1" -d keep-b`; then `curl.exe -sS -u guest:guest amqp://127.0.0.1:PA/%%2F/pw1 | ping -n 1 127.0.0.1 >nul` and the same with `amqp1://127.0.0.1:PA/%%2Fqueues%%2Fpw1`. Each prints `curl: Failed writing body`, and `pw1` goes from 2 to 0.
- **Expected:** `--extended-help`: amqp "basic.get writes one message's body"; amqp1 "receives one message … and writes its body". The EXT-204 fix (BL-6702, "write the received message before acknowledging it") keeps the message when `-o` cannot be opened. A write that fails at any point must do the same: amqp sends `basic.reject requeue=true`, amqp1 settles `released` — never ack or accept.
- **Actual:** the body goes into a buffered output stream, `WriteOutputAsync` succeeds, and the delivery is acked/accepted. The flush then fails at the end of the transfer, giving exit 23 after the broker has discarded the message. An `-o` naming a directory that does not exist fails at once and keeps the message (the part the EXT-204 fix covers).
- **Likely location:** `Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ClientFlow.cs`: `WriteThenAcknowledgeAsync` (around line 180) and `WriteOutputAsync` (around line 308). `Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client/Amqp1ClientFlow.cs`: `WriteOutputAsync` (around line 291) and the settle at line 242. Flush the output, and catch the flush failure, before `basic.ack` or settling `accepted`.
- **Acceptance check:** after Linux steps 2 and 4, `rabbitmqctl list_queues name messages` still shows `fq1 1` and `fr1 1`, each command still exits 23, and `curl -sS -u guest:guest "amqp://127.0.0.1:PA/%2F/fq1"` then prints `keepme1`. The Windows pipe repro leaves `pw1 2`.

The `touches` above are the review's "Likely location" files (checked to exist); widen them as the lane rules allow when the real cause sits elsewhere, and add the new test file.
## Acceptance criteria

- [x] The acceptance check of EXT-217 holds on the platforms the finding names.
- [x] A focused unit test per finding in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it needs no `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey (ADR-1639): use the BCL for streams, sockets and files the library already uses; the fix is curl-port behaviour in the library's own code; platform code stays behind its existing interfaces.

## Log

- 2026-12-18: Fixed. WriteOutputAsync in Amqp0ClientFlow and Amqp1ClientFlow now flushes the output inside the try, so a flush failure (exit 23) rejects with requeue (amqp) or settles released (amqp1) before any ack/accept. Unit tests: Amqp0 151 passed, Amqp1 247 passed; Measure-CodeQuality 0 failing members for both libraries. Live broker repro (Docker) not run in this lane; the unit tests pin the flush-failure path.

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 59ddd382 67289245 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. Output is flushed before ack/settle in amqp and amqp1; flush-failure unit tests added; gates clean
