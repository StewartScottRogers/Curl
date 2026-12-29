---
id: BL-7569
title: End --http2-prior-knowledge at an HTTP/1.1 server with exit 16 whatever the timing
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Http2, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7569 — End --http2-prior-knowledge at an HTTP/1.1 server with exit 16 whatever the timing

## Goal

`--http2-prior-knowledge` against a server that speaks only HTTP/1.1 ends as curl 8.24.0 does, whenever the server answers or closes.

## Context

The conformance auditor of audit 20261228-151006 (seed 4592, cases 77 and 84, `--http2` and `--http2-prior-knowledge`) saw curl 8.24.0 end with exit 16 and Curl with exit 56, without its HEADERS frame sent. It did not file it, because ADR-0871 excludes those options on Windows.

The coordinating session measured `-sS -v --http2-prior-knowledge` with Record-CurlExchange.ps1 and preview.33: both send 117 bytes and end with exit 16 and the same error. So the 56 depends on when the server answers or closes. One difference is steady: before `closing connection #0` curl writes `* Remote peer returned unexpected data while we expected SETTINGS frame.  Perhaps, peer does not support HTTP/2 properly.` and `* nghttp2 shuts down connection with error 1: PROTOCOL_ERROR`, and Curl writes neither.

## Acceptance criteria

- [x] Measured against curl 8.24.0, several runs each: the server answers at once on connect, after the preface, after HEADERS, and closes or resets after its answer; with `--http2-prior-knowledge`, and with `--http2` where the HTTP/2 framing is reached. Exit code, error text and `-v` lines are the same, or Notes say which run differs and why.
- [x] Fake-connection tests pin the early answer and the early close without real time.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured 2026-12-28 on Windows, `-sS -v`, Record-CurlExchange.ps1, 5 runs each, curl 8.24.0 against Curl (win-x64, not AOT). `--http2` reaches HTTP/2 framing at an HTTP/1.1 server only behind a `101` (over TLS, ALPN picks http/1.1), so it was measured as h2c.

| The server answers `400` ... | then | curl 8.24.0 | Curl before | Curl now |
|---|---|---|---|---|
| on connect | closes | 16 | 55 | 16 |
| on connect | resets | 16 | 55 | **55** |
| on connect | reads on | 16 | 16 | 16 |
| after the preface | closes | 16 | 56 or 16 | 16 |
| after the preface | resets | 16 x3, 55, 56 | 55 or 56 | 16 |
| after HEADERS | closes or resets | 16 | 16 | 16 |
| nothing, on connect | closes | 56 | 55 | 56 |
| nothing, on connect | resets | 55 or 56 | 55 | 55 |
| `101` then `400` | closes | 16 | 56 | 16 |
| `101` then `400` | resets | **56** | 56 | 16 |

Cause: the answer was already here when a later write failed, or the write itself drew a reset that dropped the unread answer (Windows). Fix, in `Http2Session`: on a plain socket the connection is read before the first write, and the preface and first HEADERS go in one write; a failed preface or HEADERS write no longer ends the transfer while received bytes are there to read; the two `-v` lines are reported. An end of the stream found by that early read is not kept, so a write to a closed peer still gives its reset (56). The early read is made only with a `SocketHandle` and no TLS: a read ahead over TLS would come before 0-RTT data, and fakes on no socket answer what was written. It ends when the peer closes, or with the connection; a cancelled transfer stops waiting for it.

Where runs differ:

- Answered on connect, then reset: curl 16, Curl 55. The reset drops the answer on Windows unless it has been read already; curl reads sooner than this non-AOT build did. Unchanged from before; a race.
- `101`, `400`, reset: curl 56 (`Recv failure`), Curl 16 with the answer's own lines. curl's preface write draws the reset before it reads the leftover; not copied.
- Nothing said, then closed: same exit and error; curl also writes `Failed receiving HTTP2 data: 56(...)`, `Send failure` lines and `left intact`, Curl `closing connection #0`.
- Preface-then-reset and nothing-then-reset are races in curl itself.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 37b7db1f 9a763fef c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52453454490 passed
