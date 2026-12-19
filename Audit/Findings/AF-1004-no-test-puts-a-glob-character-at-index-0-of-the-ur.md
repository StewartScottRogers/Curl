---
id: AF-1004
title: No test puts a glob character at index 0 of the URL, so --globoff can be lost there
auditor: quality
severity: Medium
status: closed
reason: Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Curl.Extension.OpenApi.UnitLibrary/OpenApiRequest.cs:Assemble-ge:surviving-mutant
reproduction: mutation Curl.Extension.OpenApi.UnitLibrary/OpenApiRequest.cs:57:>=
task: BL-6354
tasks: BL-6354
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-19
closed-how: mechanical
closed-by: 2026-12-19_0307.md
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

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | Ran the -Site command (OpenApiRequest.cs:57:>=, -Member Assemble): the mutant at line 57 was killed. Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-04: filed proposed.
- 2026-12-19: accepted -> closed. Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
