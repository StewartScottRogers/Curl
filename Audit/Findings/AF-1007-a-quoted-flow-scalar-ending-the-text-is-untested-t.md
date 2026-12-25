---
id: AF-1007
title: A quoted flow scalar ending the text is untested; the error for an unclosed flow collection can change
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs:FlowScalar-le:surviving-mutant
reproduction: mutation Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs:272:<=
task: BL-6357
tasks: BL-6357
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-19
closed-how: mechanical
closed-by: 2026-12-19_0307.md
---
# AF-1007 - A quoted flow scalar ending the text is untested; the error for an unclosed flow collection can change

## Summary

Low finding from the quality auditor at `Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs:272`: A quoted flow scalar ending the text is untested; the error for an unclosed flow collection can change.

## Evidence

Location: `Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs:272`

'return at <= text.Length ? text[start..at] : throw new FormatException("a quoted scalar is not closed");' mutated to '<' survived. When the closing quote is the last character (for example an unclosed '["a"'), the mutant reports 'a quoted scalar is not closed' instead of 'a flow collection entry is not followed by , or ]'.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs:272:<= -Member FlowScalar -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: outcome killed
- Actual: outcome survived

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | Ran the -Site command (OpenApiYaml.cs:272:<=, -Member FlowScalar): the mutant at line 272 was killed. Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-04: filed proposed.
- 2026-12-19: accepted -> closed. Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
