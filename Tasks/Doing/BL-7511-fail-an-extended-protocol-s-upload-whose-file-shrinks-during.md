---
id: BL-7511
title: Fail an extended protocol's upload whose file shrinks during the transfer
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ProtocolHandler.cs, Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client/Amqp1ProtocolHandler.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Client/CoapRequest.cs, Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcProtocolHandler.cs, Extended/Protocols/Kafka/Curl.Extended.Protocol.Kafka.UnitLibrary/Client/KafkaProtocolHandler.cs, Extended/Protocols/Mqtt5/Curl.Extended.Protocol.Mqtt5.UnitLibrary/Client/Mqtt5ProtocolHandler.cs, Extended/Protocols/Redis/Curl.Extended.Protocol.Redis.UnitLibrary/Client/RedisProtocolHandler.cs, Extended/Protocols/SignalR/Curl.Extended.Protocol.SignalR.UnitLibrary/Client/SignalRProtocolHandler.cs, Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompProtocolHandler.cs, Extended/Protocols/Xmpp/Curl.Extended.Protocol.Xmpp.UnitLibrary/Client/XmppProtocolHandler.cs, Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitLibrary/Client/MemcachedRequestData.cs, Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitLibrary/NatsProtocolHandler.cs, Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitLibrary/Client/OciRegistryProtocolHandler.cs, Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperExchange.cs, Extended/Protocols/SocketIo/Curl.Extended.Protocol.SocketIo.UnitLibrary/SocketIoProtocolHandler.cs, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/WebTransportProtocolHandler.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7511 — Fail an extended protocol's upload whose file shrinks during the transfer

## Goal

A `-T` file that shrinks during the transfer fails with exit 26 in every extended protocol, as it does over HTTP, and nothing is stored or published.

## Context

Found by session lane 6 on 2026-12-27 beside BL-7478 (EXT-310), which fixed `s3`, `gs`, `az` and `abfs`. These handlers read the upload to the
end of the file and announce the length of what they read. Measured with `memcached`: a 7,000,000-byte file cut to 1,000,000 bytes under
`--limit-rate 1M` is stored as 2,539,520 bytes, `STORED`, exit 0. The other libraries in `touches` read the same way (`upload.CopyToAsync`); they were
read, not run. `smb` is right already. `--tus` and the other resumable uploads send through the HTTP handler, which checks the length; not run either.
`StartLengthUpload` in `Curl.Extension.Abstractions` (ADR-2004) holds an upload to its length at the start: `ReadToEndAsync` replaces the copy,
with the protocol's own exception for exit 26. Look at `plugin`, which passes the bytes on as it reads them, on its own.

## Acceptance criteria

- [ ] Each scheme in `touches`, run with a file that shrinks, exits 26 and stores or publishes nothing.
- [ ] A file that grows is sent as it was at the start, and `-T -` is read to its end.
- [ ] A focused unit test in each changed library pins it.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: f63050a0 ff5c7a39 8faa2c02 722cb6df c271975f efc6e1b7.
