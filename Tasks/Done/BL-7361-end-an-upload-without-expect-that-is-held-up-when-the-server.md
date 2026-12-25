---
id: BL-7361
title: End an upload without Expect that is held up when the server answers or its TLS fails
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7361 — End an upload without Expect that is held up when the server answers or its TLS fails

## Goal

An upload sent without `Expect: 100-continue` ends as curl 8.24.0's does when the server stops reading and then answers, sends an alert or closes.

## Context

Left over from BL-7325, which fixed the same for an upload that waited for `100 Continue` first. Measured by session lane 3 on 2026-12-24 on Linux against a server on the same computer that reads the head, stops reading, and then sends what the
row says: `curl -sS -k -m 12 -H Expect: -T <64 MB file> https://127.0.0.1:<port>/` over TLS 1.2 and TLS 1.3. curl 8.24.0 is `i81b4u/byo-curl:8.24.0-2026121601`.

| The server sends | curl 8.24.0 | Curl |
| --- | --- | --- |
| a 413 response | exit 0 with its body in 1 s | exit 28 when `-m` ends it |
| a fatal `internal_error` alert | exit 56 in 1 s | exit 28 |
| a record that does not decrypt | exit 56 in 1 s | exit 28 |
| a close, with nothing sent | exit 52 in 1 s | exit 28 |
| a HelloRequest, then a 413 or an alert (TLS 1.2) | exit 0 or 56 in 2 s | exit 28 |

Without `-m` Curl waits for as long as the server keeps the connection open. Read in the code: nothing reads the response while a body without the `Expect` wait is written, so the fault is not in TLS; plain HTTP was not measured.

## Acceptance criteria

- [x] Curl ends as curl 8.24.0 does, with its exit code, in each row above.
- [x] The 413 and the close are measured over plain HTTP too, and Curl does what curl does there.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Pushed as `145449f15e`, ADR-1928. An HTTP/1.x body sent without waiting for `100 Continue` was written with nothing reading the response. A write that does not complete at once is now raced against the response's status line: 300 or above,
  the connection's end or a TLS failure stops the upload. A write the socket takes at once starts no read. The code is `HttpEarlyResponseConnection.SendUnlessStoppedAsync` and `HttpRequestBodyWriter.WriteToConnectionAsync`.
- Built Curl after the last code change against curl 8.24.0 on Linux, the command of Context, all twelve cases of BL-7325 with and without `Expect`: every exit code and body equals curl's. The words are curl's but for OpenSSL's version, and
  for a record that does not decrypt (BL-7360).
- Plain HTTP, `-m 10 --http1.1 -H Expect:`, a 64 MB body from `-T file`, `--data-binary @file` and `-T -`; the server stops reading and answers a second later. Curl's column is `-T file` on Linux and Windows; the other two bodies
  gave the same on Linux, and the resets after a 413 were measured on Linux only:

  | The server sends | curl 8.24.0, Linux and Windows | Curl before, Linux | Curl now, Linux and Windows |
  | --- | --- | --- | --- |
  | a 413, keeping the connection open or closing it, its body at once or a second later | 0 with the body | 0 with the body, see below | 0 with the body |
  | a `100 Continue`, then a 413 | 0 with the body | 28 | 0 with the body |
  | a 302 | 0 | 28 | 0 |
  | a close, also inside the status line | 52 | 28 | 52 |
  | a 413, then a reset | 0 with the body | not measured | 0 with the body |

  Before the change a 413 to `-T file` could already end well: a read of the file still pending was raced against the response (ADR-0688). For `-T -` see BL-7363's rows too.
- HTTP/2 differs and is BL-7362. A 2xx, a line that is no status line and a reset with nothing sent also differ and are BL-7363, which has since measured that with the default `Expect` a `100 Continue` and then a 413, a 200 or a close still leaves Curl waiting. `-v` leaves out curl's `abort upload after having sent N bytes` after a close with nothing sent.
- Windows over TLS, which the task does not ask for: the same exit codes as curl 8.24.0's LibreSSL build, except that a HelloRequest before the 413 or the alert still ends with exit 28, with `Expect` too. The Schannel build that comes with
  Windows, curl 8.23.0, ends every one of the twelve cases with exit 28, so nothing was filed.
- 16 of the 19 new cases of `HttpRequestBodyWriterHeldUpWriteTests` failed before the change. All pass now, on Windows and on Linux.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5a72a7b9 4a8d9688 47f88e4b c271975f.
- 2026-12-24: Doing -> Done. CI run 51739098664 passed
