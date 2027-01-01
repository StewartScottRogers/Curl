# ADR-2055: coaps connects within --connect-timeout, and coap is not limited by it

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation (BL-7716, fitness finding EXT-350)

## Context

A `coaps` handshake with a server that never answers ignored `--connect-timeout`. Only `-m` ended it, and without `-m` the
DTLS retransmissions (ADR-1061) went on for some eight minutes, longer than curl's default connect timeout of 300 seconds.

## Decision

The name lookup, the opening of the channel and the DTLS handshake of a `coaps` transfer share one limit,
`--connect-timeout`, or 300 seconds when it is not given or 0. It starts when the lookup does, covers every address tried,
and ends the transfer with exit 28 and `Connection timed out after N milliseconds`, curl's words for a TLS handshake. It
stops once the handshake is over.

`coap` has no handshake: its first datagram is the request. Its exchange ends by itself with exit 28 after the last
retransmission (RFC 7252 section 4.2), so `--connect-timeout` does not shorten it.

## Consequences

A handshake with a silent server now ends with exit 28 after 300 seconds by default, before the last retransmission that
gave exit 35.
