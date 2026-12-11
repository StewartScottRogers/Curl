---
id: BL-6701
title: Fix fitness finding EXT-203: stomp sends messages non-persistent, so a SEND that exited 0 is lost when the broker restarts
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompClientFlow.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6701 â€” Fix fitness finding EXT-203: stomp sends messages non-persistent, so a SEND that exited 0 is lost when the broker restarts

## Goal

EXT-203 from the outside fitness review of 2026-12-10T2143 no longer reproduces: stomp sends messages non-persistent, so a SEND that exited 0 is lost when the broker restarts. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (2 restarts; RabbitMQ and Artemis; Windows and Linux) · **Area:** `stomp`, `stomps`
- **Impact:** data loss after a reported success.
- **Setup:** `rabbitmq:4.4.0-alpine` with `enabled_plugins` = `[rabbitmq_stomp,rabbitmq_amqp1_0].`, STOMP 61613 published on `127.0.0.1:28613`, AMQP 5672 on `127.0.0.1:28672`. `apache/activemq-artemis:2.44.0-alpine` with `ARTEMIS_USER=au ARTEMIS_PASSWORD=apw ANONYMOUS_LOGIN=false`, STOMP on `127.0.0.1:28562`, and `artemis queue create --name sq --address sq --anycast --durable --auto-create-address --user au --password apw --silent`.
- **Repro:**
  1. `curl -sS -u guest:guest stomp://127.0.0.1:28613/queue/sp -d st1 -w "[%{exitcode}]\n"` → `[0]`
  2. `curl -sS -u au:apw stomp://127.0.0.1:28562/sq -d s1 -w "[%{exitcode}]\n"` → `[0]`
  3. For comparison: `curl -sS -u guest:guest "amqp://127.0.0.1:28672/%2F/dq" -d keep1`
  4. `rabbitmqctl list_queues name messages messages_persistent` → `sp … 0` persistent, `dq` all persistent; Artemis `queue stat` → `sq` has the message.
  5. `docker restart` both brokers and list again.
- **Expected:** the port made amqp (delivery-mode 2) and amqp1 (`durable=true`) durable "so a message the broker accepted survives its restart" (ADR-1580). stomp now waits for the broker's RECEIPT, so a SEND that exits 0 should be just as durable: send the STOMP header `persistent:true`, which RabbitMQ and Artemis honour.
- **Actual:** after the restart RabbitMQ shows `sp 0 0` and Artemis `sq` 0; the amqp/amqp1 messages in the same brokers survive. `-H "persistent: true"` does not help: only `host` is passed through. `StompClientFlow.SendFrame` builds only `destination`, `content-length`, `content-type` and `receipt`.
- **Likely location:** `Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompClientFlow.cs`, `SendFrame` (around line 58).
- **Acceptance check:** after the repro, `rabbitmqctl list_queues name messages_persistent` shows `sp 1`; after `docker restart`, `curl -u guest:guest "amqp://127.0.0.1:28672/%2F/sp"` prints `st1`; Artemis still shows `sq` with 1 message after a restart.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-10: Doing -> Done. SEND carries persistent:true (ADR-1612); unit and conformance tests green.
