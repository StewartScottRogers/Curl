---
id: AF-1015
title: CLAUDE.md says a numbered preview tag pushes nine packages to nuget.org; release.yml pushes and requires 16
auditor: truthfulness
severity: Medium
status: closed
reason: Re-audit 2026-12-28_1510.md: a second consecutive re-audit by its own auditor found the reproduction no longer reproduces (2026-12-19_0307.md, 2026-12-28_1510.md).
key: truthfulness:CLAUDE.md:nuget-package-count:false-statement
reproduction: none
task: BL-6365
tasks: BL-6365
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-28
closed-how: consecutive
closed-by: 2026-12-19_0307.md, 2026-12-28_1510.md
---
# AF-1015 - CLAUDE.md says a numbered preview tag pushes nine packages to nuget.org; release.yml pushes and requires 16

## Summary

Medium finding from the truthfulness auditor at `CLAUDE.md:94`: CLAUDE.md says a numbered preview tag pushes nine packages to nuget.org; release.yml pushes and requires 16.

## Evidence

Location: `CLAUDE.md:94`

CLAUDE.md line 94: 'It also pushes the tag's nine packages to nuget.org through Trusted Publishing'. .github/workflows/release.yml lines 12-15: 'builds ... the 16 `.nupkg` files (seven Surly.Curl, seven Surly.Curl.Mcp, Surly.Curl.Api and Surly.Libcurl) ... and pushes the 16 `.nupkg` files to nuget.org'. The push step (line 497) fails the job unless exactly 16 are found: `if [ ${#packages[@]} -ne 16 ]; then echo "::error::expected 16 packages ..."; exit 1; fi`. The Surly.Curl tool matrix has seven RIDs (any, win-x64, win-arm64, linux-x64, linux-arm64, osx-x64, osx-arm64). A session checking a tag's publication against CLAUDE.md would expect 9 packages on nuget.org and find 16.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path CLAUDE.md -Pattern 'nine packages'; Select-String -Path .github/workflows/release.yml -Pattern '-ne 16'
```

- Expected: CLAUDE.md states the same count release.yml enforces (16)
- Actual: CLAUDE.md:94: It also pushes the tag's nine packages to nuget.org ... / release.yml:497: if [ ${#packages[@]} -ne 16 ]; then echo "::error::expected 16 packages ...

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | Ran the reproduction: Select-String -Path CLAUDE.md -Pattern 'nine packages' finds nothing. CLAUDE.md now says 'the tag's 16 packages (seven Surly.Curl, seven Surly.Curl.Mcp, Surly.Curl.Api and Surly.Libcurl)'. release.yml:654 still requires '-ne 16', so the two agree.
- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | CLAUDE.md no longer contains 'nine packages'. It says 16 packages (seven Surly.Curl, seven Surly.Curl.Mcp, Surly.Curl.Api and Surly.Libcurl), and release.yml:654 checks for 16.

## Log

- 2026-12-04: filed proposed.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: a second consecutive re-audit by its own auditor found the reproduction no longer reproduces (2026-12-19_0307.md, 2026-12-28_1510.md).
