# ADR-1979: The Schannel build under `-k` reads ahead after every TLS 1.3 handshake

- Status: Accepted
- Date: 2026-12-26
- Decided by Claude under Stewart's delegation.

## Context

On Windows, curl 8.24.0 under `-k` is reading when a server resets the connection at once after a TLS 1.3
handshake: exit 56, `Recv failure: Connection was reset`. Curl posted such an early read only where the
server had asked for a client certificate (BL-6440, narrowed by BL-7389), so elsewhere it sent its request
into the reset: exit 55 (BL-7416).

## Decision

The Schannel build under `-k`, over TLS 1.3 and outside a TLS tunnel, posts the read after every handshake.
Whether a reset is worded `Connection was aborted` still depends on the server having asked for a client
certificate (BL-7389): the two are separate judgements.

## Consequences

Posting the read is not enough: the request can still meet the reset first. A socket error on that read, before
any plaintext, is therefore the failed receive, which a failed send reports in its place (exit 56), as it does a
refusal alert (BL-6474). Nothing is delayed, and
with a CA file, over TLS 1.2 and inside an HTTPS proxy's tunnel nothing changes.
