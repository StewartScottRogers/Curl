---
id: BL-7619
title: Exit 23 when a CONNECT reply cannot be written to a closed -D output
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7619 — Exit 23 when a CONNECT reply cannot be written to a closed -D output

## Goal

A CONNECT reply that cannot be written to `-D` ends the transfer with curl 8.24.0's exit code 23, at the point where curl ends it.

## Context

Found by lane 4 during BL-7613; the measurements are in its Notes. With stdout closed under `-D -`, curl exits 23 as the first line of the reply arrives. Curl exits 28 when the reply then stalls, and 2 ("The pipe is being closed.") when the reply is complete. With `-i` both give 28 for the stalled reply.

## Acceptance criteria

- [ ] curl 8.24.0 is measured on Windows and Linux for a complete, a refused and a stalled reply, with `-D -`, `-i` and `-D` to a file that cannot be written, and Curl's exit code, text and end are the same.
- [ ] Unit tests pin each case.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: a01f3090 e40fbcb0 c271975f efc6e1b7.
