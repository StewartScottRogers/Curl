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
completed:
---
# BL-6770 - --libcurl output lets the caller free the header list given to curl_mime_headers

## Goal

The C program --libcurl writes for -F with headers= passes owner 0 to curl_mime_headers and then frees the list, so test1404 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `curl_mime_headers(): fix ownership handling [403]`, which changed the generated code in `tests/data/data1404.c`.

Measured: test1404 (its expected file data1404.c changed) fails at line 42: upstream writes `  curl_mime_headers(part2, slist1, 0);` followed by `  curl_slist_free_all(slist1);`; Curl writes `  curl_mime_headers(part2, slist1, 1);` and no free.

## Acceptance criteria

- [ ] test1404 passes; the generated source has `curl_mime_headers(part2, slist1, 0);` then `curl_slist_free_all(slist1);` for every part with `headers=`.
- [ ] Case 1404 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [ ] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 5391f0ea 24d7884f 095c3e65 b1ad44ec.
