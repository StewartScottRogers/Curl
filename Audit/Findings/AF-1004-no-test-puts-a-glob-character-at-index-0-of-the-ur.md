---
id: AF-1004
title: No test puts a glob character at index 0 of the URL, so --globoff can be lost there
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Curl.Extension.OpenApi.UnitLibrary/OpenApiRequest.cs:Assemble-ge:surviving-mutant
reproduction: mutation Curl.Extension.OpenApi.UnitLibrary/OpenApiRequest.cs:57:>=
task: BL-6354
tasks: BL-6354
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1004 - No test puts a glob character at index 0 of the URL, so --globoff can be lost there

## Summary

Medium finding from the quality auditor at `Curl.Extension.OpenApi.UnitLibrary/OpenApiRequest.cs:57`: No test puts a glob character at index 0 of the URL, so --globoff can be lost there.

## Evidence

Location: `Curl.Extension.OpenApi.UnitLibrary/OpenApiRequest.cs:57`

'arguments.AddRange(url.AsSpan().IndexOfAny("[]{}") >= 0 ? ["--globoff"] : []);' mutated to '> 0' survived. Url() accepts any server URL containing '://', so a server such as '{scheme}://h' starts with '{'. The mutant then leaves out --globoff and curl globs the URL. Arguments_UrlWithGlobCharacters_TurnsGlobbingOff only covers a bracket in the query.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Curl.Extension.OpenApi.UnitLibrary/OpenApiRequest.cs:57:>= -Member Assemble -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: outcome killed
- Actual: outcome survived

## Re-audits

## Log

- 2026-12-04: filed proposed.
