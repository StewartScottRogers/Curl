---
id: BL-6774
title: -w %{header_json} escapes bytes that are not UTF-8 as \u00XX
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/WriteOutJson.cs, CommandLine/Output/Curl.Output.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6774 - -w %{header_json} escapes bytes that are not UTF-8 as \u00XX

## Goal

JSON header output prints a header byte that is not valid UTF-8 as a \u00XX escape, so test1671 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `tool_writeout_json: escape bytes that are not UTF-8 [47]`.

Measured: test1671 (changed) serves `X-Latin1: abc\xE9`, `X-Utf8: abc\xC3\xA9`, `X-Cut: abc\xC3` and a 60000-byte `X-Large`. Upstream prints `"x-latin1":["abc\u00e9"]`, `"x-utf8":["abc\xC3\xA9"]` (valid UTF-8 stays raw), `"x-cut":["abc\u00c3"]` and `"x-large":["small","xxxx..."]`; Curl prints the raw byte `\xE9` for x-latin1 (stdout line 8).

## Acceptance criteria

- [x] test1671 passes.
- [x] Case 1671 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Added WriteOutJson.QuoteBytes (curl 8.24.0 jsonescape/utf8len): header names and values keep valid UTF-8 sequences and escape other bytes from 0x80 as \u00XX. The 8.22.0 test Cgr021Tests pinned raw bytes; updated to 8.24.0. Measure-CodeQuality full run is blocked by a Libcurl.UnitTests failure (CurlVersionTests, curl -V text 'x86_64-w64-mingw32' vs 'Windows'), not from this change; Curl.Output.UnitLibrary measured from its own tests: 100/100, 0 failing.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 87ef195d 8dea676d 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. WriteOutJson.QuoteBytes escapes non-UTF-8 bytes; test1671 passes
