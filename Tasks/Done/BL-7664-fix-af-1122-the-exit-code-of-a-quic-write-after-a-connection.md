---
id: BL-7664
title: Fix AF-1122: The exit code of a QUIC write after a connection failure is logged but never asserted
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitTests/QuicConnectionTests.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7664 — Fix AF-1122: The exit code of a QUIC write after a connection failure is logged but never asserted

## Goal

The defect the audit office reported as AF-1122 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1122 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Wire/Quic/Curl.Quic.UnitTests/QuicConnectionTests.cs:266`

Location: `Wire/Quic/Curl.Quic.UnitTests/QuicConnectionTests.cs:266`

`Diagnostics.Assert("write after failure exit code", CurlExitCode.RecvError, writeError.ExitCode);` only writes to the test log. The other two values logged this way are each followed by a real Assert.AreEqual; this one is not, so a write that failed with another exit code would pass.

Reproduction, from the finding:

Run from the repository root:

```powershell
@(Select-String -Path Wire/Quic/Curl.Quic.UnitTests/QuicConnectionTests.cs -Pattern '(?<!Diagnostics\.)Assert\.AreEqual\([^;]*writeError\.ExitCode').Count
```

- Expected: 1
- Actual: 0

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Commit 0749befe5b. Added the Assert.AreEqual; the reproduction counts 1. Quic unit tests 563 passed.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
