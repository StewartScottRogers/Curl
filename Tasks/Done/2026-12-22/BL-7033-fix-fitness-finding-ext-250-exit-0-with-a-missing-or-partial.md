---
id: BL-7033
title: Fix fitness finding EXT-250: Exit 0 with a missing or partial result when a peer ends the exchange early
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/SocketIo/Curl.Extended.Protocol.SocketIo.UnitLibrary/SocketIoSession.cs, Extended/Protocols/SignalR/Curl.Extended.Protocol.SignalR.UnitLibrary/Client/SignalRHubSession.cs, Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitLibrary/NatsSession.cs, Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client/Amqp1ClientFlow.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7033 — Fix fitness finding EXT-250: Exit 0 with a missing or partial result when a peer ends the exchange early

## Goal

Finding EXT-250 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-250: Exit 0 with a missing or partial result when a peer ends the exchange early

One symptom in four protocols, each with its own source location.
- **Severity / confidence:** Medium, Confirmed. Windows and Linux.
- **socketio** (`SocketIoSession.RunAsync`):
  - Set-up: a mock completes the handshake, sends `42["first",1]`, then either sends half a WebSocket frame or closes TCP. No Close frame, no Socket.IO disconnect.
  - Repro: `curl -sS socketio://127.0.0.1:P/`
  - Actual: `["first",1]`, exit 0. A `signalr://` connection cut the same way gives exit 8, `closed the connection without a WebSocket Close frame`.
- **signalr** (`SignalRHubSession.ReadUntilEndAsync`, `Ends`):
  - Set-up: a mock hub completes the handshake, reads the invocation, then sends `{"type":7}` or a WebSocket Close with code 1011, with no completion message.
  - Repro: `curl -sS signalr://127.0.0.1:P/hub -d '{"type":1,"target":"DeleteAll","arguments":[]}'`
  - Actual: no output, exit 0. A stream invocation (type 4) cut after one item also exits 0. Help: it "writes its result or each stream item". Here no result ever came.
- **nats** (`NatsSession`; only status 503 is recognised):
  - Set-up: a JetStream stream `S` with an empty durable pull consumer `D`.
  - Repro: `curl -sS "nats://127.0.0.1:P/%24JS.API.CONSUMER.MSG.NEXT.S.D?request" -d '{"batch":1,"no_wait":true}'`
  - Actual: empty output, exit 0, and nothing in `-v`. A script cannot tell this from an empty message. The same happens when a pull with `expires` runs out.
- **amqp1** (`Amqp1ClientFlow.ReceiveMessageAsync`, which never reads the transfer's `aborted` field):
  - Set-up: a mock sends a transfer with `more=true` and data `HALF`, then a transfer for the same delivery with `aborted=true`, then a complete message `WHOLE`.
  - Repro: `curl -sS amqp1://127.0.0.1:P/q`
  - Actual: writes `HALF`, sends an `accepted` disposition, then exits 8 (`transfer where detach was expected`). AMQP 1.0 says an aborted delivery must be discarded. The case with no following message was not run.
- **Expected:** a non-zero exit with a text naming the cause. For amqp1, `HALF` is never written.
- **Acceptance check:** socketio exits 8. signalr exits non-zero for both endings. The nats request exits non-zero naming the 404 or 408 status. amqp1 does not print `HALF`.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-250's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (session lane 6): all four reproduced as 9 new tests failing before the fix, then passing. Decisions in ADR-1749. Causes: `SocketIoSession` took an end of stream like a Close frame; `SignalRHubSession` did not require the call's Completion before a Close; `NatsSession` recognised only status 503; `Amqp1ClientFlow` never read `aborted`. Commit: `fix(extensions): BL-7033`. Gates: 0 failing members in all four libraries.
- The first criterion is not ticked: the finding's `curl` commands were not run end to end against mocks, and nothing was run on Linux. The behaviour is proved by the unit tests with scripted peers only.
- 2026-12-22 (session lane 6): first criterion ticked. The finding's curl commands were run with the built program on Windows (framework-dependent build) and on Linux (WSL Ubuntu, linux-x64 self-contained, no native AOT) against loopback stand-ins written in C# for this check (not committed), not real Socket.IO, SignalR, NATS or AMQP 1.0 servers. Both platforms: socketio cut between frames and mid-frame exit 8; signalr `{"type":7}` and Close 1011 with no completion exit 8, as did a stream cut after one item; nats pull answered 404 and 408 exit 56 naming the status; amqp1 aborted delivery exit 8 with no `HALF` on stdout.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 441ba27c be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
