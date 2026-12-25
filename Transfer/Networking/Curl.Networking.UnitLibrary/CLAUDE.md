# Curl.Networking.UnitLibrary

Sockets, DNS, TLS, proxies, SOCKS and connection reuse: the production implementations of the
transport contracts in `Curl.Protocol.Abstractions.UnitLibrary` (ADR-0005).

## Rules

- Reference only `Curl.Protocol.Abstractions.UnitLibrary` and the hand-built `Curl.Tls`,
  `Curl.Quic`, `Curl.Http2` and `Curl.Kerberos` libraries.
- `TlsClientRouting.Choose` picks the TLS provider (ADR-0140, ADR-0162). An option that needs the
  hand-built one adds its row there and a data row in `TlsClientRoutingTests`.
- Everything else takes the Abstractions contracts (`IDnsResolver`, `ITlsProvider`, `IConnection`,
  `IDatagramChannel`) or `ITcpDialer`, plus an injected `TimeProvider`, so the tests drive every
  branch with fakes and no network.
- The members only an Integration test can reach carry `[ExcludeFromCodeCoverage]` (ADR-0083).
  Keep them thin: logic added there is not measured.
- A log line names a proxy by kind, host and port; no credential, pass phrase or
  `Proxy-Authorization` reaches the log.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
