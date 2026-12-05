---
id: AF-1005
title: Folding a blank line followed by a more-indented line in a YAML folded scalar is untested
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs:FoldedBreak-and:surviving-mutant
reproduction: mutation Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs:210:&&
task: BL-6355
tasks: BL-6355
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1005 - Folding a blank line followed by a more-indented line in a YAML folded scalar is untested

## Summary

Medium finding from the quality auditor at `Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs:210`: Folding a blank line followed by a more-indented line in a YAML folded scalar is untested.

## Evidence

Location: `Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs:210`

': body[at].Length == 0 && IsFoldable(body.Skip(at).First(line => line.Length > 0)) ? string.Empty : "\n"' mutated '&&' to '||' survived. For a text line, a blank line and then a more-indented line, the original keeps the line break and the mutant folds it to nothing, so the JSON the description turns into differs and no test catches it.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs:210:&& -Member FoldedBreak -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: outcome killed
- Actual: outcome survived

## Re-audits

## Log

- 2026-12-04: filed proposed.
