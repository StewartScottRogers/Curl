# Curl.Extended.Protocol.Kafka.UnitLibrary

The Kafka extension (ADR-0999, ADR-1076, ADR-1082), tested against the Apache Kafka protocol guide
(<https://kafka.apache.org/protocol>), not against curl. It references only `Curl.Extension.Abstractions` (and through
it `Curl.Protocol.Abstractions`) and the base class library. The handler is registered by one line in
`ExtensionCatalogue.cs` and described in `ExtensionDescriptionCatalogue.cs`.

`Client/` (namespace `Curl.Extended.Protocol.Kafka.Client`):

- `KafkaExtension` is the description `curl --extended-help` lists and the handler factory, over
  `ProtocolHandlerServices.Connector`.
- `KafkaProtocolHandler` serves `kafka://` (port 9092) and `kafkas://` (port 9093, TLS); `KafkaAddress` reads the
  topic, partition and `?offset=N` from the URL.
- `KafkaClientFlow` authenticates with SASL OAUTHBEARER (RFC 7628) when the transfer has `--oauth2-bearer` and no `--user` (BL-6245), or with SASL PLAIN, or SCRAM-SHA-512 or SCRAM-SHA-256 when the broker enables no PLAIN (ADR-1082, ADR-1317), when the transfer has `--user` (the handler does so on every connection), then finds the partition's leader with Metadata (ADR-1080; the handler reconnects to it when it is
  another broker, and again when it moves to another broker during a produce's retries, ADR-1377), then produces one record with a body, or fetches from the offset (with none named, from 0, or from the ListOffsets earliest offset when 0 has been deleted, ADR-1885) to the high watermark and writes each
  record value and a line feed, waiting out the throttle time of a throttled Fetch response (KIP-219). `KafkaClientMessages` holds the error texts and `KafkaClientException` carries the exit
  code.

`Wire/` (namespace `Curl.Extended.Protocol.Kafka.Wire`):

- `KafkaWriter` and `KafkaReader` are the primitive types; `Crc32C` is the record batch checksum.
- `KafkaRecordBatch` writes and reads magic 2 record batches (`KafkaRecord`, `KafkaRecordSet`), gzip included.
- `KafkaRequests` writes Metadata v4, Produce v3, Fetch v4 and ListOffsets v1; `KafkaResponses` reads the Produce, Fetch and ListOffsets responses
  into `KafkaPartitionResponse`, and `KafkaMetadataResponse` reads Metadata into the partition's `KafkaMetadataLeader`; `KafkaResponseReader` reads one sized response and checks its correlation id.

`Wire/KafkaSasl/` (namespace `Curl.Extended.Protocol.Kafka.Wire.KafkaSasl`): `KafkaSaslRequests` writes SaslHandshake v1 and
SaslAuthenticate v0 with the RFC 4616 message, `KafkaSaslResponses` reads their responses into
`KafkaSaslHandshakeResponse` and `KafkaSaslAuthenticateResponse`, and `KafkaSaslMessages` holds the exit 67 texts, `KafkaSaslMechanisms` picks the strongest SCRAM mechanism a broker offers and `KafkaScramClient` is the RFC 5802 client (ADR-1317).
