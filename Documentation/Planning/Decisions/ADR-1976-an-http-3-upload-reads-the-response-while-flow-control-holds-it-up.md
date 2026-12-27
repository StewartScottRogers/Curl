# ADR-1976: an HTTP/3 upload reads the response while flow control holds it up

- **Status:** Accepted
- **Date:** 2026-12-26

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7382. ADR-1950 is the same for HTTP/2.

## Context

An HTTP/3 upload waited inside the QUIC stream's write until flow control let the DATA out, and took no frame of the response
meanwhile. So nothing the server sent was written, and an answer or a reset without STOP_SENDING did not end the upload.

Measured on 2026-12-26 with curl 8.24.0 on Windows (the official build) and Linux, which agree in every row: a 64 MB `-T` upload,
`-m 7`, with `-H Expect:` and without it, to a server on the same computer that opens a window of 64 KB and no more.

| The server sends | curl 8.24.0 | Curl before |
|---|---|---|
| a 100 | writes its head at once; 28 at `-m` | writes nothing; 28 |
| a 413, with or without FIN | stops the upload, writes head and body at once; 28 at `-m` | writes nothing; 28 |
| a 413 with FIN and STOP_SENDING | exit 0 with the body, at once | the same |
| a 200, with or without FIN | writes head and body at once; 28 at `-m` | writes nothing; 28 |
| RESET_STREAM with any code, also after a 413 or a 200 | 28 at `-m` | 28 |
| a connection close, `H3_NO_ERROR` or another code | exit 56, `ngtcp2_conn_writev_stream returned error: ERR_DRAINING`, after what came before it | exit 56, `Failure when receiving data from the peer`, and what came before it is lost |

## Decision

1. An upload waits for its DATA to go out and for the next frame of the response at once (`Http3StreamConnection.ReceiveUntilWrittenAsync`).
   A frame it began to wait for is not lost when the DATA goes out first: the next wait goes on with the same read.
2. A 1xx head is written when it arrives.
3. A status of 300 or above stops the upload, unless the request still waits for `100 Continue`, where that wait decides it. The transfer
   then ends with the response. curl stops the upload too, but does not notice that the response has ended.
4. A reset ends the transfer as it does without an upload: exit 95 or 18, or another try after `H3_REQUEST_REJECTED`. curl's wait for `-m` in this and in the row
   above is a hang, and is not copied (`Documentation/Known-Upstream-Curl-Defects.md`).
5. A 200, even one that ends the stream, leaves the upload going until it is sent, reset or timed out, as curl does. The server may be
   reading still, and cutting the upload there would lose data without an error.
6. When the connection is lost, what came before is read first, and the failure is the one the read gives, which has curl's words.

## Consequences

- Against a server that answers a 200 and never opens its window again, a transfer without `-m` waits for ever, as curl's does.
- A 200 that arrives while the upload is held up is written only once the upload has ended, so not at all when `-m` ends the transfer.
  curl writes it at once; BL-7428 has that.
- When a server closes the connection right after a whole 413, Curl ends with exit 0, where curl, still waiting, gives 56.
- DATA of the response that arrives during an upload is copied, since the next frame may be read before it is written.
