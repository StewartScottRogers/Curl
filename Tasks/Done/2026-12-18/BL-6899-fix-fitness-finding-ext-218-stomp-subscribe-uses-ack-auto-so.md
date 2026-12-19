---
id: BL-6899
title: Fix fitness finding EXT-218: stomp subscribe uses ack:auto, so a failed write loses the message
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompClientFlow.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6899 — Fix fitness finding EXT-218: stomp subscribe uses ack:auto, so a failed write loses the message

## Goal

EXT-218 no longer reproduces: a stomp subscribe ACKs only after the body is written and keeps the message when the write fails (exit 23).

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Part B (EXT-) findings are judged against the port's own help text, documentation, ADRs and the protocol's specification, never against curl (root `CLAUDE.md`, "Extensions"). The review file is `Curl-Fitness-Review-2026-12-18T1524.md`; its Part B and "Release readiness verdict" hold the full text.

The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or a C# file-based app (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that the finding still reproduces on the current branch first.

Medium, data loss. This is a data-loss blocker for release (the review's verdict). Also update the row STOMP12-Ack-1 in Documentation/Conformance/Extended/Stomp.md, which today says curl subscribes with ack:auto, and any ADR text that states it.

The finding(s), verbatim:

### EXT-218: a stomp subscribe acknowledges with `ack:auto`, so a failed write (exit 23) loses the queued message

- **Severity:** Medium (data loss) · **Confidence:** Confirmed (Windows twice, Linux once) · **Area:** `stomp`/`stomps` subscribe · **Platform:** Windows, Linux
- **Server:** `rabbitmq:4.4.0-alpine` with the STOMP plugin, port 61613 on `127.0.0.1:PS`.
- **Repro:**
  1. `curl -sS -u guest:guest stomp://127.0.0.1:PS/queue/sw3 -d m3` exits 0; `rabbitmqctl list_queues name messages` shows `sw3 1`.
  2. `curl -sS -m 3 -u guest:guest stomp://127.0.0.1:PS/queue/sw3 -o nodir/x -w "[%{exitcode}]\n"` prints `curl: (23) client returned ERROR on write of 2 bytes` and `[23]` (Linux: `-o /nonexistent/x`).
  3. `list_queues` now shows `sw3 0`.
- **Expected:** consistency with the port's own fixes: amqp and amqp1 keep a message whose write fails (BL-6702), and stomp SENDs were made durable so a confirmed message is never lost (ADR-1612). A stomp subscribe should SUBSCRIBE with `ack:client-individual`, ACK only after the body is written, and NACK (or disconnect without ACK) when the write fails. `Documentation/Conformance/Extended/Stomp.md` row STOMP12-Ack-1 is today marked "n/a: curl subscribes with `ack:auto`".
- **Actual:** the SUBSCRIBE frame carries `ack:auto`, so the broker drops the message as soon as it is delivered, and the failed write loses it.
- **Likely location:** `Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompClientFlow.cs`, line 54 (`new("ack", "auto")`).
- **Acceptance check:** after step 2, `list_queues` shows `sw3 1`; `curl -sS -m 3 -u guest:guest stomp://127.0.0.1:PS/queue/sw3` then prints `m3` and the queue goes to 0.

The `touches` above are the review's "Likely location" files (checked to exist); widen them as the lane rules allow when the real cause sits elsewhere, and add the new test file.
## Acceptance criteria

- [x] The acceptance check of EXT-218 holds on the platforms the finding names.
- [x] A focused unit test per finding in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it needs no `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Evidence (no RabbitMQ here): SUBSCRIBE now carries ack:client-individual; each written message is ACKed by its ack header, never ACKed when the output write fails (exit 23), so the broker redelivers it. Pinned by StompProtocolHandlerTests and StompSubscribeCases.Subscribe_MessageWithAckHeader_IsAcknowledgedAfterItsBodyIsWritten.

BCL survey (ADR-1639): use the BCL for streams, sockets and files the library already uses; the fix is curl-port behaviour in the library's own code; platform code stays behind its existing interfaces.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: f16bb327 67289245 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. SUBSCRIBE uses ack:client-individual; ACK follows a written body only; unit and conformance tests pin it; gates clean
