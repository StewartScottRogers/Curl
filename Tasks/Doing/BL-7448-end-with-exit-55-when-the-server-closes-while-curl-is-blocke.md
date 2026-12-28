---
id: BL-7448
title: End with exit 55 when the server closes while curl is blocked reading standard input
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpEarlyResponseConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7448 — End with exit 55 when the server closes while curl is blocked reading standard input

## Goal

An HTTP/1.1 upload from standard input whose server ends the connection while the input is awaited ends with the exit code curl 8.24.0 gives.

## Context

Found by session lane 3 on 2026-12-27 during BL-7433. Measured with `-T -` on Windows and Linux and `-T .` on Linux, with and without an `Expect` wait that ran out; the source gives two bytes at once and more after 6 s, and the server closes or resets after 1.5 s.
curl is blocked in the read, meets the end only when it sends the next piece, and fails with exit 55: `Send failure: Broken pipe` on Linux, `Connection was aborted` (closed) or `Connection was reset` (reset) on Windows. Curl gives exit 52, or 56 for a reset on
Windows, as curl does with `-T .` on Windows, where it is not blocked.

Curl did so before BL-7433 too; since then it ends at once instead of after the next input (ADR-1928, last amendment). Matching the exit code means waiting for the input again, for a source that blocks curl. Decide first whether that is wanted: a
source that stays silent keeps curl from ever noticing that the server has gone.

## Acceptance criteria

- [ ] Curl gives curl 8.24.0's exit code in the cases of the Context, measured on Windows and Linux, or an ADR amendment records why it does not.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins the outcome (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: eed73218 b10e1f0a c271975f.
