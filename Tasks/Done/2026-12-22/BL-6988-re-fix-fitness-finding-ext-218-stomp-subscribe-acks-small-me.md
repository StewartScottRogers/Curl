---
id: BL-6988
title: Re-fix fitness finding EXT-218: stomp subscribe acks small messages it could not write to stdout
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompClientFlow.cs, Hosts/Curl/Curl.Console/StandardOutputFailureDeferringStream.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6988 — Re-fix fitness finding EXT-218: stomp subscribe acks small messages it could not write to stdout

## Goal

Finding EXT-218 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. For a finding marked PARTLY FIXED or NOT FIXED, read the Notes of the earlier task that names the same ID (under `Tasks/Done/`) first.

The finding, verbatim:

### EXT-218 (PARTLY FIXED): stomp subscribe acks small messages it could not write to stdout (remainder of EXT-218)

- **Severity / confidence:** High (data loss), Confirmed.
- **Area / platform:** stomp, stomps. Windows and Linux.
- **Set-up:** RabbitMQ with the STOMP plug-in on 127.0.0.1:P.
- **Repro:**
  1. Publish 3 times: `curl -sS -u guest:guest stomp://127.0.0.1:P/queue/q -d hello`
  2. Linux: `curl -sS -m 5 -u guest:guest stomp://127.0.0.1:P/queue/q > /dev/full`. Either platform: `curl -sS -m 5 -u guest:guest stomp://127.0.0.1:P/queue/q | true`
  3. Count the queue.
  4. Repeat with 1000 messages of 10 bytes.
- **Expected:** a MESSAGE is acked only once its body is written. `-o nodir/x` behaves this way: exit 23, every message kept.
- **Actual:**
  - 3 messages: the queue is empty, the exit is 28 (from `-m`), and no write error is shown.
  - 1000 messages of 10 bytes, reader dead: 811 left (Windows), 859 left (Linux). With `/dev/full`: 881 left.
  - `-o /dev/full` with 10-byte messages also lost about 119.
  - 1000-byte messages to `/dev/full` were all kept. With a dead pipe reader, Linux kept all of them. Windows lost only what the pipe had already buffered.
- **Cause:** `StompClientFlow.WriteOutputAsync` does not flush before `AcknowledgeAsync`. For stdout, a flush alone would not help, because `StandardOutputFailureDeferringStream.cs` hides failures for the first 4096 bytes.
- **Acceptance check:** the 3-message run exits 23 with 3 messages left. The 1000-message run to `/dev/full` exits 23 with 1000 left, for stdout and for `-o /dev/full`.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-218's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Quality: `Measure-CodeQuality.ps1 -Library Curl.Console,Curl.Extended.Protocol.Stomp.UnitLibrary` exit 0. `Curl.Protocol.Abstractions` was not measured by name (it is the whole solution); CI measures it.

Cause: stomp acknowledged after a write alone. Standard output hides a failed write until curl's 4096-byte buffer fills, and an `-o` file ignores the flush after each write until close.

Fix (ADR-1688): `OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(output, token)` in `Curl.Protocol.Abstractions`; `StompClientFlow.WriteOutputAsync` calls it before the `ACK`; `StandardOutputFailureDeferringStream` and `DeferredOutputFileStream` throw from it once a byte was lost. Other flushes are unchanged. BL-7028: in `Amqp0ClientFlow` and `Amqp1ClientFlow` `WriteOutputAsync`, replace the `FlushAsync` with this call; no host change should be needed.

Measured 2026-12-22 with `rabbitmq:4.4.0-alpine` STOMP, this build: Windows `>&-` and `| true` with 3 messages exit 23, 3 kept; `-o nodir/x` exit 23, 3 kept; a good `-o` file takes all 3. Linux (`curl.dll` in `mcr.microsoft.com/dotnet/sdk:10.0`): `> /dev/full` and `| true` with 3 exit 23, 3 kept; 1000 ten-byte messages to `> /dev/full` and `-o /dev/full` exit 23, 1000 kept. Bytes a pipe took before its reader exited count as delivered.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 06c7fe40 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. stomp acknowledges a message only once its body reached the output (ef07eaf2d6, ADR-1688). CI run 51021377968 (ef07eaf2d6) passed build, tests (Windows, Linux, macOS) and quality.
