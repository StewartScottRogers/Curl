---
id: BL-7572
title: Exit 8 on Windows too when an HTTP/1.x reply starts with an HTTP/2 status line
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpStatusLine.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7572 — Exit 8 on Windows too when an HTTP/1.x reply starts with an HTTP/2 status line

## Goal

On Windows a plain HTTP reply that starts with an HTTP/2 or HTTP/3 status line ends with the exit code and message of the official curl 8.24.0 build.

## Context

Found while checking the truthfulness finding `truthfulness:Documentation/Planning/Decisions/ADR-0788-http2-status-line-over-http1-refused-on-every-platform.md:http2-status-line-on-windows:stale-adr` (audit 20261228-151006, BL-7571): the record says exit 8 and the code gives 1.

Measured by lane 4 on Windows with a local server that answers `HTTP/2 200 OK` or `HTTP/2 101`: the official curl 8.24.0 exits 8, `Version mismatch`, with no option, with `--http2` and with `--http1.1`. Curl exits 1, except 8 with `--http2`. The System32 curl 8.23.0, which has no HTTP2, exits 1.

The cause is `HttpResponseHeadReader.IsWithoutHttp2` (CGR-201, BL-3730), which copies a curl built without HTTP/2. Curl has HTTP/2 on Windows (ADR-0871), and since ADR-1641 the reference is 8.24.0, whose official Windows build has it too; ADR-1659 decided the same question for alt-svc that way.

## Acceptance criteria

- [x] Measured against curl 8.24.0 with `HTTP/2 200 OK`, `HTTP/2 101` and an HTTP/3 status line, with no option, `--http2` and `--http1.1`: Curl gives the same exit code, message and output on Windows.
- [x] The Windows special case and what only it uses are removed; Cgr201Tests and the row in HttpResponseHeadReaderTests pin the new answer on every platform.
- [x] An ADR records the change and names CGR-201; ADR-0788 is true again and points to it.
- [x] The upstream test cases that touch this (test471, test1704) still pass.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed by session lane 3 on 2026-12-28 in 8503d65d0c (ADR-2030; ADR-0788 points to it).

- Measured with curl 8.24.0 on Windows (official build) and Linux (`i81b4u/byo-curl:8.24.0-2026121601`): 20 replies, each with no option, `--http2`, `--http1.1` and `--http1.0`. `HTTP/2 ddd ` is exit 8, `Version mismatch (from HTTP/1 to HTTP/2)`. `HTTP/3 ddd ` is exit 8 too, `(from HTTP/1 to HTTP/3)`; Curl gave exit 1 for it on every platform, so that changed as well.
- Curl after the fix: exit code, output, `-w` values, requests and the compared `-v` lines equal curl's in 72 of 72 cases without a proxy, on both platforms. Left out of the comparison: the lines about connecting and the User-Agent.
- Removed: `HttpResponseHeadReader.IsWithoutHttp2` and its field, and the two `Unsupported HTTP version (N.0)` messages.
- test471 and test1704 pass. GitHub's whole CI run 52442051539 passed, quality gates included.
- After the last rebase 117 of 118 test projects passed. `ExecuteAsync_TimeLimitPassesWhileTheEndOfDataReplyIsAwaited_ExitsTimeoutWasReachedKeepingThe354` (SMTP, not touched here) failed once: its real limit of 100 ms can pass before the dialogue gets that far. The project then passed 6 times out of 6.
- Difference left (`Curl.Networking`, older than this task): when a proxy answers CONNECT with an `HTTP/2` or `HTTP/3` status line, both end with exit 8, `Invalid response header`, but with `-i` curl writes that line to stdout and counts it in `%{size_header}` (15); Curl writes nothing and gives 0.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: ef690334 aea15148 5fef9d39 376c4aa8 c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52445629545 passed
