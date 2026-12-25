# ADR-1824: a write an HTTP/2 transfer gives up on still goes out whole

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amends:** ADR-1807 (its point 3, for HTTP/2)
- **Amended by:** ADR-1950 (the frame lock is not held while a write waits, and an upload that an answer ended is no write given up)

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7234.

## Context

`-Z` transfers share one HTTP/2 connection. A transfer that ended early, by `-m` for example, cancelled the write it was in. Part
of a frame could then be on the wire, and the next transfer's frame was written behind that part.

Measured on 2026-12-23 with a loopback server that stops reading half way through a DATA frame for 5 s, and two `-Z` uploads of
20 MB, the first with `-m 2`:

| | First transfer | Second transfer | What the server read |
|---|---|---|---|
| curl 8.24.0 (Windows) | exit 28 | 200 | every frame whole, RST_STREAM STREAM_CLOSED for the first stream |
| Curl on Linux before this change, 5 of 7 runs | exit 28 | 200 | the same |
| Curl on Linux before this change, 2 of 7 runs | exit 28 | exit 28 after its own 20 s | a broken frame, then nothing it could parse |
| Curl on Windows before this change, 1 run | exit 28 | 200 | every frame whole, no RST_STREAM for the first stream |

curl keeps the bytes the socket did not take in a send queue that belongs to the connection, not to the transfer.

## Decision

1. Ending a transfer ends its *wait* for an HTTP/2 write, not the write. The frame goes out whole, and later writes follow it in order
   (`ReadAheadConnectionStream.WriteAsync`).
2. The stream of a transfer that ended early is reset although the last write is unfinished. The RST_STREAM waits its turn behind that
   write, and the transfer does not wait for it. The same holds for a transfer that ends while its own HEADERS are going out.
3. What a frame costs is taken from the flow-control windows before it is written, since it goes out either way.
4. A transfer that ends while it takes a frame off the connection still hands the frame to the stream it belongs to. Its DATA was lost
   when the WINDOW_UPDATE it called for stalled.
5. When the connection itself closes with a write unfinished, the write is stopped and nothing follows it, as ADR-1807 decided.
6. A connection on which a transfer gave up on a write still takes no new stream: its peer had stopped reading.

## Consequences

- One transfer's `-m` or `--speed-limit` no longer fails the others on its connection, and `-m` ends its own transfer as fast as before.
- When another transfer holds the stalled write, the ended one still waits up to a second for its turn (ADR-1421). Its RST_STREAM then
  goes out when the connection closes.
- The frame a transfer gave up on stays in memory until it is out or the connection closes.
