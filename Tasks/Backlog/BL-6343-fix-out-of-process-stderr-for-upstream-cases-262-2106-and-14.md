---
id: BL-6343
title: Fix out-of-process stderr for upstream cases 262, 2106 and 1416
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary/HttpChunkedDecoder.cs, Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs, Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-03
completed:
---
# BL-6343 — Fix out-of-process stderr for upstream cases 262, 2106 and 1416

## Goal

Upstream cases 262, 2106 and 1416 pass out of process as well as in process: curl.exe's stderr for exits 8, 8 and 56 matches what curl 8.23.0 writes.

## Context

The gap run 2026-12-03_1618 (target curl 8.23.0) reports these three as "was match; in-process and out-of-process differ" on Windows, Linux and macOS. The reference exits 8 (test262, binary zero in a response header; `Nul byte in header`), 8 (test2106, NUL byte in a chunked trailer) and 56 (test1416, overflowed chunk size). In process they match, so the difference is in the text the out-of-process curl.exe writes to stderr (the `curl: (N) ...` line and any verbose-free diagnostics), not in the exit code. Related open gap findings: GF-0012 (`Gap/Findings/GF-0012-*.md`, malformed response heads; it names test262, test2106 and test1416) and GF-0102 (curl 8.23.0 changed-behaviour items; names test2106).

Start by reproducing: run `CURL_UPSTREAM_CASE=<n>` with the manual runner (`--filter "TestCategory=Manual"` on Curl.Conformance.UnitTests) and the gap measurer's out-of-process run (`Gap/Tools/Measure-UpstreamCases.cs`, read-only for the factory), and diff the stderr bytes against the reference curl. The text probably comes from `Curl.Original.Protocol.Http.UnitLibrary` (`HttpResponseHeadReader`, `HttpChunkedDecoder`; the `touches` here are a first guess) or from how `Curl.Console` writes the error line (`CurlCommandRunner.ErrorOutput.cs`, `CurlCommandRunner.StandardError.cs`, `CurlCommandRunner.ErrorLineFormat.cs`). Widen `touches` by moving the task to Backlog and editing it if the cause is elsewhere. If the cause is in `Gap/`, stop: that is an audit path and interactive only.

## Acceptance criteria

- [ ] The cause of each of the three differences is named in Notes, with the stderr bytes Curl wrote and the bytes reference curl wrote.
- [ ] Cases 262, 2106 and 1416 pass in process and out of process (manual runner and the gap measurer's out-of-process run on the clean commit).
- [ ] A focused unit test per fix in the fixed library's own `.UnitTests` project, no network (ADR-0482).
- [ ] `dotnet build -warnaserror` of the changed project is clean and the fast tests (`--filter "TestCategory!=Integration"`) of the changed library's `.UnitTests` are green.
- [ ] `Measure-CodeQuality.ps1 -Library <changed library>` shows 0 members outside a gate (100% line and branch coverage, complexity of at most 10 per method including async, CRAP of at most 30).
- [ ] Tests are platform-neutral (pass on Windows, Linux and macOS).

## Notes

## Log

- 2026-12-03: Created.
