---
id: AF-1063
title: README says Integration tests run on every pull request; a pull request from a branch in this repository skips them
auditor: truthfulness
severity: Low
status: closed
reason: Re-audit 2026-12-30_1323.md: a second consecutive re-audit by its own auditor found the reproduction no longer reproduces (2026-12-28_1510.md, 2026-12-30_1323.md).
key: truthfulness:README.md:IntegrationTests:false-statement
reproduction: none
task: BL-6967
tasks: BL-6967
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-30
closed-how: consecutive
closed-by: 2026-12-28_1510.md, 2026-12-30_1323.md
---
# AF-1063 - README says Integration tests run on every pull request; a pull request from a branch in this repository skips them

## Summary

Low finding from the truthfulness auditor at `README.md:116`: README says Integration tests run on every pull request; a pull request from a branch in this repository skips them. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `README.md:116`

README.md:115-117: 'The tests marked TestCategory("Integration") ... run in CI on Windows, Linux and macOS, on every push and pull request, in their own Integration tests workflow'. .github/workflows/integration.yml:113: the integration job's 'if' includes 'github.event.pull_request.head.repo.full_name != github.repository' (ADR-1657), so a pull request from a branch in this repository (audit, gap, the shift-end pin) runs none of them. Only fork pull requests and pushes run them.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path README.md -Pattern 'every push and pull request'; Select-String -Path .github/workflows/integration.yml -SimpleMatch 'github.event.pull_request.head.repo.full_name != github.repository'
```

- Expected: README says a pull request from a branch in this repository runs no Integration job (its push run tests the head commit).
- Actual: README.md:116 '... on every push and pull request ...'; integration.yml:113 skips the job on such pull requests.

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | README.md has no 'every push and pull request'. Lines 115-119 say the Integration tests run on a pull request from a fork and that a pull request from a branch in this repository runs no Integration job, which matches the condition at integration.yml:114.
- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | The phrase 'every push and pull request' is gone. README.md:117-120 now describes fork pull requests and says a same-repository pull request runs no Integration job, which agrees with the workflow condition at line 114.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: a second consecutive re-audit by its own auditor found the reproduction no longer reproduces (2026-12-28_1510.md, 2026-12-30_1323.md).
