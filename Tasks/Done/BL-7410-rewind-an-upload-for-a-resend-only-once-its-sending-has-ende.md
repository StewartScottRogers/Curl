---
id: BL-7410
title: Rewind an upload for a resend only once its sending has ended, under CURLOPT_KEEP_SENDING_ON_ERROR
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.Retry.cs]
requirement: none
created: 2026-12-26
completed: 2026-12-26
---
# BL-7410 — Rewind an upload for a resend only once its sending has ended, under CURLOPT_KEEP_SENDING_ON_ERROR

## Goal

A response that asks for a resend while `CURLOPT_KEEP_SENDING_ON_ERROR` keeps the body going never disturbs the body still being sent, nor the one sent again.

## Context

Read in the code by session lane 3 on 2026-12-26 during BL-7363, not measured. With that libcurl option a 401 or 407 that arrives while an HTTP/1.x upload is held up is read beside the upload (ADR-1928). `RetryOfAsync` then rewinds a stream body at the head, before `FinishSendingBodyAsync` has ended the sending, so the first request may go on from the start of the body and the resend may begin part way. No command-line option sets it.

## Acceptance criteria

- [x] libcurl 8.24.0 is measured for a 401 answered with Digest during a held-up upload under the option.
- [x] Curl sends the same bytes in both requests, pinned by a focused unit test that is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Measured by session lane 3 on 2026-12-26 with libcurl 8.24.0 on Windows (mingw build) and Linux (OpenSSL build), through `curl_easy_perform` with read and seek callbacks: an 8 MB `PUT`, `CURLAUTH_BASIC | CURLAUTH_DIGEST`, and a
  server that stops reading after 1 MB, answers `401` with a Digest challenge and reads on 0.7 s later. The result is the same with `CURLOPT_KEEP_SENDING_ON_ERROR` on and off: `Need to rewind upload for next request`,
  `close instead of sending N more bytes`, `Keep sending data to get tossed away`, `shutting down connection #0`; then the seek to 0, and the whole body on a second connection. So the first request is given up part way, not sent on.
  A `401` that nothing answers does go on (measured on Windows): `HTTP error before end of send, keep sending`, then all 8 MB and the connection kept.
- The fault was real. `HttpResendDuringUploadTests` failed in both rows before the fix, for a held-up write and for a pending read of the body's source: the bytes of the two requests were not the body's. Now the first request's body is the start
  of the body and the second is the whole body, as libcurl's are, which is how the second criterion is met.
- ADR-1928 has the decision (amendment of 2026-12-26). The two `-v` lines Curl leaves out there, also without the option, are BL-7412's.

## Log

- 2026-12-26: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: c5b745f7 10c005a2 c271975f.
- 2026-12-26: Doing -> Done. CI run 52054087591 passed
