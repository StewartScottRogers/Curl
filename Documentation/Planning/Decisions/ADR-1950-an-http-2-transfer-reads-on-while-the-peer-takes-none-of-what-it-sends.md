# ADR-1950: an HTTP/2 transfer reads on while the peer takes none of what it sends

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1824 (its point 1, on who waits for a write, and its point 6, which an answered upload is left out of)

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7362.

## Context

An HTTP/2 upload held the session's frame lock while the socket took its DATA. Taking a frame needs the same lock, so once the peer
stopped reading, nothing it sent was read: not its answer, nor a reset or its close. The upload waited for `-m`, or for ever.

Measured on 2026-12-24 with curl 8.24.0 on Windows (the official build, LibreSSL) and Linux (OpenSSL): a 64 MB `-T` upload with `-H Expect:` to a loopback
server that opens both windows to 1 GB, reads the HEADERS, stops reading and acts one second later.

| The server sends | curl 8.24.0 | Curl before |
|---|---|---|
| a 413 that ends the stream | exit 0 with the body, in 1 s | exit 28 at `-m`, no body |
| the same, then RST_STREAM NO_ERROR | exit 0 with the body | exit 28 |
| a 413, then RST_STREAM INTERNAL_ERROR | exit 92 with the body | exit 28 |
| RST_STREAM with any code | exit 92 | exit 28 |
| GOAWAY, INTERNAL_ERROR | exit 92 | exit 28 |
| a close | exit 16; over TLS without `close_notify` exit 56 | exit 28 |
| a TCP reset | exit 56 | exit 28 on Linux, 56 on Windows |
| a 200 that ends the stream | exit 28 at `-m` | exit 28 at `-m` |

After the 413, curl sends its next request on the same connection.

An interim 100 first, and the answer, the reset or the close two seconds later, changes none of these rows, with `-H Expect:` or
with `Expect: 100-continue`.

## Decision

1. The frame lock is never held while a write waits for the peer. The frame layer puts its frames in line
   (`ReadAheadConnectionStream.WriteAsync`), and whoever wants to know that they are out waits for that without the lock.
2. An upload waits for its DATA to go out and for the next frame at once (`Http2StreamConnection.ReceiveUntilGoneOutAsync`). The end of
   the response, a reset or a failure ends the upload, whatever is still in line.
3. An upload puts at most 64 KB in line at a time, the size curl reads its source in, so a peer that stops reading costs that much memory.
4. Acknowledgements and WINDOW_UPDATEs are put in line and not waited for.
5. A write that fails after it was put in line does not end the upload by itself. The frames are read to where the connection ends,
   so an answer that came before the failure is given, and the failure is reported as the receive's, exit 56.
   A read that fails after its last waiter has gone keeps its failure for the next one, since a connection may tell of a reset once.
   When Linux tells the held-up write of the reset, the read finds only an end: exit 16, or 56 over TLS, where curl says 56 for the
   reset. That belongs to the socket's connection, not to HTTP/2, and has a task of its own.
6. An upload that an answer ended does not count as a write given up: the connection takes new streams, as curl's does. When it is closed
   with those bytes still in line they are dropped at once and no GOAWAY is sent.
7. A 200 that ends the stream ends the transfer with exit 0. curl's wait for `-m` there is a hang, and is not copied.
   **Replaced on 2026-12-27 by the amendment below.**

## Consequences

- `ReadAheadConnectionStream.WriteAsync` returns before the bytes are out, so its source must not change afterwards. The frame layer
  writes each frame from an array of its own.
- When a transfer is cancelled while the client preface is held up, its HEADERS are already in line behind it. They go out,
  followed by an RST_STREAM, where nothing followed the preface before.

## Amendment, 2026-12-27 (BL-7417): a status under 300 does not end the upload

Point 7 lost data. A server that answers `200` early and goes on reading got part of the upload, and Curl exited 0. Curl cannot
tell that server from one that never opens its window again, so it does what curl does, as ADR-1976 does for HTTP/3.

Measured on 2026-12-27 with curl 8.24.0 on Windows (the official build) and Linux (OpenSSL, nghttp2 1.71.0): a 64 MB `-T` upload
with `-H Expect:` and `--http2-prior-knowledge` to a cleartext server on the same computer that answers early and then:

| After its answer, the server | curl 8.24.0 | Curl before |
|---|---|---|
| reads on (`200` after 200 ms, or after 10 MB; also with GOAWAY, NO_ERROR) | all sent, exit 0 | cut, exit 0 |
| closes the connection | exit 18 with the body | cut, exit 0 |
| resets TCP | exit 56 on Windows; exit 18 on Linux (`Send failure: Broken pipe`) | cut, exit 0 |
| never opens its window again, `-m 10` | exit 28 with the body | exit 0 |
| never opens its window again, no `-m` | still running at 40 s, the body written | exit 0 |
| answers `413` | cut, exit 0 | the same |
| sends RST_STREAM, NO_ERROR | cut, exit 0 | the same |
| sends RST_STREAM, INTERNAL_ERROR | exit 92 with the body | the same |

Decided:

- A status under 300 that ends the stream leaves the upload going until it is sent, the server resets the stream or the connection
  ends. A status of 300 or above and any reset stop it, as before.
- A close, a TCP reset or an error reset that comes during the rest of the upload fails the transfer once the response is read.
- Against a server that never opens its window again, a transfer without `-m` waits for ever, as curl's does.

Curl writes a `200` only once its upload has ended, so not at all when `-m` or a failure to write ends the transfer first; curl
writes it at once. BL-7428 has that.

On Linux a TCP reset after the early `200` is Curl's exit 55 (`Send failure: Broken pipe`) with nothing of the response, where curl
gives 18 with the body: a write finds the reset before a read does. It was exit 0 with a cut upload before this amendment.
