---
id: BL-7516
title: Word -v as curl does for a redirect followed during the wait for 100 Continue
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.UploadReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestBodySending.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7516 — Word -v as curl does for a redirect followed during the wait for 100 Continue

## Goal

`-v` has curl 8.24.0's lines when `-L` follows a redirect that arrives while the request body is still held for `100 Continue`.

## Context

Found by session lane 3 on 2026-12-27 during BL-7440. Measured with curl 8.24.0 on Windows and Linux with an 8 MB `--data-binary`. After the `302` or `307` status line curl writes `close instead of sending 8000000 more bytes`, over HTTP/1.1 and HTTP/2; Curl does not write it. Over HTTP/1.1 with `Connection: close` Curl also writes `we are done reading and this is set to close, stop send` and `abort upload` after the response, and curl does not. With 1999 bytes curl leaves out the `close instead of sending` line (HTTP/2). That curl then hangs over HTTP/2 is a recorded defect of curl (`Documentation/Known-Upstream-Curl-Defects.md`), not to be copied.

## Acceptance criteria

- [x] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Fixed by session lane 3 on 2026-12-28 in 465f010b99; ADR-0392 and ADR-1928 are amended. curl decides about the held body when it reads the first `Location` header that it follows, not at the status line.

Measured with curl 8.24.0 on Windows and Linux, `-L` and a 3xx with a `Location` during the wait:

- 2000 bytes or more left, or an unknown length: only `close instead of sending N more bytes` or `close instead of sending unknown amount of more bytes`, just before the first `Location`, with and without `Connection: close`.
- Less left: `HTTP error before end of send, stop sending` and `abort upload`; no line when the connection closes anyway.
- Without a `Location`, or with an empty one: as without `-L`.
- `Need to rewind upload for next request` for a body already sent also comes just before `Location`, and not at all without one.
- HTTP/2 with an explicit `Expect: 100-continue`: the same line. curl then waits until `-m` (recorded defect); Curl follows the redirect.

32 of 34 cases give the same output in both programs. In the other two (`Transfer-Encoding: chunked` kept for the `GET` after the redirect) the test server fails when head and body arrive together, as curl sends them; Curl sends them apart and gets the answer.

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
- 2026-12-28: Doing -> Done. CI run 52302227845 passed
