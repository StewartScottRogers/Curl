---
id: BL-7662
title: Fix AF-1120: The test that TLS providers carry this computer's policy checks only that one is present
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/WindowsTlsPolicyTests.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7662 — Fix AF-1120: The test that TLS providers carry this computer's policy checks only that one is present

## Goal

The defect the audit office reported as AF-1120 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1120 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitTests/WindowsTlsPolicyTests.cs:181`

Location: `Transfer/Networking/Curl.Networking.UnitTests/WindowsTlsPolicyTests.cs:181`

Both assertions are `Assert.IsNotNull(... .WindowsPolicy!.CipherSuites)`. A provider holding an empty or default policy instead of the one read from this computer would pass, although the name says whose policy it is.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/WindowsTlsPolicyTests.cs -Pattern 'PublicConstructors_OnWindows_CarryThisComputersPolicy' -Context 0,5
```

- Expected: The policy is compared with the one read from this computer.
- Actual: Two IsNotNull checks.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Commit 94ffc6115d. The test now asserts both providers hold the very WindowsTlsPolicy.ForBuild(true) instance, and that it is not None. Networking unit tests 8567 passed, 39 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
