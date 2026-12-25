---
id: BL-7028
title: Re-fix fitness finding EXT-217: amqp and amqp1 ack a message whose body never reached stdout, when the body is under 4096 bytes
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/StandardOutputFailureDeferringStream.cs, Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ClientFlow.cs, Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client/Amqp1ClientFlow.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7028 — Re-fix fitness finding EXT-217: amqp and amqp1 ack a message whose body never reached stdout, when the body is under 4096 bytes

## Goal

Finding EXT-217 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. For a finding marked PARTLY FIXED or NOT FIXED, read the Notes of the earlier task that names the same ID (under `Tasks/Done/`) first.

The finding, verbatim:

### EXT-217 (PARTLY FIXED): amqp and amqp1 ack a message whose body never reached stdout, when the body is under 4096 bytes (remainder of EXT-217)

- **Severity / confidence:** Medium (data loss; one message per failed receive, and exit 23 is reported), Confirmed.
- **Area / platform:** amqp, amqp1. Windows and Linux, 2x each.
- **Set-up:** RabbitMQ 4 on 127.0.0.1:P, `guest:guest`, durable queue `q` with 4 short messages. The same happens over amqp1 on ActiveMQ Artemis.
- **Repro:**
  - `curl -sS -u guest:guest amqp://127.0.0.1:P/%2F/q | true`
  - `curl -sS -u guest:guest amqp1://127.0.0.1:P/%2Fqueues%2Fq | true`
  - On Linux, also with `> /dev/full`.
  - Count with `rabbitmqctl list_queues name messages`.
- **Expected:** a message that could not be written is not acknowledged. The port already does this for `-o /dev/full` and for a 5000-byte body on stdout: exit 23, message kept.
- **Actual:** `curl: Failed writing body`, exit 23, and the queue goes from 4 to 3. On Artemis the next receives return messages 2 and 3, then nothing.
- **Cause:** `Hosts/Curl/Curl.Console/StandardOutputFailureDeferringStream.cs` swallows a stdout write failure until 4096 bytes have been offered, and its flush never throws. The write and flush in `WriteOutputAsync` (`Amqp0ClientFlow`, `Amqp1ClientFlow`) therefore succeed, and the ack follows.
- **Acceptance check:** with 4 short messages queued, each command above exits 23 and the queue still holds 4, for amqp and amqp1, on Windows (`| true`) and Linux (`| true` and `> /dev/full`).

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-217's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause confirmed: `Amqp0ClientFlow` and `Amqp1ClientFlow` made an ordinary flush, which `StandardOutputFailureDeferringStream` swallows below 4096 bytes. Both now call `OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync` (ADR-1688, the mechanism stomp uses), so no new ADR. Commit: `fix(amqp): BL-7028`.
- The first criterion is not ticked: no RabbitMQ or Artemis was run. The unit tests stand in an output that loses bytes without failing a write, and assert reject-with-requeue (amqp) and released (amqp1).

- 2026-12-22 (session lane 6): run end to end with the built `curl.exe` (Windows) against a stand-in broker written for this check (a C# file-based app in the session's temporary folder, not committed), not RabbitMQ or Artemis. It queues one 12-byte message and records what the client sends. For a failing standard output the runner closed the only read end of curl's stdout pipe before the broker answered anything (the same broken pipe `| true` makes, without its race); the body is far under 4096 bytes. Command: `dotnet run broker.cs -- <out>/curl.exe` (curl built with `dotnet build Hosts/Curl/Curl.Console -o <out>`), which ran `curl -q -sS -u guest:guest --max-time 20 amqp://127.0.0.1:P/%2F/q` and `amqp1://127.0.0.1:P/%2Fqueues%2Fq`. Output:

      amqp stdout=FAILS: exit=23 stderr=[curl: (23) Failure writing output to destination, passed 12 returned 0]
        broker saw: basic.get, basic.reject requeue=1 (message kept)
      amqp stdout=ok: exit=0 stdout=[message one]
        broker saw: basic.get, basic.ack (message removed), channel.close
      amqp1 stdout=FAILS: exit=23 stderr=[curl: (23) Failure writing output to destination, passed 12 returned 0]
        broker saw: flow (credit), disposition released (message kept)
      amqp1 stdout=ok: exit=0 stdout=[message one]
        broker saw: flow (credit), disposition accepted (message removed), detach

  The behaviour holds on Windows. The first criterion stays unticked: Linux (`| true`, `> /dev/full`) was not run, and no real broker's queue count was read.

- 2026-12-22 (session lane 6): first criterion ticked. Both commands were run through bash with a real `| true` on Windows (Git Bash) and Linux (WSL Ubuntu, linux-x64 self-contained, no native AOT), and with `> /dev/full` on Linux, against loopback stand-in brokers (C#, not committed), not RabbitMQ or Artemis. Each stand-in queued 4 messages: every failing-output run exited 23 and left 4 (amqp `basic.reject requeue=1`, amqp1 `released`); a run with a working stdout exited 0 and left 3. No real broker's queue count was read.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 28806524 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
