---
id: BL-7325
title: End an upload whose TLS write is held up when an alert, a bad record or a response after a HelloRequest arrives
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientStream.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls12RecordLayer.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7325 — End an upload whose TLS write is held up when an alert, a bad record or a response after a HelloRequest arrives

## Goal

An upload whose TLS write is held up, because the server has stopped reading, ends when the server's alert, a bad record or a response after a
HelloRequest arrives, as curl 8.24.0's does.

## Context

Measured on 2026-12-24 by session lane 6 on Linux, over loopback: `curl -sS -k --tls-max 1.2 -m 12 -T <64 MB file> https://127.0.0.1:<port>/` against a
throwaway TLS 1.2 server that reads the request head, reads nothing more, waits 1.5 s, sends the bytes below and keeps the connection open.
curl 8.24.0 is `i81b4u/byo-curl:8.24.0-2026121601` (OpenSSL 4.1.1); Curl is the build at 7f86bdd64f.

| The server sends | curl 8.24.0 | Curl |
| --- | --- | --- |
| a fatal `internal_error` alert | exit 56 in 1 s, `OpenSSL SSL_read: ... tlsv1 alert internal error` | exit 28 when `-m` ends it |
| a record that does not decrypt | exit 56 in 2 s | exit 28 when `-m` ends it |
| a HelloRequest, then a 413 response | exit 0 with the 413's body in 2 s | exit 28 when `-m` ends it |
| a 413 response alone | exit 0 with the 413's body in 2 s | the same |

Without `-m` Curl waits for as long as the server keeps the connection open.

Read in the code, not proved: `Tls12ClientStream.RenegotiateAsync` waits for `writesAllowed`, and `Tls12RecordLayer.SendAlertAsync` for `writeLock`, which the held
write keeps. The server's own alert needs neither, so there the read has probably failed and the HTTP upload goes on waiting for its write
(`HttpRequestBodyWriter`). TLS 1.3, HTTP/2 uploads and other protocols were not measured.

## Acceptance criteria

- [x] Curl ends as curl 8.24.0 does, with its exit code and message, in the first three rows above; except the words for a record that does not decrypt, which hold for every read and are BL-7360.
- [x] The first two rows are measured over TLS 1.3 too, and Curl does what curl does there, with the same exception.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Found after this task was closed (2026-12-24, session lane 3): the result above holds only for a server that answers without sending a `100 Continue` first. After a `100 Continue`, a 413, a 200 or a close still left Curl waiting; that is BL-7363.

- Fixed in 6ad44c73d6. Three causes. In both record layers a read that met a bad record waited, to send its alert, for the write that could not end. In `Tls12ClientStream` a read that met a HelloRequest waited for that write
  before renegotiating. And `HttpContinueWaitConnection` stopped a held-up write only for a status of 300 or above. Now a fatal alert is not sent while a write is under way, a renegotiation waits while the read goes on, and an
  HTTP/1.x upload past its `Expect` wait also stops when the connection ends unanswered or TLS fails on it.
- Measured on Linux with the built Curl after the last code change, as in the table above but for TLS 1.3 and a plain close too, with curl's default `Expect`:

  | The server sends | curl 8.24.0 | Curl before | Curl now |
  | --- | --- | --- | --- |
  | a fatal alert, TLS 1.2 and TLS 1.3 | 56, `tlsv1 alert internal error` | 28 | 56, the same words but for OpenSSL's version |
  | a record that does not decrypt, TLS 1.2 and TLS 1.3 | 56 | 28 | 56, other words (below) |
  | a HelloRequest, then a 413; then an alert | 0 with its body; 56 | 28 | 0 with its body; 56 |
  | a close with nothing sent, TLS 1.2 and TLS 1.3 | 52 | 28 | 52 |
  | a 413 alone, TLS 1.2 and TLS 1.3 | 0 with its body | 0 with its body | 0 with its body |

- Criteria 1 and 2, left open for one part: the words for a record that does not decrypt. curl 8.24.0 with OpenSSL 4.1.1 says `cipher operation failed` (TLS 1.2) or `bad decrypt` (TLS 1.3); Curl says `decryption failed or bad
  record mac`, which ADR-1664 took from OpenSSL 3.5.5. That holds for any read, not only during an upload. It is BL-7360. Everything else in both criteria is met.
- Criterion 3: `Tls12ClientStreamHeldUpWriteTests`, `BadRecord_WhileAWriteIsHeldUp_FailsTheReadWithoutSendingTheAlert` in `Tls13ClientStreamUnhelpfulServerTests` and
  `SendUnlessStoppedAsync_ConnectionEndsUnansweredDuringTheWrite_CancelsItAndSendsNoMore` in `HttpContinueWaitConnectionTests`. All pass on Windows; the Tls tests were run on Linux too.
- Criterion 4: 100% line and branch coverage and no failing member in Curl.Tls and Curl.Original.Protocol.Http.
- Without `Expect` an upload still hangs in these cases, even for a plain 413, because nothing reads the response while the body is written. That is BL-7361.
- **Closing, 2026-12-24.** Decided by Claude (coordinator) under Stewart's delegation: criteria 1 and 2 are restated to name the words for a record that does not decrypt as BL-7360's. CI run 51718986965 on `ba272acbe3`, which holds the fix, passed on Windows and Linux with the quality gates. Two earlier attempts of run 51715306773 failed on Windows on one timing test each (BL-7364 has the FTP one), neither of which runs the changed code.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: ad28c05b dcd7c151 47f88e4b c271975f.
- 2026-12-24: Doing -> Backlog. criteria 1 and 2 are restated with the exception BL-7360 covers; claiming it again to close it
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5ec366fc 57e2b7a8 47f88e4b c271975f.
- 2026-12-24: Doing -> Done. CI run 51718986965 passed
