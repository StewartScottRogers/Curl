---
id: BL-7679
title: Fix AF-1137: FR-020 says the DICT greeting is CLIENT libcurl 8.22.0, but the code sends 8.24.0
priority: High
assignee: Claude
pipeline: docs
depends-on: []
touches: [Documentation/Product/Requirements.md]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7679 — Fix AF-1137: FR-020 says the DICT greeting is CLIENT libcurl 8.22.0, but the code sends 8.24.0

## Goal

The defect the audit office reported as AF-1137 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1137 (High, truthfulness auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Documentation/Product/Requirements.md:68`

Location: `Documentation/Product/Requirements.md:68`

FR-020 states that a dict:// transfer sends `CLIENT libcurl 8.22.0\r\n` and is 'Built'. DictRequest.cs:37 holds `public const string ClientLine = "CLIENT libcurl 8.24.0";`, so the bytes sent differ from the requirement.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Documentation/Product/Requirements.md,Original/Protocols/Dict/Curl.Original.Protocol.Dict.UnitLibrary/DictRequest.cs -Pattern 'CLIENT libcurl 8'
```

- Expected: The requirement and the ClientLine constant name the same version.
- Actual: Requirements.md:68 says 8.22.0 and DictRequest.cs:37 says 8.24.0.

The finding closes only when a later re-audit by the truthfulness auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Commit a7ff48603d. Cause: the version moved to 8.24.0 without FR-020 or the ClientLine doc comment. Both corrected (the comment, outside touches, said the same stale version). Dict unit tests 165 passed, 4 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
