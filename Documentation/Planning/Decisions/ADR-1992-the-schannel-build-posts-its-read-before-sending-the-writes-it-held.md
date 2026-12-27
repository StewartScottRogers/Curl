# ADR-1992: The Schannel build posts its read before sending the writes it held

- Status: Accepted
- Date: 2026-12-27
- Decided by Claude under Stewart's delegation.

## Context

On Windows, a server that resets the connection straight after its TLS 1.2 `Finished` ends curl 8.24.0 with
exit 55: the handshake succeeded and the request could not be sent. Curl exited 35. A probe of `SslStream`
against a loopback server showed why: the reset discards received bytes that no waiting read has taken, and
Curl posted its read after sending its final flight. Read late, `Finished` never reaches .NET (30 runs of 30
with a read 20 ms late); with the read posted before the flight is sent, it always does (30 of 30). So there is
no handshake failure to reclassify: the message has to be received (BL-7425).

## Decision

In the Schannel build, the read for the server's answer is posted before the client's final flight goes out: before
`ConnectionStream` sends the writes it held for `SslStream`, and before the hand-built client's flush (the `--cacert`
path). It
is one read, into a buffer of its own.

## Consequences

The request then meets the reset, exit 55, as curl's does. A reset before the server's `Finished` still fails
the handshake, exit 35. Nothing is delayed, and nothing is judged from timing.
