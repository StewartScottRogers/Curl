---
id: BL-6333
title: Close GF-0116: Reference cross-check flags cases whose behaviour changed in curl 8.23.0, because the Windows reference curl is 8.22.0 and still behaves the old way
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitLibrary, Curl.Conformance.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6333 — Close GF-0116: Reference cross-check flags cases whose behaviour changed in curl 8.23.0, because the Windows reference curl is 8.22.0 and still behaves the old way

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0116 (Reference cross-check flags cases whose behaviour changed in curl 8.23.0, because the Windows reference curl is 8.22.0 and still behaves the old way), so a later gap analysis measures each of `behaviour:test1041`, `behaviour:test1877`, `behaviour:test2429`, `behaviour:test2918`, `behaviour:test319`, `behaviour:test33` as `match`.

## Context

- Finding: GF-0116, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Critical. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1041`, `behaviour:test1877`, `behaviour:test2429`, `behaviour:test2918`, `behaviour:test319`, `behaviour:test33`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Actual: test1041 'exit code 43, reference 0'; test1877 'request differs at byte 118'; test2429 'exit code 0, reference -1073741819'; test2918 'exit code 0, reference 18'; test319 'exit code 0, reference 18'; test33 'exit code 43, reference 0'. Each matches upstream 8.23.0's case and the 8.22.0 reference does not: test33 ('HTTP PUT rejects upload resume', -T file -C 50) and test1041 (-C -) expect <errorcode> 43, and Curl exits 43 'curl: (43) HTTP upload cannot be resumed' while the reference uploads and exits 0; test319 and test2918 (--raw with Transfer-Encoding and Content-Length, 'Ignore content-length with Transfer-Encoding') expect exit 0, Curl exits 0 and the reference exits 18 'end of response with 4328 bytes missing'; test2429 (netrc file with only comments) expects exit 0, Curl exits 0 and the debug-built reference crashes with exit -1073741819 (access violation); test1877 ('verify no credentials present in redirect URL after redirect') - Curl's stdout has 'REDIRECT_URL=http://127.0.0.1:18990/18770002', the reference's 'REDIRECT_URL=http://netrcuser:netrcSECRET123@127.0.0.1:18990/18770002'. Every one also differs first in User-Agent curl/8.22.0 against curl/8.23.0. Reference: & "$env:ProgramFiles\Git\ucrt64\bin\curl.exe" -V prints 'curl 8.22.0 (x86_64-w64-mingw32) libcurl/8.22.0 Schannel ...' with 'this libcurl is Debug-enabled'; the run's own gap.log says 'Reference: docs' (no 8.23.0 reference found), yet Measure-ReferenceCrossCheck.ps1 still ran with Get-GapReferenceCurlPath's default, this 8.22.0 binary. Before the cross-check, the in-process harness passed every one of these cases (work-windows/behaviour-unchecked.json: gap 0). Reproduce: Get-Content C:\curl-crosscheck\recorded\33\curl\exitcode.txt, C:\curl-crosscheck\recorded\33\reference\exitcode.txt

Suggestion, copied from the finding:

No change to Curl's product code: Curl already does what upstream 8.23.0's case asks (the in-process harness passed it), and Curl.Conformance.UnitLibrary's UpstreamCaseRunner.CurlVersion already pins 8.23.0. The fix is office work, done interactively in Gap/Tools: have Measure-GapAreas.ps1 skip Measure-ReferenceCrossCheck.ps1, or have the cross-check refuse to run, when the reference's curl -V version is not the targeted version (the run already knows this: it fell back to 'docs'), or point CURL_GAP_REFERENCE_CURL at an 8.23.0 Schannel build as run 2026-12-02_1655 did. The next run with an 8.23.0 reference, or with no cross-check, re-measures these items as match.

## Acceptance criteria

- [x] `behaviour:test1041`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1877`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 70 bytes: REDIRECT_URL=http://netrcuser:netrcSECRET123@127.0.0.1:18990/18770002\x0A`, so the item measures `match`.
- [x] `behaviour:test2429`: Curl answers what curl 8.23.0 answers, `reference curl exits -1073741819; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test2918`: Curl answers what curl 8.23.0 answers, `reference curl exits 18; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test319`: Curl answers what curl 8.23.0 answers, `reference curl exits 18; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test33`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): CURL_GAP_REFERENCE_CURL=C:\Windows\System32\curl.exe (curl 8.23.0 Schannel, the targeted version), Gap/Tools/Measure-UpstreamCases.cs against the 8.23.0 tests/data, ConvertTo-BehaviourMeasurement.ps1, then Measure-ReferenceCrossCheck.ps1 -Measurement ... -WorkDirectory C:\Temp\gapt\xw. All six items (test1041, test1877, test2429, test2918, test319, test33) measure match in process and against the 8.23.0 reference; the earlier gap came from the 8.22.0 Debug reference. No --ai-help change.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 70eb9ee0 13ff4442 3c0a6516 64f2250e cfdc41a7 cafaa216 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
