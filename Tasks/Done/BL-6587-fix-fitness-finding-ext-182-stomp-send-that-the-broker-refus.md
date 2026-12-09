---
id: BL-6587
title: Fix fitness finding EXT-182: stomp:// SEND that the broker refuses exits 0 and the message is lost
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompClientFlow.cs, Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitTests/FitnessExt182Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6587 — Fix fitness finding EXT-182: stomp:// SEND that the broker refuses exits 0 and the message is lost

## Goal

EXT-182 from the outside fitness review of 2026-12-08T2149 no longer reproduces: stomp:// SEND that the broker refuses exits 0 and the message is lost. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `EXT-182`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The review lists this as a release blocker for Part B (security or silent data loss).

The finding, verbatim:

- **Severity:** Medium (silent data loss, exit 0) · **Confidence:** Confirmed (3 runs) · **Area:** stomp/stomps
- **Setup:** the RabbitMQ broker and `lim` policy of EXT-181 with the `rabbitmq_stomp` plugin enabled (port 61613); queue `lim` already holds one message.
- **Repro:** `curl -sS -m 10 -u rev:revpw "stomp://127.0.0.1:61613/amq/queue/lim" -d s1 -w "[%{exitcode}]\n"`, three times, then `rabbitmqctl list_queues name messages`.
- **Expected:** `--extended-help` says `-d` SENDs the data. STOMP 1.2 lets a client add a `receipt` header to SEND; RabbitMQ sends the RECEIPT only once the broker has confirmed the message and sends ERROR when it refuses it. The port already turns a server ERROR into a failure (exit 8 for an unknown destination), so a refused SEND should fail the same way.
- **Actual (.NET Windows):** every run prints `[0]`; the queue still holds 1 message. The client asks for a receipt only on DISCONNECT, not on SEND.
- **Likely location:** `Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompClientFlow.cs` (lines 8–39). ADR-1059.
- **Acceptance check:** the repro exits non-zero (for example 55 or 8) with the broker's reason; a SEND to a queue with room still exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro exits non-zero (for example 55 or 8) with the broker's reason; a SEND to a queue with room still exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitTests/FitnessExt182Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: SEND carried no receipt, so the only RECEIPT awaited was DISCONNECT's, which a broker gives even when it refused the message. Fix: SEND carries receipt:send and the flow waits for RECEIPT receipt-id:send (ERROR gives exit 8 with the broker reason, EOF exit 56) before DISCONNECT (ADR-1561). Tests: FitnessExt182Tests plus updated STOMP unit and conformance scripts (52 conformance Stomp tests, 85 unit tests green). Not verified: against a real RabbitMQ.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 1ecaa9c8 11c7396d 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. SEND now asks for receipt:send; ERROR gives exit 8 (ADR-1561)
