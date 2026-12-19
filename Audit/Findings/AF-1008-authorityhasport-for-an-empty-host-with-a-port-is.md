---
id: AF-1008
title: AuthorityHasPort for an empty host with a port is untested
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Curl.Engine.UnitLibrary/UrlHandleParts.cs:AuthorityHasPort-gt:surviving-mutant
reproduction: mutation Curl.Engine.UnitLibrary/UrlHandleParts.cs:154:>
task: BL-6358
tasks: BL-6358
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-19
closed-how: mechanical
closed-by: 2026-12-19_0307.md
---
# AF-1008 - AuthorityHasPort for an empty host with a port is untested

## Summary

Low finding from the quality auditor at `Curl.Engine.UnitLibrary/UrlHandleParts.cs:154`: AuthorityHasPort for an empty host with a port is untested.

## Evidence

Location: `Curl.Engine.UnitLibrary/UrlHandleParts.cs:154`

'return colon > 0 && colon < hostAndPort.Length - 1;' mutated to 'colon >= 0' survived. A colon at index 0 needs an empty host, which CurlUrl allows under AllowEmptyHost (CurlUrl.TryParseAllowingEmptyHost). For such a URL with the scheme's default port, the Port getter ('!url.IsDefaultPort || AuthorityHasPort(url) ? url.Port : null') answers differently, and no test pins it.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Curl.Engine.UnitLibrary/UrlHandleParts.cs:154:> -Member AuthorityHasPort -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: outcome killed
- Actual: outcome survived

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | Ran the -Site command (UrlHandleParts.cs:154:>, -Member AuthorityHasPort): the mutant at line 154 was killed. Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-04: filed proposed.
- 2026-12-19: accepted -> closed. Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
