# ADR-1860: `--dns-over-quic` tries the server name's next address after a refusal, on every platform

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7165, EXT-270)

## Context

`--dns-over-quic localhost:P` failed with exit 6 on Linux when the server listened on `127.0.0.1` only, the certificate trusted or
not: the first datagram went to `::1`, the unconnected socket was told nothing of the closed port, and the handshake timed out.
`--dns-over-tls` reaches the same server, because its TCP connect moves to the next address. curl has no DNS over QUIC to match.

## Decision

- The QUIC channel is connected before the handshake, so Linux and macOS report a closed port as Windows does.
- A refusal before any reply moves to the server name's next address on Windows too, unlike curl's own UDP transfers
  (BL-6404), because this option is an extension and behaves as `--dns-over-tls` does.

## Consequences

An address that drops the datagrams without refusing them still ends at the handshake's timeout; no addresses are raced.
`dns://` over QUIC is a separate transport and is fixed separately (BL-7179).
