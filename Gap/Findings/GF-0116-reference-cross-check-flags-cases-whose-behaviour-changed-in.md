---
id: GF-0116
title: Reference cross-check flags cases whose behaviour changed in curl 8.23.0, because the Windows reference curl is 8.22.0 and still behaves the old way
area: behaviour
platform: windows
key: behaviour:cross-check-reference-lacks-target-release-changes
severity: Critical
status: closed
scope: target
introduced-in:
opened: 2026-12-03_1440
closed: 2026-12-06_1744
regression: true
items: [behaviour:test1041, behaviour:test1877, behaviour:test2429, behaviour:test2918, behaviour:test319, behaviour:test33, behaviour:test1691, behaviour:test1692, behaviour:test2582]
touches: [Curl.Conformance.UnitLibrary, Curl.Conformance.UnitTests]
task: BL-6333
tasks: [BL-6333]
---
# GF-0116 - Reference cross-check flags cases whose behaviour changed in curl 8.23.0, because the Windows reference curl is 8.22.0 and still behaves the old way

## Summary

Curl differs from upstream curl in behaviour: Reference cross-check flags cases whose behaviour changed in curl 8.23.0, because the Windows reference curl is 8.22.0 and still behaves the old way.

## Evidence

Actual: test1041 'exit code 43, reference 0'; test1877 'request differs at byte 118'; test2429 'exit code 0, reference -1073741819'; test2918 'exit code 0, reference 18'; test319 'exit code 0, reference 18'; test33 'exit code 43, reference 0'. Each matches upstream 8.23.0's case and the 8.22.0 reference does not: test33 ('HTTP PUT rejects upload resume', -T file -C 50) and test1041 (-C -) expect <errorcode> 43, and Curl exits 43 'curl: (43) HTTP upload cannot be resumed' while the reference uploads and exits 0; test319 and test2918 (--raw with Transfer-Encoding and Content-Length, 'Ignore content-length with Transfer-Encoding') expect exit 0, Curl exits 0 and the reference exits 18 'end of response with 4328 bytes missing'; test2429 (netrc file with only comments) expects exit 0, Curl exits 0 and the debug-built reference crashes with exit -1073741819 (access violation); test1877 ('verify no credentials present in redirect URL after redirect') - Curl's stdout has 'REDIRECT_URL=http://127.0.0.1:18990/18770002', the reference's 'REDIRECT_URL=http://netrcuser:netrcSECRET123@127.0.0.1:18990/18770002'. Every one also differs first in User-Agent curl/8.22.0 against curl/8.23.0. Reference: & "$env:ProgramFiles\Git\ucrt64\bin\curl.exe" -V prints 'curl 8.22.0 (x86_64-w64-mingw32) libcurl/8.22.0 Schannel ...' with 'this libcurl is Debug-enabled'; the run's own gap.log says 'Reference: docs' (no 8.23.0 reference found), yet Measure-ReferenceCrossCheck.ps1 still ran with Get-GapReferenceCurlPath's default, this 8.22.0 binary. Before the cross-check, the in-process harness passed every one of these cases (work-windows/behaviour-unchecked.json: gap 0). Reproduce: Get-Content C:\curl-crosscheck\recorded\33\curl\exitcode.txt, C:\curl-crosscheck\recorded\33\reference\exitcode.txt

## Suggestion

No change to Curl's product code: Curl already does what upstream 8.23.0's case asks (the in-process harness passed it), and Curl.Conformance.UnitLibrary's UpstreamCaseRunner.CurlVersion already pins 8.23.0. The fix is office work, done interactively in Gap/Tools: have Measure-GapAreas.ps1 skip Measure-ReferenceCrossCheck.ps1, or have the cross-check refuse to run, when the reference's curl -V version is not the targeted version (the run already knows this: it fell back to 'docs'), or point CURL_GAP_REFERENCE_CURL at an 8.23.0 Schannel build as run 2026-12-02_1655 did. The next run with an 8.23.0 reference, or with no cross-check, re-measures these items as match.

## Measurements

- 2026-12-03_1440: 6 of 6 items are gaps.
- 2026-12-03_1618: 0 of 6 items are gaps.
- 2026-12-03_1909: 0 of 6 items are gaps.
- 2026-12-03_2150: 0 of 6 items are gaps.
- 2026-12-06_1618: 9 of 9 items are gaps.
- 2026-12-06_1744: 0 of 9 items are gaps.
- 2026-12-11_1627: 0 of 9 items are gaps.
- 2026-12-11_1826: 0 of 9 items are gaps.
- 2026-12-16_1923: 0 of 9 items are gaps.
- 2026-12-17_1320: 0 of 9 items are gaps.
- 2026-12-18_1134: 0 of 9 items are gaps.
- 2026-12-18_2049: 0 of 9 items are gaps.
- 2026-12-28_2044: 0 of 9 items are gaps.
- 2026-12-31_0906: 0 of 9 items are gaps.

## Log

- 2026-12-03_1440: Opened by gap-behaviour.
- 2026-12-03_1554: Filed BL-6333.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Added behaviour:test1691, behaviour:test1692, behaviour:test2582 from gap-behaviour.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured behaviour:test1041, behaviour:test1877, behaviour:test2429, behaviour:test2918, behaviour:test319, behaviour:test33, behaviour:test1691, behaviour:test1692, behaviour:test2582 as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
