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
completed:
---
# BL-7516 — Word -v as curl does for a redirect followed during the wait for 100 Continue

## Goal

`-v` has curl 8.24.0's lines when `-L` follows a redirect that arrives while the request body is still held for `100 Continue`.

## Context

Found by session lane 3 on 2026-12-27 during BL-7440. Measured with curl 8.24.0 on Windows and Linux with an 8 MB `--data-binary`. After the `302` or `307` status line curl writes `close instead of sending 8000000 more bytes`, over HTTP/1.1 and HTTP/2; Curl does not write it. Over HTTP/1.1 with `Connection: close` Curl also writes `we are done reading and this is set to close, stop send` and `abort upload` after the response, and curl does not. With 1999 bytes curl leaves out the `close instead of sending` line (HTTP/2). That curl then hangs over HTTP/2 is a recorded defect of curl (`Documentation/Known-Upstream-Curl-Defects.md`), not to be copied.

## Acceptance criteria

- [ ] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
