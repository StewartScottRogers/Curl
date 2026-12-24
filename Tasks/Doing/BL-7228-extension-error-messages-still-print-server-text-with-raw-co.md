---
id: BL-7228
title: Extension error messages still print server text with raw control characters
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/AzureStorage, Extended/Protocols/S3, Extended/Protocols/GoogleCloudStorage, Extended/Protocols/Grpc, Extended/Protocols/SignalR, Extended/Protocols/Nats, Extended/Protocols/Amqp1, Extended/Protocols/Plugin, Extended/Protocols/WebTransport, Extended/Features/OAuth2]
requirement: none
created: 2026-12-23
completed:
---
# BL-7228 — Extension error messages still print server text with raw control characters

## Goal

Extension error messages still print server text with raw control characters no longer happens.

## Context

What remains of EXT-301 after BL-7167, which fixed `--graphql`, `--connect-rpc stream` and `mcp`. Read in the code only, not measured: the server's text reaches the error message in `AzureStorageClient.ErrorOf`, `S3Client.ErrorOf`, `GcsClient`, `GrpcProtocolHandler` (grpc-status message), `SignalRHubSession` and `SignalRNegotiator`, `NatsSession` (server error text), `Amqp1ClientMessages`, `HelperExchange` (Plugin), `WebTransportSession` (close reason). Check OAuth2's `error_description`, Socket.IO, XMPP, Redis, STOMP and MQTT5 too. Use `ServerTextEscaping.EscapeControlCharacters` (`Curl.Extension.Abstractions`). Listings that print server names one per line (object keys, blob names) are a related question: a newline in a name forges a line.

## Acceptance criteria

- [ ] No byte below 0x20 from the server appears inside an extension's error message.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins the behaviour.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in commits a48f8913b8 and, for the Plugin helper, 67466216de, using ServerTextEscaping.EscapeControlCharacters. Changed: AzureStorage, S3, GoogleCloudStorage, Grpc, SignalR, Nats, Amqp1, Plugin, WebTransport, OciRegistry, SocketIo, Redis, STOMP, MQTT5 and OAuth2 (more than the touches list). Not changed, by reading only: XMPP (conditions are element names), Amqp0 and Kafka (already escape), CoAP, DNS and SMB (no free server text). One test per changed library. Only Redis was reproduced end to end (no raw ESC). The first criterion stays unticked: it was not proved for every extension message. Listings are BL-7250.

Committed as "fix(extensions): BL-7228" (second round). Reading-only judgement was wrong for XMPP (SCRAM e=), AMQP 0 (mechanisms), Kafka (mechanisms, error message) and DNS (DoH response text): their exception constructors now call ServerTextEscaping, and the four new tests fail without that. CoAP and SMB tests pin that no server text reaches their messages. All six test projects and both extension consumers pass; the four changed libraries are inside the gates. Criterion 1 stays unticked: extensions under Extended/Features still put server text into messages (read in the code, not measured; see the follow-up task).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5701b5fc 02a5ce78 c271975f efc6e1b7.
