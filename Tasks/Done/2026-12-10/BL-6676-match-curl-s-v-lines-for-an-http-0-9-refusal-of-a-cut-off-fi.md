---
id: BL-6676
title: Match curl's -v lines for an HTTP/0.9 refusal of a cut-off first line and after a 1xx head (STD-396 follow-up)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd396FollowUpTests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6676 — Match curl's -v lines for an HTTP/0.9 refusal of a cut-off first line and after a 1xx head (STD-396 follow-up)

## Goal

`-v` writes the same lines as curl 8.23.0 in the two HTTP/0.9-refusal cases BL-6628 (STD-396) left open.

## Context

Follow-up to BL-6628 (fitness finding STD-396, review 2026-12-10T1200), which made a refused whole first line print `* Received HTTP/0.9 when not allowed`, `< <line>` and `* Invalid response header` before exit 1. Its lane measured (curl 8.22.0 debug through `Record-CurlExchange.ps1`; re-measure with 8.23.0 before pinning) two cases still different:

1. A first line cut off before its newline (server closes): real curl prints `< HELLO` with no newline and no `* Invalid response header`; Curl prints none of the lines.
2. An HTTP/0.9 refusal after a 1xx interim head: real curl writes `* Invalid status line`, then the line, then `* Invalid response header`; Curl does not.

Start in `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs`; see `FitnessStd396Tests.cs`.

## Acceptance criteria

- [x] Both cases' `-v` output matches curl 8.23.0's, measured with `Record-CurlExchange.ps1`, and the exit code is unchanged.
- [x] A focused unit test in `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd396FollowUpTests.cs` pins both, and `FitnessStd396Tests` stays green.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: a refusal of a first line cut off before its line feed threw from the line reader with nothing reported, and after a 1xx head neither whole nor cut lines were reported.
Fix: HttpResponseHeadReader reports the refusal (`* Received HTTP/0.9 when not allowed`, or `* Invalid status line` after a 1xx head), the bytes as `< ` with no line ending when cut off, and `* Invalid response header` only for a whole line; exit codes unchanged.
Test: FitnessStd396FollowUpTests.cs (3 cases); FitnessStd396Tests stays green.
Measured: System32 curl 8.23.0 through Record-CurlExchange.ps1 -Curl: HELLO cut -> refusal then `< HELLO` no newline, exit 1; 100 Continue then HELLO CRLF -> Invalid status line, `< HELLO`, Invalid response header, exit 8; cut -> Invalid status line, `< HELLO`, exit 8.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 6233f7c8 90f60ccd efc6e1b7.
- 2026-12-10: Doing -> Done. Report the HTTP/0.9 refusal lines for a cut-off line and after a 1xx head under -v
