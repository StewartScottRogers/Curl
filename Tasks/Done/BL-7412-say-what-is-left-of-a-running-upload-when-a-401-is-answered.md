---
id: BL-7412
title: Say what is left of a running upload when a 401 is answered with a resend
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.UploadReports.cs]
requirement: none
created: 2026-12-26
completed: 2026-12-27
---
# BL-7412 — Say what is left of a running upload when a 401 is answered with a resend

## Goal

`-v` has curl 8.24.0's lines when an HTTP/1.1 upload under way is given up because its `401` or `407` is answered with a second request.

## Context

Found by session lane 3 on 2026-12-26 during BL-7410. Measured on Windows with curl 8.24.0 and Curl: `curl -sSv -HExpect: --anyauth -u u:p -T <8 MB file> http://127.0.0.1:<port>/`, against a server that stops reading after 1 MB and answers `401`
with a Digest challenge and `Content-Length: 4`. Both resend the whole body on a new connection and exit 0. After the head's last header curl writes

```
* Need to rewind upload for next request
* close instead of sending 6689386 more bytes
* Keep sending data to get tossed away
```

and Curl writes only the first line. When the `401` has `Connection: close`, curl leaves out the `close instead of sending` line but keeps the third. libcurl 8.24.0 writes the same on Linux. `ReportHeldUploadAbandonedForAuthRetry` in
`HttpProtocolHandler.UploadReports.cs` already writes the line for a body still held for `100 Continue`, with the limit of 2000 bytes and the `NTLM send, ` and `NEGOTIATE send, ` prefixes.

## Acceptance criteria

- [x] Curl's `-v` lines for that `401`, kept open and closing, are curl 8.24.0's, for `-T` and `--data-binary`.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins them (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Session lane 3, 2026-12-27. Measured with curl 8.24.0 on Windows and Linux and with Curl (native build on Windows) against a loopback server that reads 1 MB of an 8 MB body, answers and stops reading. curl's lines after the head's last header:
  - kept open: `Need to rewind upload for next request`, `close instead of sending N more bytes`, `Keep sending data to get tossed away`; a chunked body (`-T -` or the header) has `unknown amount of` for N, and a 401 that offers Negotiate has
    `NEGOTIATE send, ` in front of `close`.
  - `Connection: close`: the first and the third line.
  - fewer than 2000 bytes left (3000 bytes at `--limit-rate 1000`): the first and the third line; curl then sends the rest and stays on the connection.
- Curl now writes the same for `-T`, `--data-binary`, `-T -`, a chunked `-T`, Negotiate, a 407 of a proxy, and after a wait for `100 Continue` that ran out. All thirteen of these cases are the same on Windows. On Linux too, except where the server reads on after its
  answer: there the outcome is a race that Curl can lose for a body as small as 8 MB, and it then sends the whole body first.
- On Linux `-T -` ends with exit 65 for both, but curl writes `Issue another request to this URL` after `rewind of client reader 'cr-in' failed: 65`, and Curl before `seek callback returned error 2`. It was so before.
- Full run on 2026-12-27: Http 3670 tests and the nine consumer suites passed, format clean, Http at 100% lines and branches with no failing member.
- Not changed: with fewer than 2000 bytes left in a write held up, Curl still closes the connection, where curl sends them. With `--limit-rate` Curl sees the answer only after the body (BL-7435). HTTP/2 has two of its lines (BL-7436).

## Log

- 2026-12-26: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: d453b591 c87e639f c271975f.
- 2026-12-27: Doing -> Done. CI run 52090115721 passed
