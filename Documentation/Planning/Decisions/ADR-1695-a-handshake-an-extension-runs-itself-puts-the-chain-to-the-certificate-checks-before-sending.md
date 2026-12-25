# ADR-1695: A handshake an extension runs itself puts the chain to the certificate checks before it sends anything

- **Status:** Accepted; extended by ADR-1703 to the resolvers over TLS, whose refusal now names the option
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7068. It extends ADR-1682 to the QUIC
and DTLS connections extensions open, and amends ADR-1052.

## Context

`--mldsa-verify`, `--require-sct` and `--dane` (ADR-1016) run in the checking connector and in the checking TLS provider's
upgrades. A handler that runs its own handshake uses neither: it judges the chain with
`ITlsProvider.VerifyServerCertificateChain` (ADR-1052), which `CertificateCheckingTlsProvider` passed to curl's provider
without calling a check. So `webtransport://`, `dns://` with `--dns-transport quic` and `coaps://` skipped every check
and connected. The `--dns-over-quic` resolver had the same hole, through a TLS provider of its own.

That method cannot run a check. It is synchronous, a check may do DNS or file work, and DANE needs the server's port.

## Decision

- **The synchronous method fails closed.** With a check active it refuses a chain curl accepts, with exit 60 and
  `--dane and --require-sct cannot check the server certificate of this connection` (the active options). A route added
  later that asks only this method therefore refuses instead of skipping the checks. curl's own refusal is unchanged.
- **A handshake runs the checks in two steps**, extension methods of `HandshakeCertificateChecks` in
  `Curl.Extension.Abstractions`: `VerifyChainBeforeChecks` gives curl's verdict inside the handshake, and
  `RefusalOfChecksAsync`, given host, port and transport, runs the checks. Without a check they are the old call and nothing.
  Changing `ITlsProvider` was the alternative; every provider and test double would have had to follow for an
  extension-only need.
- **The checks run before any application data.** The QUIC routes ask after the handshake and before the first stream, and
  close the connection on a refusal; `coaps://` asks as soon as the server's flight is in, before its key exchange. An
  empty chain is checked too, as in ADR-1682.
- **DANE names a UDP service `_<port>._udp.<host>`** (RFC 6698 section 3): DNS over QUIC and `coaps://`, whose ports are UDP
  ports. `webtransport://` keeps `_tcp`, as HTTP/3 does (ADR-1682), because it addresses an `https` service.
- **The `--dns-over-quic` resolver is checked too.** `ResolverHooks.CheckedBy` hands a resolver hook the group's checks. A
  refused resolver is sent no query and gives no address, so the transfer ends with exit 6, as it does when the resolver's
  certificate is untrusted (ADR-1029). ADR-1703 later made the message name the option.

HTTP/3 for `http(s)://` is untouched: the checking connector already checks it, and `QuicDialer` judges the chain with the
engine's own verifier, so no check runs twice.

## Consequences

- A refusal on the three schemes is exit 60 with the check's message.
- The `--dns-over-tls`, Oblivious DoH and `--doh-url` resolvers were left uncovered here; ADR-1703 covers them, and ADR-1690
  covers FTPS data connections.
