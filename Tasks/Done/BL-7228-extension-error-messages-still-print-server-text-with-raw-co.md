---
id: BL-7228
title: Extension error messages still print server text with raw control characters
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/AzureStorage, Extended/Protocols/S3, Extended/Protocols/GoogleCloudStorage, Extended/Protocols/Grpc, Extended/Protocols/SignalR, Extended/Protocols/Nats, Extended/Protocols/Amqp1, Extended/Protocols/Plugin, Extended/Protocols/WebTransport, Extended/Features/OAuth2, Extended/Composition, Extended/Features/WebDavTools, Extended/Features/SshJump, Extended/Features/ObliviousHttp, Extended/Features/PrivacyPass, Extended/Features/WebSocketExtendedConnect, Extended/Features/Masque, Extended/Features/WebSocketRepl, Hosts/Curl/Curl.Console.UnitTests/CurlCompositionTests.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7228 — Extension error messages still print server text with raw control characters

## Goal

Extension error messages still print server text with raw control characters no longer happens.

## Context

What remains of EXT-301 after BL-7167, which fixed `--graphql`, `--connect-rpc stream` and `mcp`. Read in the code only, not measured: the server's text reaches the error message in `AzureStorageClient.ErrorOf`, `S3Client.ErrorOf`, `GcsClient`, `GrpcProtocolHandler` (grpc-status message), `SignalRHubSession` and `SignalRNegotiator`, `NatsSession` (server error text), `Amqp1ClientMessages`, `HelperExchange` (Plugin), `WebTransportSession` (close reason). Check OAuth2's `error_description`, Socket.IO, XMPP, Redis, STOMP and MQTT5 too. Use `ServerTextEscaping.EscapeControlCharacters` (`Curl.Extension.Abstractions`). Listings that print server names one per line (object keys, blob names) are a related question: a newline in a name forges a line.

## Acceptance criteria

- [x] No byte below 0x20 from the server appears inside an extension's error message.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins the behaviour.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in commits a48f8913b8 and, for the Plugin helper, 67466216de, using ServerTextEscaping.EscapeControlCharacters. Changed: AzureStorage, S3, GoogleCloudStorage, Grpc, SignalR, Nats, Amqp1, Plugin, WebTransport, OciRegistry, SocketIo, Redis, STOMP, MQTT5 and OAuth2 (more than the touches list). Not changed, by reading only: XMPP (conditions are element names), Amqp0 and Kafka (already escape), CoAP, DNS and SMB (no free server text). One test per changed library. Only Redis was reproduced end to end (no raw ESC). The first criterion stays unticked: it was not proved for every extension message. Listings are BL-7250.

Second round committed as 4642bce421. Reading-only judgement was wrong for XMPP (SCRAM e=), AMQP 0 (mechanisms), Kafka (mechanisms, error message) and DNS (DoH response text): their exception constructors now call ServerTextEscaping, and the four new tests fail without that. CoAP and SMB tests pin that no server text reaches their messages. All six test projects and both extension consumers pass; the four changed libraries are inside the gates. Criterion 1 stays unticked: extensions under Extended/Features still put server text into messages (read in the code, not measured; see BL-7256).

Third round, a systematic pass over every extension (ADR-1861). Verdicts are from reading each error-message site
(`git grep` for `TransferResult.Failure`, `Failed(`, exception constructions and `.Message`), except where a test is named.

Extended protocols, all 21 (Amqp0, Amqp1, AzureStorage, Coap, DnsQuery, GoogleCloudStorage, Grpc, Kafka, McpClient,
Mqtt5, Nats, OciRegistry, Plugin, Redis, S3, SignalR, Smb, SocketIo, Stomp, WebTransport, Xmpp): server text cannot
reach a message raw, whatever the site, because `ExtendedProtocolHandlers` now wraps every handler in
`ControlCharacterEscapingProtocolHandler` (tests in Composition's `.UnitTests`).

Option extensions, all 43, fixed in this round (failing test first, in each library's own tests):
- WebDavTools: a refused 207 body quoting a `<status>` text; a failed `--webdav-sync` write naming a server's file.
- SshJump: the jump host's handshake failure text.
- ObliviousHttp: "Oblivious HTTP: <exception text>".
- PrivacyPass: the issuer exchange's failure text.
- WebSocketExtendedConnect: the connector's failure text over h2 and h3 (a QUIC close reason is the server's).
- Masque: the connector's failure text while connecting to the MASQUE proxy.
- WebSocketRepl: the connector's failure text.

Already escaping their server text: CompressionDictionary, ConnectRpc, GraphQl, GrpcWeb, OAuth2, WebSocketRepl (upgrade
failure); Masque's status line; WebDavTools' href messages; WebSocketExtendedConnect's `:status`.

No server text in an error message: CertificateTransparency (fixed texts and the user's log list path), Checksum (hex),
ClientHints, CodeGeneration, ContentDigest (field and algorithm names), Dane (the connection's host and the user's
resolver), DeltaDownload (paths, hex), Dpop (the user's key file), EncryptedDns (hosts, proxy, curl's TLS text), Har,
HttpCache (numbers), HttpFile (the user's file), JsonRpc (the user's calls), MlDsaCertificates (indexes, own algorithm
names), NamedPipe (OS text), Ntlm, ObliviousDoh (the user's option values), OpenApi (the user's file), OpenTelemetry
(diagnostic log only), OsCredentialStore, QuicMigration, RateLimit, RecordReplay, ResumableUpload (fixed texts, numbers,
curl's own messages), SegmentedDownload, ServerSentEvents, Sigstore (the user's files), StructuredFields,
VirtualMachineSocket (OS text), WebSocketSubprotocols (the user's request), WireGuard (the user's configuration and hosts).

Not covered: curl's own failure results that a hook passes through unchanged, and `-v` lines, warnings and listings
(BL-7250).
Committed as 6da38465a3 and pushed. The Composition gate was measured from its own tests (`-SkipTestRun`); CI measures
the whole solution. `WebSocketReplExtension.cs` has an imports-order format finding that predates this task.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5701b5fc 02a5ce78 c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51534295937 passed
