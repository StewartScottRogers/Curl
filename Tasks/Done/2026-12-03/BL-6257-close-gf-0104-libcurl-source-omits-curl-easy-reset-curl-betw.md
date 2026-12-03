---
id: BL-6257
title: Close GF-0104: --libcurl source omits curl_easy_reset(curl) between --next transfers
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6257 — Close GF-0104: --libcurl source omits curl_easy_reset(curl) between --next transfers

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0104 (--libcurl source omits curl_easy_reset(curl) between --next transfers), so a later gap analysis measures each of `behaviour:test1679`, `behaviour:test1687` as `match`.

## Context

- Finding: GF-0104, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1679`, `behaviour:test1687`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test1687: <verify><file> (test1687.c) differs at byte 1753 (line 46): expected "  curl_easy_reset(curl);\r\n", got "  curl_easy_setopt(curl, CURLOPT_VERBOSE, 1L);\r\n". test1679 differs at byte 1781 (line 44) in the same way. Upstream test1687 is named '--libcurl resets the handle between --next operations'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 1687

Suggestion, copied from the finding:

In Curl.Cli.UnitLibrary/LibcurlSourceCode.cs, make BodyLines write '  curl_easy_reset(curl);' before each transfer's option lines, from the second transfer on (after the previous transfer's 'result = curl_easy_perform(curl);' and its blank line), as curl 8.23.0 does.

## Acceptance criteria

- [x] `behaviour:test1679`: Curl answers what curl 8.23.0 answers, `upstream test1679 passes`, so the item measures `match`.
- [x] `behaviour:test1687`: Curl answers what curl 8.23.0 answers, `upstream test1687 passes`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Generator is Curl.Cli.UnitLibrary/LibcurlSourceCode.cs BodyLines (as the task said). Measured reference curl 8.23.0 (Schannel): `--libcurl f -s URL1 --next -s URL2` and `URL1 URL2` both write a blank line after the first perform, then `  curl_easy_reset(curl);`, then the second transfer's setopts. No option changed, so --ai-help is unaffected. Fix: ResetLinesBefore prepends the reset to every emitted transfer after the first; the PerformedWithNoOptionSet case is left unchanged (still pinned by its 8.22 measurement). Updated 3 multi-transfer tests, added Generate_TwoTransfers_ResetsTheHandleOnlyBeforeTheSecond. Curl.Cli.UnitTests 4611 passed, Curl.Console.UnitTests 3592 passed; Measure-CodeQuality -Library Curl.Cli.UnitLibrary: 0 failing (first attempt had BodyLines at complexity 12, refactored). The two test1679/test1687 criteria stay open until a later gap run re-measures them; the upstream cases themselves were not run here (Gap/ is off limits).

Second pass (criteria 1 and 2): `CURL_UPSTREAM_CASE=1679` and `1687` failed through the harness because both cases `%includetext` `%SRCDIR/data/data1679.c` and `data1687.c`, which Update-UpstreamTestData.ps1 did not vendor, and a file the harness cannot read is included as nothing (expected file empty). Fixed by vendoring both files from the curl-8_23_0 tarball under Curl.Conformance.UnitTests/CurlTestCases/Original/data and adding them to the updater's libcurlFiles list. With the reset in place test1687 then passed; test1679 differed for a real product reason: curl 8.23.0 writes `CURLOPT_SSL_VERIFYPEER, 1L` and `CURLOPT_SSL_VERIFYHOST, 1L` in a transfer that is not --insecure once an earlier transfer of the command line had --insecure or --proxy-insecure (measured with curl 8.23.0: insecure,plain gives 1L,1L in every later plain transfer; plain,insecure gives 0L only in the second; proxy-insecure,plain gives 1L,1L). Added that to LibcurlSourceCode (VerificationAndVersionLines, state carried by BodyLines) with three focused tests in Curl.Cli.UnitTests/LibcurlSourceCodeTests.cs. Both cases pass and are added to PassingUpstreamCases.txt.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 3d28bf2c a14b3236 1fd5de8c 28346828.
- 2026-12-02: Doing -> Done. upstream test1679 and test1687 pass: vendored data1679.c/data1687.c and wrote verification back on after --insecure as curl 8.23.0 does
