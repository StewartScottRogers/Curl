# Curl.Original.Protocol.Tftp.UnitLibrary

Trivial File Transfer Protocol.

**URL schemes:** `tftp`

## Rules

- Reference `Curl.Protocol.Abstractions.UnitLibrary` and nothing else horizontal. Referencing
  another protocol library is a build break, and `Curl.Protocol.Abstractions.UnitTests` fails if
  one appears.
- Never construct a `Socket`, `SslStream` or `HttpClient` here. The seam is `IDatagramConnector`,
  which opens an `IDatagramChannel` (ADR-0005), not `IConnection`: TFTP needs datagram boundaries
  and the server's reply port, which a byte stream cannot express. The tests drive
  `TftpProtocolHandler` through a scripted fake channel with no network.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
