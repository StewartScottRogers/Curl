# Curl.Quic.UnitLibrary

Hand-built QUIC version 1 client transport (RFC 9000, RFC 9001, RFC 9002), carrying `--http3` and
`--http3-only` under ADR-0144. `Curl.Http3.UnitLibrary` reads and writes its streams as byte
streams and never references it. `System.Net.Quic` is not used. Namespace `Curl.Quic`.

## Rules

- **Base class library plus the hand-built libraries ADR-0120 and ADR-0144 name, and
  nothing else.** `Curl.Tls.UnitLibrary` (its I/O-free `Tls13ClientHandshake` runs the
  QUIC handshake, ADR-0140), `Curl.Cryptography.UnitLibrary` (the primitives the BCL
  lacks on a CI platform) and `Curl.Protocol.Abstractions.UnitLibrary`. No package, and
  no other project reference. BL-723 added the `Curl.Tls` and `Curl.Cryptography`
  references, BL-724 `Curl.Protocol.Abstractions` (for `IDatagramChannel` and `CurlExitCode`).
- **Never a `Socket`.** Datagrams go in and out through a seam the caller implements;
  the library turns datagrams into datagrams and never opens a socket or any stream.
  This is what keeps its tests off the network.
- **Time through `TimeProvider`.** Loss detection, probe timeouts, pacing and the idle
  timeout take the injected `TimeProvider`; never `DateTime.Now`, `Stopwatch` or
  `Thread.Sleep`.
- **Randomness injected.** Connection IDs, packet number starts and the TLS client
  random come from an injected source, so published vectors reproduce exactly.
- **RFC 9001 Appendix A is the reference.** Its Initial secrets, keys, IVs, header
  protection keys and protected packets are pinned byte for byte in
  `Curl.Quic.UnitTests`, with the appendix section cited beside each.
- Tests in `Curl.Quic.UnitTests` are platform-neutral.
- Same quality gates as every library: 100% line and branch coverage, cyclomatic
  complexity of at most 10, CRAP of at most 30.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
