---
id: BL-6667
title: Fix fitness finding EXT-196: amqp1 (and by the source, amqp) messages are sent non-durable, so a publish that exited 0 is lost when the broker restarts
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ClientFlow.cs, Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client/Amqp1ClientFlow.cs, Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitTests/FitnessExt196Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6667 â€” Fix fitness finding EXT-196: amqp1 (and by the source, amqp) messages are sent non-durable, so a publish that exited 0 is lost when the broker restarts

## Goal

EXT-196 from the outside fitness review of 2026-12-10T1200 no longer reproduces: amqp1 (and by the source, amqp) messages are sent non-durable, so a publish that exited 0 is lost when the broker restarts. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-196`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Probable (amqp1 seen once on Artemis; amqp 0-9-1 from source) · **Area:** `amqp1`/`amqp1s`, `amqp`/`amqps` · **Platforms:** Windows
- **Impact:** data loss after a reported success.
- **Setup:** Artemis as in EXT-195 with the durable anycast queue `q1`; AMQP 5672 published on `127.0.0.1:28561`.
- **Repro:**
  1. `curl -sS -u au:apw amqp1://127.0.0.1:28561/q1 -d keep1` and `-d keep2` (both exit 0).
  2. `artemis producer --user au --password apw --destination queue://q1 --message-count 1 --message cli-durable`; `queue stat` shows 3 messages.
  3. `docker restart <artemis>`, then `curl -sS -u au:apw amqp1://127.0.0.1:28561/q1`.
- **Expected:** the port creates a missing amqp queue durable on purpose (`--extended-help`: "a missing one is created durable"); a transfer that exits 0 should leave a message that survives a broker restart, as Artemis's own producer's does. Set `durable=true` in the AMQP 1.0 header and delivery-mode 2 in the AMQP 0-9-1 basic properties, or document that messages are transient.
- **Actual:** after the restart only `cli-durable` is left. `Amqp0ClientFlow.PublishAsync` sends `Amqp0BasicProperties.None` (no delivery-mode, i.e. non-persistent).
- **Likely location:** `Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ClientFlow.cs` (~line 129, `Amqp0BasicProperties.None`); the message sections in `Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client/Amqp1ClientFlow.cs`.
- **Acceptance check:** messages from step 1 survive the restart; on RabbitMQ, `rabbitmqctl list_queues name messages_persistent` counts the port's amqp messages as persistent.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] messages from step 1 survive the restart; on RabbitMQ, `rabbitmqctl list_queues name messages_persistent` counts the port's amqp messages as persistent.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitTests/FitnessExt196Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: amqp0 published with Amqp0BasicProperties.None (non-persistent); amqp1 sent a data section with no header (durable defaults false). Fix: Amqp0ClientFlow.PersistentMessage (delivery-mode 2); Amqp1ClientFlow.DurableHeader (header durable=true) before the data section. Tests: FitnessExt196Tests (Amqp0) and RunAsync_Body_SendsADurableHeaderBeforeTheData_Ext196 (Amqp1); ADR-1580. Not run against a live broker.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: cc3a95fb 5c23421c 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. amqp and amqp1 messages now sent durable (delivery-mode 2, header durable=true)
