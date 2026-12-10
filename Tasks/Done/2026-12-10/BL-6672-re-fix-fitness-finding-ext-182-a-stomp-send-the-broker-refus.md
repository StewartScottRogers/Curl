---
id: BL-6672
title: Re-fix fitness finding EXT-182: a stomp SEND the broker refuses without a receipt or ERROR hangs forever without -m, and never says why
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompClientFlow.cs, Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitTests/FitnessExt182Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6672 â€” Re-fix fitness finding EXT-182: a stomp SEND the broker refuses without a receipt or ERROR hangs forever without -m, and never says why

## Goal

EXT-182 from the outside fitness review of 2026-12-10T1200 still reproduces in part (PARTLY FIXED): an earlier task fixed the rest, and only what the finding's Status or Fixed part line leaves open is to be fixed: a stomp SEND the broker refuses without a receipt or ERROR hangs forever without -m, and never says why. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-182`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already partly worked by an earlier task: search `Tasks/Done` for `EXT-182` and read its Notes before starting; do not redo what it fixed.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** `stomp`, `stomps` · **Platforms:** Windows, Linux
- **Fixed part:** SEND now asks for a receipt (ADR-1565); a refused SEND is no longer reported as sent. A permission-refused SEND exits 8, a good SEND exits 0 (RabbitMQ and Artemis).
- **Setup:** `rabbitmq:4.4.0-alpine` with STOMP, a queue `lim` with policy `max-length 1`, `overflow reject-publish`, already holding one message. RabbitMQ sends neither RECEIPT nor ERROR for such a SEND (a raw client waited 15 s and got nothing).
- **Repro:** `curl -sS -u guest:guest stomp://127.0.0.1:<p>/amq/queue/lim -d s1 -m 10 -w "[%{exitcode}]\n"`, then the same without `-m`.
- **Expected:** a bounded failure that names the cause, for example a receipt timeout of its own (a few seconds, independent of `-m`) ending with a message such as `STOMP broker sent no receipt for the SEND: the message may not have been stored`, and a non-zero exit.
- **Actual:** with `-m 10`: `curl: (28) Operation timed out`, exit 28, with no word about the missing receipt. Without `-m`: never ends (stopped after 45 s). ADR-1565 accepts this stall.
- **Likely location:** `Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompClientFlow.cs` (receipt wait); ADR-1565.
- **Acceptance check:** the repro without `-m` ends within a bounded time with a non-zero exit and a message naming the missing receipt; a good SEND still exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro without `-m` ends within a bounded time with a non-zero exit and a message naming the missing receipt; a good SEND still exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitTests/FitnessExt182Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: ADR-1565 accepted a stall when the broker never answers a SEND. Fix: the SEND receipt wait has its own 5 s timeout on the injected TimeProvider (StompClientFlow.SendReceiptTimeout); expiry ends with exit 28 and 'STOMP broker sent no receipt for the SEND: the message may not have been stored' (ADR-1606; ADR-1565 and the --extended-help text updated). Test: FitnessExt182Tests.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: e99b1710 11c7396d 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. stomp SEND receipt wait bounded at 5 s, exit 28 naming the missing receipt (ADR-1606)
