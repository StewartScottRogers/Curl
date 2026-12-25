# Curl.Original.Protocol.Ftp.UnitLibrary

FTP with separate control and data channels.

**URL schemes:** `ftp`, and `ftps` for a handler built with a listener and a TLS provider.

## Rules

- Reference `Curl.Protocol.Abstractions.UnitLibrary` and nothing else horizontal. Referencing
  another protocol library is a build break, and `Curl.Protocol.Abstractions.UnitTests` fails if
  one appears.
- Never construct a `Socket`, `SslStream` or `HttpClient` here. Take `IConnection`,
  `IConnectionListener`, `ITlsProvider`, `IDnsResolver` and `INetworkInterfaceLookup`, so the
  tests drive this code from a recorded byte stream with no network.
- Measure curl before pinning a new command or message, with `Record-CurlExchange.ps1 -Ftp`;
  `Internals.md` lists its FTP parameters.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
