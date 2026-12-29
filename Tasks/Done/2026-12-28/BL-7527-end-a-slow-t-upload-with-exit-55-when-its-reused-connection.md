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
completed: 2026-12-28
---
# BL-7527 — End a slow -T - upload with exit 55 when its reused connection has died

## Goal

`-T -` from a slow pipe on a kept-alive connection that dies ends as it does in curl 8.24.0.

## Context

Found by session lane 3 on 2026-12-28 during BL-7499. Measured with curl 8.24.0 on Windows and Linux with `-H Expect:` and a server that closes or resets at its second request. When a later piece of the pipe comes after a wait, curl's write fails first: exit 55 `Send failure: ...`, no retry, `%{size_upload}` 8 or 11. Curl notices the end while it waits: exit 65 `seek callback returned error 2`, `%{size_upload}` 0. `-T .` gives 65 in both, but `%{size_upload}` is 8 or 11 in curl and 0 in Curl. That curl on Windows sends only the rest of a pipe is a recorded defect (`Documentation/Known-Upstream-Curl-Defects.md`), not to be copied.

## Acceptance criteria

- [x] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Fixed by session lane 3 on 2026-12-28 in f4096978d3; ADR-2021. Curl looked at the connection while it waited for the pipe, and curl does not: `-T -` blocks it. Now a piped `-T -` upload that waited meets the end in its next write, as `IRewindableUpload.BlocksWhileRead` says.

Measured with curl 8.24.0 on Windows and Linux, `-H Expect:`, a server that closes or resets 0 s or 1.5 s after the request head:

- Reused connection, a piece before the wait: exit 55, `%{size_upload}` 8, not sent again. Curl does the same.
- Reused connection, no piece before the wait: 65 on Linux, in Curl too. On Windows curl sends the request again without the piece it read and ends with 0 or 52: the recorded defect. Curl gives 65 there, so no piped data is lost silently.
- New connection: 55 for a later piece or end, 52 (Windows after a reset: 56) when the first piece or the end comes after the wait. Curl does the same.
- `-T .` does not block: 65 on a reused connection, 52 or 56 on a new one, as before.

Left as they are, because only a server on the same computer that ends the connection at once shows them: `%{size_upload}` 0 instead of 8 for `-T .`, and on Linux after an immediate reset 56 or 55 instead of 52 for a pipe without an early piece. With an end 1.5 s later both programs agree.

This also settles BL-7448 (Backlog), which describes the same difference.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
- 2026-12-28: Doing -> Done. CI run 52302227845 passed
