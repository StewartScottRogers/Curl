# Curl.Tls.UnitLibrary

A hand-built TLS client for what `SslStream` cannot do, and for QUIC. ADR-0140 decides when Curl
uses it: always inside QUIC, and over TCP only for what `SslStream` cannot offer. Everything else
stays on `SslStreamTlsProvider` in `Curl.Networking.UnitLibrary`. Namespace `Curl.Tls`.

## Rules

- **Base class library plus `Curl.Cryptography.UnitLibrary` and `Curl.Zstandard.UnitLibrary`
  only** (ADR-0120, amended by ADR-0185). It may also reference
  `Curl.Protocol.Abstractions.UnitLibrary`; nothing else. BL-699 added the
  `Curl.Cryptography.UnitLibrary` reference (X25519, Ed25519, finite-field DH), BL-786 the
  `Curl.Zstandard.UnitLibrary` one (zstd certificate decompression).
  `Curl.Quic.UnitLibrary` and `Curl.Networking.UnitLibrary` reference this library, never
  the other way round.
- **Never a `Socket` or `SslStream`**, and no `HttpClient`. Bytes in, bytes out: record
  layer bytes and handshake messages go in and come out, and the caller owns the
  transport (a TCP connection, or QUIC's CRYPTO frames).
- **Randomness and time are injected.** Client randoms, key shares and session IDs come
  from an injected source, and certificate validity and ticket lifetimes are judged
  against an injected `TimeProvider`, so every handshake is reproducible in a test.
- **RFC 8448 traces are the reference tests.** The example handshakes in RFC 8448 (and
  RFC 9001 appendix A for QUIC) are replayed byte for byte in `Curl.Tls.UnitTests`, with
  the section cited beside each trace. Tests are platform-neutral and never open a
  socket.
- Same quality gates as every library: 100% line and branch coverage, cyclomatic
  complexity of at most 10, CRAP of at most 30.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
