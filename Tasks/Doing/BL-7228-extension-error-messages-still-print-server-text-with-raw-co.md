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
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins the behaviour.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5701b5fc 02a5ce78 c271975f efc6e1b7.
