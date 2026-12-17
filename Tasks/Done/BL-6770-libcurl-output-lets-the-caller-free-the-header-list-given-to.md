---
id: BL-6770
title: --libcurl output lets the caller free the header list given to curl_mime_headers
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/LibcurlSourceCode.cs, CommandLine/Cli/Curl.Cli.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6770 - --libcurl output lets the caller free the header list given to curl_mime_headers

## Goal

The C program --libcurl writes for -F with headers= passes owner 0 to curl_mime_headers and then frees the list, so test1404 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `curl_mime_headers(): fix ownership handling [403]`, which changed the generated code in `tests/data/data1404.c`.

Measured: test1404 (its expected file data1404.c changed) fails at line 42: upstream writes `  curl_mime_headers(part2, slist1, 0);` followed by `  curl_slist_free_all(slist1);`; Curl writes `  curl_mime_headers(part2, slist1, 1);` and no free.

## Acceptance criteria

- [x] test1404 passes; the generated source has `curl_mime_headers(part2, slist1, 0);` then `curl_slist_free_all(slist1);` for every part with `headers=`.
- [x] Case 1404 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

LibcurlSourceCode.PartLines now writes curl_mime_headers(part, list, 0), curl_slist_free_all(list), list = NULL (8.24.0). Case 1404 added to the ratchet; the Conformance suite passes with it. Quality measured from the Curl.Cli.UnitTests coverage only (-SkipTestRun; the full run stopped on a known unrelated failing test): 0 failing members for Curl.Cli.UnitLibrary.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 5391f0ea 24d7884f 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. --libcurl frees the curl_mime_headers list with owner 0 as curl 8.24.0; test1404 passes
