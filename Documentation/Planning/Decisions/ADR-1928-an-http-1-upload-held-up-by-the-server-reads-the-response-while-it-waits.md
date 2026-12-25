# ADR-1928 — An HTTP/1.x upload held up by the server reads the response while it waits

- **Status:** Accepted
- **Date:** 2026-12-24

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7361. Extends ADR-0688.

## Context

A server that answers early often stops reading the request. A body sent without waiting for `100 Continue` was then
written with nothing reading the response, so once the socket's buffers were full Curl waited for as long as the
server kept the connection open. Measured with curl 8.24.0 on Linux and Windows over plain HTTP, and on Linux over
TLS 1.2 and TLS 1.3 (BL-7361 Notes): curl delivers a 413 and exits 0, ends with exit 52 at a close and with exit 56 at
a fatal alert or a record that does not decrypt, each within a second of the server's answer. It also delivers a 413
that a reset follows, on both platforms, where Curl failed with exit 55.

`HttpContinueWaitConnection` already does this for a body that waited for `100 Continue`, by reading the status line
from the moment the head is out.

## Decision

- Every HTTP/1.x body sent without that wait goes out through `HttpEarlyResponseConnection`, bodies of bytes too.
- The response is read only once a write does not complete at once. A write that the socket takes at once starts no
  read, so an upload the server keeps up with is sent as before.
- The connection's first write is never raced: a TLS handshake deferred to it (`--tls-earlydata`) has to end first.
- A status of 300 or above, the connection's end or a TLS failure cancels the write and cuts the body short. Interim
  replies are read past, and once the body is sent they reach the response's reader before a final one arrives.
  `CURLOPT_KEEP_SENDING_ON_ERROR` lets the body go on past the status.
- After a failed write the status line is read: a refusal is delivered instead of the exit 55 of the reset behind it.
  With no refusal the failure stays exit 55 (ADR-0040).
- A body of bytes is written in the pieces curl's upload buffer holds, so that what was sent is known when it is cut
  short. `--trace` then shows those pieces, as curl's does.

## Consequences

- A 2xx response still waits for the whole body to be sent, where curl reads both at once: BL-7363.
- HTTP/2 and HTTP/3 streams are unchanged; BL-7362 has the HTTP/2 case.
- A held-up upload keeps one read of the connection pending while it writes, as ADR-0730 avoided. TLS streams allow
  one read beside one write, and BL-7302 and BL-7325 made the hand-built ones answer while a write is held up.
