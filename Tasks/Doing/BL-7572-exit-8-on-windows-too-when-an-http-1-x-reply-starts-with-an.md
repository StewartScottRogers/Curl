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
completed:
---
# BL-7572 — Exit 8 on Windows too when an HTTP/1.x reply starts with an HTTP/2 status line

## Goal

On Windows a plain HTTP reply that starts with an HTTP/2 or HTTP/3 status line ends with the exit code and message of the official curl 8.24.0 build.

## Context

Found while checking the truthfulness finding `truthfulness:Documentation/Planning/Decisions/ADR-0788-http2-status-line-over-http1-refused-on-every-platform.md:http2-status-line-on-windows:stale-adr` (audit 20261228-151006, BL-7571): the record says exit 8 and the code gives 1.

Measured by lane 4 on Windows with a local server that answers `HTTP/2 200 OK` or `HTTP/2 101`: the official curl 8.24.0 exits 8, `Version mismatch`, with no option, with `--http2` and with `--http1.1`. Curl exits 1, except 8 with `--http2`. The System32 curl 8.23.0, which has no HTTP2, exits 1.

The cause is `HttpResponseHeadReader.IsWithoutHttp2` (CGR-201, BL-3730), which copies a curl built without HTTP/2. Curl has HTTP/2 on Windows (ADR-0871), and since ADR-1641 the reference is 8.24.0, whose official Windows build has it too; ADR-1659 decided the same question for alt-svc that way.

## Acceptance criteria

- [ ] Measured against curl 8.24.0 with `HTTP/2 200 OK`, `HTTP/2 101` and an HTTP/3 status line, with no option, `--http2` and `--http1.1`: Curl gives the same exit code, message and output on Windows.
- [ ] The Windows special case and what only it uses are removed; Cgr201Tests and the row in HttpResponseHeadReaderTests pin the new answer on every platform.
- [ ] An ADR records the change and names CGR-201; ADR-0788 is true again and points to it.
- [ ] The upstream test cases that touch this (test471, test1704) still pass.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: ef690334 aea15148 5fef9d39 376c4aa8 c271975f efc6e1b7.
