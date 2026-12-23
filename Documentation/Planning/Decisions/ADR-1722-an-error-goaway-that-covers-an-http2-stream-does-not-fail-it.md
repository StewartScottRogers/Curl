# ADR-1722 — An error GOAWAY that covers an HTTP/2 stream does not fail it

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7009 (STD-536).
Amends ADR-0900, which kept exit 56 for a GOAWAY with an error that covers the stream, and
ADR-0969, which worded a GOAWAY reaching a stream as `Recv failure: Connection reset by peer`.

## Context

A server may send GOAWAY with an error code, a last stream ID that covers the request's stream,
and then the whole response. Measured on 2026-12-22 with the official curl 8.24.0 Windows build
(LibreSSL, nghttp2 1.72.0) over h2c, with GOAWAY(last stream 1) and codes 1, 2, 11 and 13 before the
response head:

| After the GOAWAY the server | curl 8.24.0 |
| --- | --- |
| sends the head and body | the body, `200`, exit 0 |
| closes with no head | exit 16 |
| closes after the head | exit 16 |
| closes part way through the body | exit 18 |
| sends nothing and holds the connection open | waits, until `-m` (exit 28) |

Git for Windows' curl 8.24.0 gives exit 56 for the first row. Curl follows the official build, which
is the version the fitness review targets (ADR-1641).

## Decision

On every platform, a GOAWAY ends an HTTP/2 connection for the streams it covers only through what
follows it. `Http2Connection` treats an error GOAWAY as ending the connection only when no stream is
left open. A covered stream is read on, its head included, and fails only as a close or a timeout
fails it. A stream above the last stream ID is unchanged: exit 92 for an error code, and sent again on
a new connection for NO_ERROR.
