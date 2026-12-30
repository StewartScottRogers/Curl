---
id: BL-7632
title: Drop the line a CONNECT reply was cut in the middle of folding, as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs]
requirement: none
created: 2026-12-29
completed: 2026-12-30
---
# BL-7632 — Drop the line a CONNECT reply was cut in the middle of folding, as curl does

## Goal

A CONNECT reply the proxy closes in the middle of a folded continuation line writes and counts what curl 8.24.0 does.

## Context

Found beside BL-7626, measured with curl 8.24.0 on Windows and Linux: for `HTTP/1.1 200 OK\r\nX: a\r\n b` and a close, curl ends with exit 56, `-D` holds the status line only and `%{size_header} %{num_headers}` is `17 0`; Curl also writes `X: a` and gives `23 1`. Curl holds a line back until the next one shows it is not folded. Without the ` b`, both write `X: a`. See `HttpProxyTunnel.GivenUpReply` and `StartOfFoldedLine`. A stall until `--connect-timeout` and a `CONNECT response too large` line were not measured; BL-7606 works on the stall.

## Acceptance criteria

- [x] A close in the middle of a continuation of a field, and of the status line, is measured with curl 8.24.0 on Windows and Linux, and Curl's exit code, `-D` output, write-outs and stderr are the same; a unit test pins each.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Commit: the `fix(networking): BL-7632` commit. Cause: `HttpProxyTunnel.GivenUpReply` kept every ended line; curl 8.24.0 still holds the line an unfinished continuation folds onto. No ADR.
- Measured 2026-12-29, curl 8.24.0 official Windows build and `curlimages/curl:8.24.0`, `-sS -v -p -D -`: closes inside a field's, a second field's, a challenge's and the status line's continuations (blank only, CR, second continuation too), after an ended continuation, and a line that grows past `CONNECT response too large` in a continuation. Windows and Linux agree. Curl on Windows now gives the same exit code, stdout and `-v` reply and error lines in all of them; Curl's Linux build was not run.
- A `--connect-timeout` stall was already right (BL-7606).
- Two differences seen beside it are filed as their own tasks: the total-size limit, and a reset after the first line.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 763f3b7e c271975f efc6e1b7.
- 2026-12-30: Doing -> Done. CI run 52703436527 passed
