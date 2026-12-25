---
id: BL-6967
title: Fix AF-1063: README says Integration tests run on every pull request; a pull request from a branch in this repository skips them
priority: Low
assignee: Claude
pipeline: docs
depends-on: []
touches: [README.md]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6967 — Fix AF-1063: README says Integration tests run on every pull request; a pull request from a branch in this repository skips them

## Goal

The defect the audit office reported as AF-1063 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1063 (Low, truthfulness auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `README.md:116`

Location: `README.md:116`

README.md:115-117: 'The tests marked TestCategory("Integration") ... run in CI on Windows, Linux and macOS, on every push and pull request, in their own Integration tests workflow'. .github/workflows/integration.yml:113: the integration job's 'if' includes 'github.event.pull_request.head.repo.full_name != github.repository' (ADR-1657), so a pull request from a branch in this repository (audit, gap, the shift-end pin) runs none of them. Only fork pull requests and pushes run them.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path README.md -Pattern 'every push and pull request'; Select-String -Path .github/workflows/integration.yml -SimpleMatch 'github.event.pull_request.head.repo.full_name != github.repository'
```

- Expected: README says a pull request from a branch in this repository runs no Integration job (its push run tests the head commit).
- Actual: README.md:116 '... on every push and pull request ...'; integration.yml:113 skips the job on such pull requests.

The finding closes only when a later re-audit by the truthfulness auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

README-only change; sampled build and fast tests (Curl.Core) green: 2207 passed, 0 failed.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. README now says a same-repo pull request runs no Integration job
