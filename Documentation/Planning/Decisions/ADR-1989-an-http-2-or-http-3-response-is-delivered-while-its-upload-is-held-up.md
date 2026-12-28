# ADR-1989: an HTTP/2 or HTTP/3 response is delivered while its upload is held up

- **Status:** Accepted
- **Date:** 2026-12-27

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7428. It completes ADR-1950 (HTTP/2)
and ADR-1976 (HTTP/3).

## Context

Those two read the response while an upload was held up, but wrote a final head only once the upload had ended. So a `200` was
lost when `-m` or a failure ended the transfer first, and over HTTP/2 so was a `413` that left the stream open.

Measured on 2026-12-27 with curl 8.24.0 on Windows (the official build) and Linux: a 64 MB `-T` upload with `-H Expect:` and
`-m 7` to a server on the same computer that opens a window of 64 KB and no more.

| The server sends | curl 8.24.0 | Curl before |
|---|---|---|
| HTTP/3 or HTTP/2, a `200`, the stream ended or not | writes head and body at once; 28 at `-m` | writes nothing; 28 |
| HTTP/2, a `413` without END_STREAM | stops the upload, writes head and body at once; 28 at `-m` | writes nothing; 28 |

## Decision

1. When a final status under 300 has arrived and the upload is held up (HTTP/2: no window; HTTP/3: a write not done), the
   stream hands the response to its reader (`IHttpStreamConnection.Turns`). The upload goes on beside it, the two taking turns as
   over HTTP/1.x (`HttpUploadTurns`, BL-7363). Once the response is read, the transfer waits for the upload to end.
2. A failure the upload meets after the response has ended still fails the transfer (exit 18, 56 or 92 over HTTP/2).
3. Over HTTP/2 a status of 300 or above now stops the upload of a request that did not wait for `100 Continue`, as over HTTP/3.
   Nothing of the body is kept, and no further read of the source is made or counted.

## Consequences

- An upload that is never held up is read and reported as before.
- Over HTTP/3, a `413` that ends the stream is Curl's exit 0, where curl waits for `-m` (ADR-1976, point 3).
- Over HTTP/3, a connection lost after the response has ended is not reported (ADR-1976).
- On Linux a TCP reset during the rest of an HTTP/2 upload is exit 55 where curl gives 18 (ADR-1950, amendment).
