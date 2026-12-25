# ADR-1703: Certificate checks judge the TLS connections to a DNS resolver, and the failure names the option

- **Status:** Accepted
- Amended by [ADR-1828](ADR-1828-a-certificate-checks-own-lookups-go-through-the-tunnel-or-are-refused.md) (2026-12-23, BL-7238): with a tunnel option, the lookups go through the tunnel or are refused.
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7088. It closes the gap ADR-1682 and
ADR-1695 listed as not covered.

## Context

`--mldsa-verify`, `--require-sct` and `--dane` judged the server of a transfer and, since ADR-1695, the `--dns-over-quic`
resolver. The TLS connections to a `--doh-url`, `--dns-over-tls` or Oblivious DoH server skipped them, found by reading
the code: each resolver builds its own connector. The refused `--dns-over-quic` resolver was reported as
`Could not resolve host`, with nothing to say that a check was the cause.

## Decision

- **All three checks judge all the TLS resolvers.** `--dane` fits too: it looks its TLSA records up through the resolver its
  own value names, not through the one being checked, so it cannot call itself, and it lets a server given by IP address stand.
- **`--doh-url`** goes through `CertificateCheckHooks.ConnectorOver` where the engine builds its connector. `--dns-over-tls`
  takes both the checking connector and the checking TLS provider of the same hooks, because the connector tells the provider the
  port (ADR-1141). Oblivious DoH's connector is wrapped, so its target and its proxy are both judged.
- **These connections resume no session while a check is active**, as ADR-1690 has it for the transfer's own: a resumed
  handshake may carry no certificate. The two extension resolvers use curl's hand-built TLS client then, since `SslStream`
  cannot promise it. `Curl.Api` limits resumption under a check from now on as well.
- **A kept DoH resolver belongs to the checks that judged it.** `KeptDohResolver` keys on the active checks' options and values,
  so a connection opened without a check never serves a transfer with one.
- **The exit code stays 6, and the message says why**: `Could not resolve host: <host> (DNS resolver refused: --dane: <refusal>)`,
  for the four resolvers. A resolver answers only "no address", so the refusal is noted in an `AsyncLocal` the outer
  connect opens (`ResolverCertificateRefusal`), which follows the lookup without a change to `IDnsResolver` or
  `Curl.Networking`. The first refusal is the one named. Datagram transfers such as `tftp://` get the same text through
  `CertificateCheckHooks.DatagramConnectorOver`.

## Consequences

- With a check, a resolver whose certificate it refuses is sent no query, and no transfer that needs a lookup proceeds.
- An address already in the DNS cache is still used: no connection to the resolver is made, so there is nothing to check.
- QUIC is not given the naming datagram connector, because the checking connector around it names the refusal already.
- Without a check nothing changes: the same connectors, TLS clients and messages.
