---
id: BL-7440
title: Word -v as curl does for an HTTP/2 401 during the wait for 100 Continue
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-7428]
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.UploadReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestBodySending.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7440 — Word -v as curl does for an HTTP/2 401 during the wait for 100 Continue

## Goal

`-v` has curl 8.24.0's lines when an HTTP/2 body still held for `100 Continue` is given up because its 401 is answered with a second request.

## Context

Found by session lane 3 on 2026-12-27 during BL-7436. Measured on Windows and Linux with curl 8.24.0, `-sSv --http2-prior-knowledge --anyauth -u u:p -HExpect:100-continue --expect100-timeout 9 --data-binary @<8 MB>`, against a loopback HTTP/2 server that
answers 401 with a Digest challenge during the wait. After the head's last header curl writes `close instead of sending N more bytes`, `HTTP error before end of send, stop sending`, `abort upload`, `Ignoring the response-body` and `setting size while ignoring`.
Curl writes `Need to rewind upload for next request` and `Ignoring the response-body`. Both send the second request on the same connection. Over HTTP/1.1 Curl has curl's lines (BL-6481).

## Acceptance criteria

- [x] Curl's `-v` lines for that 401 are curl's, measured against curl 8.24.0 on Windows and Linux, with 2000 bytes or more and with fewer; HTTP/3 is measured too.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured with curl 8.24.0 on Windows (LibreSSL) and Linux, both the same, against a loopback server that answers during the wait, `--anyauth -u u:p` with `-HExpect:100-continue`:

- HTTP/2 401, 2000 bytes or more (`--data-binary`, `-T`, `-T -`): after the last header `close instead of sending N more bytes` (`unknown amount of more bytes` for `-T -`), `HTTP error before end of send, stop sending`, `abort upload`, `Ignoring the response-body`, `setting size while ignoring`; then the empty line and the second request on the same connection.
- Fewer than 2000 bytes: the same without the `close instead of sending` and the `setting size while ignoring` lines. There is no `Need to rewind upload for next request`: nothing of the body was read.
- HTTP/3: the same lines, after which curl 8.24.0 never sends the second request (exit 28 at `-m`). A redirect `-L` follows during the wait over HTTP/2 hangs in the same way. Both are in `Documentation/Known-Upstream-Curl-Defects.md`; Curl sends the next request.
- A 401 that is not retried (`-u` alone) keeps the lines it had.

Left open: a redirect `-L` follows during the wait (HTTP/1.1 and HTTP/2). curl writes `close instead of sending N more bytes` there and Curl does not; over HTTP/1.1 Curl also writes two lines that curl does not.

Test: `Http2UploadGivenUpVerboseTests.ExecuteAsync_ChallengeDuringTheContinueWait_StopsTheUploadBeforeItIsRead`.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: e000228e 40307d67 c271975f.
- 2026-12-27: Doing -> Done. CI run 52219299301 passed
