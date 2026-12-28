---
id: BL-7527
title: End a slow -T - upload with exit 55 when its reused connection has died
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ConnectionReuse.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7527 — End a slow -T - upload with exit 55 when its reused connection has died

## Goal

`-T -` from a slow pipe on a kept-alive connection that dies ends as it does in curl 8.24.0.

## Context

Found by session lane 3 on 2026-12-28 during BL-7499. Measured with curl 8.24.0 on Windows and Linux with `-H Expect:` and a server that closes or resets at its second request. When a later piece of the pipe comes after a wait, curl's write fails first: exit 55 `Send failure: ...`, no retry, `%{size_upload}` 8 or 11. Curl notices the end while it waits: exit 65 `seek callback returned error 2`, `%{size_upload}` 0. `-T .` gives 65 in both, but `%{size_upload}` is 8 or 11 in curl and 0 in Curl. That curl on Windows sends only the rest of a pipe is a recorded defect (`Documentation/Known-Upstream-Curl-Defects.md`), not to be copied.

## Acceptance criteria

- [ ] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
