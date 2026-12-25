---
id: BL-6766
title: --data-urlencode and --url-query keep the field name when the file, stdin or value is empty
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/UrlEncodedContent.cs, CommandLine/Cli/Curl.Cli.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6766 - --data-urlencode and --url-query keep the field name when the file, stdin or value is empty

## Goal

`name@emptyfile`, `name@-` with empty stdin and `name=` produce `name=` in the body or query, so test1015 and test1624 pass.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `tool_getparam: preserve field names for empty URL-encoded files [76]`.

Measured: test1015 (changed) with `--data-urlencode "file@EMPTYFILE" --data-urlencode stdin@- --data-urlencode literal=` must send `...&file=&stdin=&literal=&v_alue=...` (Content-Length 141); Curl drops the names (`&&&literal=`, 130). test1624 does the same for `--url-query "file@EMPTYFILE" --url-query stdin@- --url-query literal= --url-query after=2`: the request is `GET /1624?token=secret&file=&stdin=&literal=&after=2`; Curl sends `?token=secret&&&literal=&after=2`.

## Acceptance criteria

- [x] test1015 and test1624 pass.
- [x] Cases 1015 and 1624 are added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

UrlEncodeValue in CommandLineOptionTable.cs no longer empties the piece when the @file (or @-) content is empty: it always writes 
ame= plus the escaped content, so 
ame@emptyfile gives 
ame=; an unnamed empty piece stays empty. Cases 1015 and 1624 added to the ratchet. Measure-CodeQuality run on Curl.Cli.UnitLibrary.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 671861c0 dc65806d 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. Empty @file/@- content keeps name=; 1015 and 1624 ratcheted
