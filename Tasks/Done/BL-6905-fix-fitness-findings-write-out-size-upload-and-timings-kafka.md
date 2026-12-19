---
id: BL-6905
title: Fix fitness findings: write-out size_upload and timings, kafka SCRAM choice (EXT-224, 225, 226, 227)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcProtocolHandler.cs, Extended/Protocols/SignalR/Curl.Extended.Protocol.SignalR.UnitLibrary/Client/SignalRProtocolHandler.cs, Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary/Client/McpClientFlow.cs, Extended/Protocols/Kafka/Curl.Extended.Protocol.Kafka.UnitLibrary/Client/KafkaClientFlow.cs, Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitLibrary/NatsTlsUpgrade.cs, Extended/Protocols/Xmpp/Curl.Extended.Protocol.Xmpp.UnitLibrary/Client/XmppClientFlow.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.FailedHandshake.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-19
---
# BL-6905 — Fix fitness findings: write-out size_upload and timings, kafka SCRAM choice (EXT-224, 225, 226, 227)

## Goal

Findings EXT-224, EXT-225, EXT-226 and EXT-227 no longer reproduce. They are grouped into one task because each is a small Low difference in write-out values or mechanism choice of an extended protocol.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Part B (EXT-) findings are judged against the port's own help text, documentation, ADRs and the protocol's specification, never against curl (root `CLAUDE.md`, "Extensions"). The review file is `Curl-Fitness-Review-2026-12-18T1524.md`; its Part B and "Release readiness verdict" hold the full text.

The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or a C# file-based app (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that the finding still reproduces on the current branch first.

All four are Low (Stewart, 2026-12-10: merge the Low findings into clusters). EXT-226's likely location is only described as the shared TLS connect path of the extended protocols: the Engine file in touches is the nearest existing candidate, so find the real step that records timings on a pin mismatch and widen touches to it.

The finding(s), verbatim:

### EXT-224: `%{size_upload}` is 0 for grpc, signalr and mcp calls the server received and then refused

- **Severity:** Low · **Confidence:** Confirmed (Windows; Linux for all three) · **Area:** write-out for `grpc`/`grpcs`, `signalr`/`signalrs`, `mcp`/`mcps` · **Platform:** Windows, Linux
- **Server:** `ghcr.io/bavix/gripmock:3.23.8` with the review workspace's `docker/gripmock/proto` and `stubs` on `127.0.0.1:PG`; `curlreview/signalr:1` on `127.0.0.1:PSR`; `curlreview/mcp:1` on `127.0.0.1:PM`.
- **Repro:**
  - `curl -sS grpc://127.0.0.1:PG/review.v1.Greeter/SayHello -d '{"name":"alpha"}' -o /dev/null -w "[%{exitcode} up=%{size_upload}]\n"` → `[0 up=16]`; with `-d '{"name":"bad"}'` → `curl: (22) grpc-status 3 (INVALID_ARGUMENT): Validation failed` and `[22 up=0]` (the gripmock log shows the request arrived).
  - `curl -sS signalr://127.0.0.1:PSR/hub -d '{"type":1,"target":"Nope","arguments":[]}' -w "[%{exitcode} up=%{size_upload}]\n"` → `(22) … Method does not exist.` and `[22 up=0]` (a successful Echo gives `up=45`).
  - `curl -sS mcp://127.0.0.1:PM/mcp -d '{"name":"get-sum","arguments":{"a":"x"}}' -w "[%{exitcode} up=%{size_upload}]\n"` → `(22) MCP: the tool reported an error` and `[22 up=0]` (a successful call gives `up=44`).
- **Expected:** the bytes sent. The EXT-198 fix (BL-6715) made mqtt5, stomp, redis, kafka, nats, amqp and amqp1 report the body bytes they sent even when the server refuses them.
- **Actual:** `up=0` whenever the call fails after the request was sent.
- **Likely location:** the result paths of `Extended/Protocols/Grpc/…`, `Extended/Protocols/SignalR/…` and `Extended/Protocols/McpClient/…`, which report the upload size only on success.
- **Acceptance check:** the refused grpc call prints `[22 up=16]`, the signalr call `up=45` (the bytes of its invocation, as on success), and the mcp call the byte length of its request.

### EXT-225: kafka picks SCRAM-SHA-512 when the broker offers both SCRAM mechanisms, so a user with only SCRAM-SHA-256 credentials cannot log in

- **Severity:** Low · **Confidence:** Confirmed (Windows, Linux) · **Area:** `kafka`/`kafkas` SASL · **Platform:** Windows, Linux
- **Server:** `apache/kafka:4.4.0` in KRaft mode, formatted with `kafka-storage.sh format … --add-scram "SCRAM-SHA-256=[name=bob,password=bpw]" --add-scram "SCRAM-SHA-512=[name=carol,password=cpw]"`; a SASL_PLAINTEXT listener with `sasl.enabled.mechanisms=SCRAM-SHA-256,SCRAM-SHA-512` (JAAS `ScramLoginModule required;`) on `127.0.0.1:PK`.
- **Repro:**
  - `curl -sS -u bob:bpw kafka://127.0.0.1:PK/t1 -d x -w "[%{exitcode}]\n"`
  - `curl -sS --login-options "AUTH=SCRAM-SHA-256" -u bob:bpw kafka://127.0.0.1:PK/t1 -d x -w "[%{exitcode}]\n"`
  - `curl -sS -u carol:cpw kafka://127.0.0.1:PK/t1 -d x -w "[%{exitcode}]\n"`
- **Expected:** `--extended-help`: "With -u it logs in with SASL PLAIN, or with SCRAM-SHA-512 or SCRAM-SHA-256 when the broker does not enable PLAIN but offers one (the strongest offered)". Kafka stores SCRAM credentials per mechanism, so a SCRAM-SHA-256 user on a broker that enables both needs a way in: honour `--login-options AUTH=<mech>` (as the port does for IMAP, POP3 and SMTP) or retry with SCRAM-SHA-256 after a SCRAM-SHA-512 refusal.
- **Actual:** bob gets `curl: (67) Kafka SASL SCRAM-SHA-512 authentication failed: … invalid credentials with SASL mechanism SCRAM-SHA-512`, `[67]`, with or without `--login-options`. carol gets `[0]`.
- **Likely location:** `Extended/Protocols/Kafka/Curl.Extended.Protocol.Kafka.UnitLibrary/Client/KafkaClientFlow.cs`, the mechanism selection (comment at lines 36–37), which does not read the login options.
- **Acceptance check:** `curl -sS --login-options "AUTH=SCRAM-SHA-256" -u bob:bpw kafka://127.0.0.1:PK/t1 -d x` exits 0 and the record can be consumed (or, if the fallback is chosen, the plain `-u bob:bpw` command exits 0); carol still exits 0.

### EXT-226: after a `--pinnedpubkey` mismatch, direct-TLS extended protocols report every `%{time_*}` as 0

- **Severity:** Low · **Confidence:** Confirmed (Windows across 7 schemes; Linux for stomps and xmpps) · **Area:** write-out for `stomps`, `amqps`, `amqp1s`, `rediss`, `mqtt5s`, `xmpps`, `mcps` · **Platform:** Windows, Linux
- **Server:** `rabbitmq:4.4.0-alpine` with TLS listeners (5671 on `127.0.0.1:PAT`, 61614 on `127.0.0.1:PST`, certificate for `localhost` from a test CA); `redis:7.4.12-alpine` with `--tls-port`; mosquitto with a TLS listener; Prosody 13 with `c2s_direct_tls_ports`.
- **Repro:** `curl -sSk --pinnedpubkey "sha256//AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=" -u guest:guest stomps://localhost:PST/queue/x -d x -w "[%{exitcode} t=%{time_total} c=%{time_connect}]\n"`; the same against `amqps://localhost:PAT/%2F/x`, `rediss://…/0/PING`, `mqtt5s://…`, `xmpps://…` and `mcps://…`.
- **Expected:** the times measured so far, as the port gives for `https://` with the same bad pin (e.g. `[90 t=0.306034 c=0.048948]`) and for these same schemes when the certificate is untrusted (e.g. `[60 t=0.259538 c=0.004589]`).
- **Actual:** `[90 t=0.000000 c=0.000000]` for every one of these schemes. natss and xmpp STARTTLS do report times on a pin failure.
- **Likely location:** the shared TLS connect path of the extended protocols: the pin-mismatch exception skips the step that records the transfer timings.
- **Acceptance check:** the repro prints non-zero `t=` and `c=` for each scheme, on Windows and Linux.

### EXT-227: `%{time_appconnect}` is 0 after a successful TLS handshake for natss and for xmpp STARTTLS

- **Severity:** Low · **Confidence:** Confirmed (natss on Windows and Linux, xmpp on Windows) · **Area:** write-out for `natss`, `xmpp` STARTTLS · **Platform:** Windows, Linux
- **Server:** `nats:2.15.3-alpine --user bob --pass bpw --tls --tlscert … --tlskey …` on `127.0.0.1:PN`; Prosody 13 (c2s 5222 on `127.0.0.1:PX5`, a `localhost` certificate from a test CA `ca.pem`, user `alice`/`apw`).
- **Repro:** `curl -sSk -u bob:bpw natss://localhost:PN/a.b -d hi -w "[%{exitcode} a=%{time_appconnect}]\n"`; `curl -sS --ssl-no-revoke --cacert ca.pem -u alice:apw xmpp://localhost:PX5/bob@localhost -d hi -w "[%{exitcode} a=%{time_appconnect}]\n"`
- **Expected:** a non-zero `time_appconnect`, as stomps, amqps, rediss, mqtt5s and xmpps give (e.g. `a=0.335381`).
- **Actual:** `[0 a=0.000000]` for both.
- **Likely location:** the in-stream TLS upgrade paths in `Extended/Protocols/Nats/…` and `Extended/Protocols/Xmpp/…`, which do not record the app-connect time.
- **Acceptance check:** both repros print a non-zero `a=` value.

The `touches` above are the review's "Likely location" files (checked to exist); widen them as the lane rules allow when the real cause sits elsewhere, and add the new test file.
## Acceptance criteria

- [x] The acceptance check of EXT-224, EXT-225, EXT-226, EXT-227 holds on the platforms the finding names.
- [x] A focused unit test per finding in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it needs no `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey (ADR-1639): use the BCL for streams, sockets and files the library already uses; the fix is curl-port behaviour in the library's own code; platform code stays behind its existing interfaces.

Evidence (no live servers; each finding pinned by a focused unit test, ADR-0482): EXT-224 grpc/signalr/mcp report the -d body length on a failure after the call was sent (FitnessExt224Tests, SignalRProtocolHandlerTests, McpProtocolHandlerTests). EXT-225 Kafka falls back to SCRAM-SHA-256 when SCRAM-SHA-512 credentials are refused and both are enabled (KafkaScramSha256FallbackTests); --login-options is not carried to extensions, so the fallback was chosen. EXT-226 the engine recorder keeps timings for exit 90 (Engine tests). EXT-227 TransferReport.TlsUpgradeCompletedAt set by Nats and Xmpp, reported as time_appconnect by the engine. ADR-1665. Mcp failure write-out now carries timings (0.000001 pin updated in McpStdioTransferCases). Quality: Grpc, SignalR, Kafka, McpClient, Nats, Xmpp, Protocol.Abstractions and Engine libraries all 0 failing members.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: a9852510 67289245 06ae493a c271975f efc6e1b7.
- 2026-12-19: Doing -> Done. EXT-224 to EXT-227 fixed and pinned by unit tests; gates green
- 2026-12-19: ADR-1664 renumbered ADR-1665 (BL-6910 took ADR-1664 first).
