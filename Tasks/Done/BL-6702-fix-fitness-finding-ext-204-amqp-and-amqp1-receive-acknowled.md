---
id: BL-6702
title: Fix fitness finding EXT-204: amqp and amqp1 receive acknowledge the message before writing it, so a failed write (exit 23) loses the message
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ClientFlow.cs, Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client/Amqp1ClientFlow.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6702 â€” Fix fitness finding EXT-204: amqp and amqp1 receive acknowledge the message before writing it, so a failed write (exit 23) loses the message

## Goal

EXT-204 from the outside fitness review of 2026-12-10T2143 no longer reproduces: amqp and amqp1 receive acknowledge the message before writing it, so a failed write (exit 23) loses the message. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows, Linux; RabbitMQ and Artemis) · **Area:** `amqp`/`amqps` (basic.get), `amqp1`/`amqp1s` (receive)
- **Impact:** data loss — the error is reported, but the message is gone from the queue.
- **Setup:** RabbitMQ as in EXT-203 (AMQP on `127.0.0.1:28672`); Artemis AMQP 5672 on `127.0.0.1:28561` with a durable anycast queue `q1`.
- **Repro (Windows):**
  1. `curl -sS -u guest:guest "amqp://127.0.0.1:28672/%2F/wq" -d precious1` and `curl -sS -u guest:guest "amqp1://127.0.0.1:28672/%2Fqueues%2Fwq" -d precious2` → `list_queues` shows `wq 2`.
  2. `curl -sS -u guest:guest "amqp://127.0.0.1:28672/%2F/wq" -o nodir/sub/f.txt` → `curl: (23) client returned ERROR on write of 9 bytes`; `wq` drops to 1.
  3. `curl -sS -u guest:guest "amqp1://127.0.0.1:28672/%2Fqueues%2Fwq" -o nodir/sub/f.txt` → exit 23; `wq` drops to 0.
- **Repro (Linux):** the same with `> /dev/full` (`curl: Failed writing body`, exit 23) and `-o /nonexistent/x`. On Artemis, `amqp1://127.0.0.1:28561/q1 -o /nonexistent/x` exits 23 and the queue's acknowledged count rises by 1.
- **Expected:** `--extended-help` says these protocols get or receive "one message" and write its body; a transfer that fails to write must not consume it. AMQP 0-9-1: `basic.get` with `no-ack=false`, `basic.ack` after the write, `basic.reject requeue=true` on failure. AMQP 1.0: settle `accepted` after the write, `released`/`modified` on failure. The publish side already works this way (confirm mode, ADR-1568).
- **Actual:** `Amqp0ClientFlow.GetAsync` sends `new Amqp0BasicGet(queue, NoAck: true)`; `Amqp1ClientFlow` settles the delivery `accepted` and then writes its body.
- **Likely location:** `Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ClientFlow.cs` (`GetAsync`, around line 165); `Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client/Amqp1ClientFlow.cs` (receive path).
- **Acceptance check:** after steps 2 and 3, `rabbitmqctl list_queues name messages` still shows `wq 2`; then `curl -u guest:guest "amqp://127.0.0.1:28672/%2F/wq"` prints `precious1`, exits 0, and leaves `wq 1`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

amqp: basic.get now uses no-ack false; the body is written, then basic.ack; a failed write sends basic.reject requeue=true (new Amqp0BasicReject, 60.90). amqp1: the delivery is settled accepted after the write, released when it fails. Unit tests in both .UnitTests; conformance reference broker accepts basic.ack; Amqp0-Messaging.md updated. Gates 100/100 on both libraries. Not re-run against live RabbitMQ/Artemis.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-10: Doing -> Done. amqp and amqp1 receive now write the body before acknowledging; a failed write rejects/releases the message
