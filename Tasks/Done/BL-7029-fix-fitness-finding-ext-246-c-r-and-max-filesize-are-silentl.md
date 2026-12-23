---
id: BL-7029
title: Fix fitness finding EXT-246: `-C`, `-r` and `--max-filesize` are silently ignored by many extended protocols
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/UnsentRequestOptionRefusal.cs, Extended/Protocols/Redis/Curl.Extended.Protocol.Redis.UnitLibrary/Client/RedisProtocolHandler.cs, Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ProtocolHandler.cs, Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client/Amqp1ProtocolHandler.cs, Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompProtocolHandler.cs, Extended/Protocols/Kafka/Curl.Extended.Protocol.Kafka.UnitLibrary/Client/KafkaProtocolHandler.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Client/CoapProtocolHandler.cs, Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitLibrary/Client/DnsQueryProtocolHandler.cs, Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitLibrary/NatsProtocolHandler.cs, Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperProtocolHandler.cs, Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcProtocolHandler.cs, Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary/Client/McpProtocolHandler.cs, Extended/Protocols/SignalR/Curl.Extended.Protocol.SignalR.UnitLibrary/Client/SignalRProtocolHandler.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7029 — Fix fitness finding EXT-246: `-C`, `-r` and `--max-filesize` are silently ignored by many extended protocols

## Goal

Finding EXT-246 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-246: `-C`, `-r` and `--max-filesize` are silently ignored by many extended protocols

- **Severity / confidence:** Medium (exit 0 with a corrupted file), Confirmed.
- **Area / platform:** redis, amqp, amqp1, stomp, kafka, coap, dns, nats and the plugin protocol. grpc, mcp and signalr ignore `-r` and `--max-filesize`. Windows and Linux.
- **Set-up:** Redis on P, with key `k` = `0123456789`.
- **Repro:**
  - `printf ABCDE > f; curl -sS -C - -o f redis://127.0.0.1:P/0/GET/k`
  - `curl -sS -r 2-4 redis://127.0.0.1:P/0/GET/k`
  - `curl -sS --max-filesize 4 redis://127.0.0.1:P/0/GET/k`
- **Expected:** honoured, or refused. smb honours all three (exit 63 for `--max-filesize`). oci, az and abfs refuse `-r` and `-C` with exit 4.
- **Actual:** all exit 0. `f` becomes `ABCDE0123456789`, `-r` returns the whole value, and `--max-filesize 4` returns all 10 bytes.
- **Likely source:** each protocol handler; there is no shared check of the resume offset, range and size limit.
- **Acceptance check:** the first two commands either give the right bytes or exit 4 with `f` unchanged. The third exits 63.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-246's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (session lane 6): commit da720e4e9c (green in CI run 51259872135) covers every protocol group the finding names: redis, amqp, amqp1, stomp, kafka, coap, dns, nats, curl-proto helpers, grpc, mcp and signalr. They run through `WholeResultTransfer` (ADR-1765): `-r` and `-C` are exit 4, `--max-filesize` exit 63. No protocol group remains. Each has a unit test of `-C` and `--max-filesize`; `-r` is pinned in `WholeResultTransferTests`. Gates: 0 failing members in the twelve libraries; `WholeResultTransfer` 100% lines and branches.
- 2026-12-22: first criterion ticked. The three redis commands were run with the built program on Windows and on Linux (WSL Ubuntu, linux-x64 self-contained, no native AOT) against a loopback stand-in (C#, not committed), not a real Redis: `-C -` and `-r 2-4` exit 4 with `f` unchanged, `--max-filesize 4` exit 63 with nothing written; a plain GET printed the value. Only the solution-wide build and test box is left, for the coordinator.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 82974ed3 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51259872135 passed on Windows, Linux and quality; macOS tests are skipped
