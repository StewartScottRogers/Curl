---
id: BL-6365
title: Fix AF-1015: CLAUDE.md says a numbered preview tag pushes nine packages to nuget.org; release.yml pushes and requires 16
priority: Normal
assignee: Claude
pipeline: docs
depends-on: []
touches: [CLAUDE.md]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6365 — Fix AF-1015: CLAUDE.md says a numbered preview tag pushes nine packages to nuget.org; release.yml pushes and requires 16

## Goal

The defect the audit office reported as AF-1015 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1015 (Medium, truthfulness auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `CLAUDE.md:94`

Location: `CLAUDE.md:94`

CLAUDE.md line 94: 'It also pushes the tag's nine packages to nuget.org through Trusted Publishing'. .github/workflows/release.yml lines 12-15: 'builds ... the 16 `.nupkg` files (seven Surly.Curl, seven Surly.Curl.Mcp, Surly.Curl.Api and Surly.Libcurl) ... and pushes the 16 `.nupkg` files to nuget.org'. The push step (line 497) fails the job unless exactly 16 are found: `if [ ${#packages[@]} -ne 16 ]; then echo "::error::expected 16 packages ..."; exit 1; fi`. The Surly.Curl tool matrix has seven RIDs (any, win-x64, win-arm64, linux-x64, linux-arm64, osx-x64, osx-arm64). A session checking a tag's publication against CLAUDE.md would expect 9 packages on nuget.org and find 16.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path CLAUDE.md -Pattern 'nine packages'; Select-String -Path .github/workflows/release.yml -Pattern '-ne 16'
```

- Expected: CLAUDE.md states the same count release.yml enforces (16)
- Actual: CLAUDE.md:94: It also pushes the tag's nine packages to nuget.org ... / release.yml:497: if [ ${#packages[@]} -ne 16 ]; then echo "::error::expected 16 packages ...

The finding closes only when a later re-audit by the truthfulness auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Interactive session takes the docs fix Criteria at claim: b49d23ab 9742157d.
- 2026-12-04: CLAUDE.md now says a numbered preview tag pushes 16 packages (seven Surly.Curl, seven Surly.Curl.Mcp, Surly.Curl.Api and Surly.Libcurl), as release.yml enforces; 'nine packages' no longer appears. Docs only: the tree's build and fast tests are green in CI at df43f2b253.
- 2026-12-04: Doing -> Done. Docs corrected; reproduction gives the expected result
