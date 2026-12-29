# ADR-2030: An `HTTP/2` or `HTTP/3` status line over HTTP/1.x is exit 8, `Version mismatch`, on every platform

- **Status:** Accepted; restores and amends ADR-0788
- **Date:** 2026-12-28

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7572.

## Context

ADR-0788 refused such a status line with exit 8 on every platform for HTTP/2, and with exit 1 for HTTP/3, because Curl
had no HTTP/3 then. Finding CGR-201 (BL-3730) later gave Windows exit 1, `Unsupported HTTP version (2.0) in response`,
for a first `HTTP/2` line, to match a curl built without HTTP/2, and wrote no record of it. The audit of 2026-12-28 found
ADR-0788 untrue for that reason.

Curl has HTTP/2 (ADR-0871) and HTTP/3 (ADR-1282) on every platform, and its reference is curl 8.24.0 (ADR-1641), whose
official Windows build has both; ADR-1659 decided the same question for alt-svc that way.

Measured with curl 8.24.0 on Windows (`curl-8.24.0_1-win64-mingw`) and Linux (`i81b4u/byo-curl:8.24.0-2026121601`, HTTP2
and HTTP3), 20 replies each with no option, `--http2`, `--http1.1` and `--http1.0`: `HTTP/2 ddd ` and `HTTP/3 ddd `, 1xx or
final, as the first line, after an `HTTP/1.1 100` or on a reused connection, are exit 8 with
`Version mismatch (from HTTP/1 to HTTP/2)` or `(from HTTP/1 to HTTP/3)`, and nothing of that head is written.

## Decision

- `HttpStatusLine.RefusalOverHttp1` gives exit 8 and that message for both versions, on every platform.
- `HttpResponseHeadReader.IsWithoutHttp2`, the Windows case of CGR-201, and the two `Unsupported HTTP version (N.0)`
  messages are removed.

## Consequences

- A Windows script that tested for exit 1 after such a reply now sees 8, as with the official build. The System32 curl
  8.23.0, which has no HTTP/2, still exits 1.
- On Linux and macOS only the `HTTP/3` answer changes, from exit 1 to 8. A curl built without HTTP/3 still exits 1.
