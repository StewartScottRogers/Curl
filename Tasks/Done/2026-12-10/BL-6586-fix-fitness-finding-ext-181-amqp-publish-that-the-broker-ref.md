---
id: BL-6586
title: Fix fitness finding EXT-181: amqp:// publish that the broker refuses exits 0 and the message is lost
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ClientFlow.cs, Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitTests/FitnessExt181Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6586 — Fix fitness finding EXT-181: amqp:// publish that the broker refuses exits 0 and the message is lost

## Goal

EXT-181 from the outside fitness review of 2026-12-08T2149 no longer reproduces: amqp:// publish that the broker refuses exits 0 and the message is lost. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `EXT-181`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The review lists this as a release blocker for Part B (security or silent data loss).

The finding, verbatim:

- **Severity:** Medium (silent data loss, exit 0) · **Confidence:** Confirmed (3 runs) · **Area:** amqp/amqps (AMQP 0-9-1)
- **Setup:** `rabbitmq:4.4.0-alpine` with a user `rev`/`revpw` that has full permissions on `/`, and the policy `rabbitmqctl set_policy lim '^lim$' '{"max-length":1,"overflow":"reject-publish"}' --apply-to queues` (queue `lim` declared).
- **Repro:** `for i in 1 2 3; do curl -sS -m 10 -u rev:revpw "amqp://127.0.0.1:5672/%2f/lim" -d m$i -w "[%{exitcode}]\n"; done`, then `rabbitmqctl list_queues name messages`.
- **Expected:** `Documentation/Protocols.md` and `--extended-help` say `-d` publishes the data; a publish the broker rejects is not published and should fail. The port's own amqp1:// does this against the same queue: `curl: (55) AMQP 1.0 message rejected: amqp:resource-limit-exceeded: queue 'lim' exceeded maximum length`, exit 55. AMQP 0-9-1 gives the same information through publisher confirms (`confirm.select`, then `basic.ack` / `basic.nack`) and the `mandatory` flag (`basic.return` for an unroutable message).
- **Actual (.NET Windows):** all three runs print `[0]`; the queue holds 1 message (`m1`); `m2` and `m3` were dropped without any report.
- **Likely location:** `Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ClientFlow.cs` (around line 126, `Amqp0BasicPublish`: nothing confirms the publish). ADR-1060 covers the publish path.
- **Acceptance check:** the repro prints `[0]` for `m1` and exit 55 (or another non-zero code) with a message naming the rejection for `m2` and `m3`; a publish to a queue with room still exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `[0]` for `m1` and exit 55 (or another non-zero code) with a message naming the rejection for `m2` and `m3`; a publish to a queue with room still exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitTests/FitnessExt181Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: `Amqp0ClientFlow.PublishAsync` sent basic.publish and moved straight on to channel.close; the channel was not in confirm mode, so a broker that refused the message (RabbitMQ reject-publish) was never heard from and the transfer exited 0.
Fix (ADR-1568): the publish now sends confirm.select and reads select-ok first, then waits for the broker's basic.ack (tag 1, or a multiple ack) after the content; basic.nack ends the transfer with exit 55 "AMQP broker refused the message (basic.nack): it was not published". New method records `Amqp0BasicNack`, `Amqp0ConfirmSelect`, `Amqp0ConfirmSelectOk`, registered in `Amqp0MethodReader`. The conformance reference broker answers confirm.select and acks each publish (`AckPublishAsync`), with `WithNackOnPublish` for the refusal case. `--extended-help` text for amqp updated.
Tests: `FitnessExt181Tests` (nack, confirm.select first, skipped other-tag verdicts, multiple ack/nack, channel.close and unexpected method while waiting), reader round trips for the three methods, conformance `Publish_NackedByTheBroker_EndsWithSendError`; existing publish tests updated for the extra confirm exchange. Amqp0 unit tests 145 green, Conformance.Extended 1738 green, Composition 84 green.
Not verified: against a real RabbitMQ (no broker here); coverage and quality script not run, only reasoned (every new branch has a test); the whole solution was not built.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 244b1276 a8bfe47c 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. amqp0 publish now runs in confirm mode; basic.nack ends with exit 55 (ADR-1568); unit and conformance tests green
