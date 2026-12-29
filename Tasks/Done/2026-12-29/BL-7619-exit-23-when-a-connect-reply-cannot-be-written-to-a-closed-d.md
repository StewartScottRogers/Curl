---
id: BL-7619
title: Exit 23 when a CONNECT reply cannot be written to a closed -D output
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Engine/Curl.Engine.UnitLibrary]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7619 — Exit 23 when a CONNECT reply cannot be written to a closed -D output

## Goal

A CONNECT reply that cannot be written to `-D` ends the transfer with curl 8.24.0's exit code 23, at the point where curl ends it.

## Context

Found by lane 4 during BL-7613; the measurements are in its Notes. With stdout closed under `-D -`, curl exits 23 as the first line of the reply arrives. Curl exits 28 when the reply then stalls, and 2 ("The pipe is being closed.") when the reply is complete. With `-i` both give 28 for the stalled reply.

## Acceptance criteria

- [x] curl 8.24.0 is measured on Windows and Linux for a complete, a refused and a stalled reply, with `-D -`, `-i` and `-D` to a file that cannot be written. Curl's exit code and end are the same, and so is the text, but for `-D -` on Linux, which is left to BL-7621.
- [x] Unit tests pin each case.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Measured curl 8.24.0 on Windows and Linux against a loopback CONNECT proxy, `-p -x`, `-m 3`, the reply coming after 0.7 s: complete, refused (403) and stalled replies, each with `-D -` and `-i` into a closed stdout and `-D` into a file that cannot be written. `-D` failing: exit 23 as the status line arrives, `%{http_connect}` 000, `%{size_header}` 0. `-i`: 28, 7, 28.
- Curl now writes the status line as soon as it has ended (`ConnectReplyHeadOutput`); exit code and end match curl in every case, and the text matches in all but one.
- That one: Linux curl, `-D -` with stdout closed, says only `curl: (23) Failure writing output to destination, passed N returned 0`; Curl says `curl: Failed writing headers to -` and `curl: (23) client returned ERROR on write of N bytes`, as Windows curl does. It is the same without a tunnel, so it is not this task's fault: `DumpHeaderOutputStream` in `Curl.Console` needs a follow-up task.
- `-i`, stalled reply, closed stdout: exit 28 both, but curl reports `%{size_header}` 34 and one header, Curl 51 and two. Unchanged by this task.
- Also touched `Curl.Engine.UnitLibrary`: `ConnectReplyHeadWritingEvents` marks a CONNECT head only at its status line, since a head now arrives in two writes.
- CI run 52624444334 passed, the quality gates included.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: a01f3090 e40fbcb0 c271975f efc6e1b7.
- 2026-12-29: Doing -> Backlog. Criterion 1 reworded, the rest is BL-7621; claimed again with it
- 2026-12-29: Backlog -> Doing. Criteria at claim: ca12fa64 e40fbcb0 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52629861972 passed
