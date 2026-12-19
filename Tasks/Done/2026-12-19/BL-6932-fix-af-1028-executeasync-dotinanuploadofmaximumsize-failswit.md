---
id: BL-6932
title: Fix AF-1028: ExecuteAsync_DotInAnUploadOfMaximumSize_FailsWithExit120AfterDataAndSendsNoQuit asserts exit 100, not the 120 its name states
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/SmtpProtocolHandlerSendFailureTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6932 — Fix AF-1028: ExecuteAsync_DotInAnUploadOfMaximumSize_FailsWithExit120AfterDataAndSendsNoQuit asserts exit 100, not the 120 its name states

## Goal

The defect the audit office reported as AF-1028 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1028 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/SmtpProtocolHandlerSendFailureTests.cs:328`

Location: `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/SmtpProtocolHandlerSendFailureTests.cs:328`

The name states exit 120, but the body asserts Assert.AreEqual(CurlExitCode.TooLarge, run.Result.ExitCode). CurlExitCode.TooLarge is 100. Either the name or the asserted code is wrong, and no assertion checks 120.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/SmtpProtocolHandlerSendFailureTests.cs -Pattern 'CurlExitCode.TooLarge, run.Result.ExitCode' -SimpleMatch
```

- Expected: The name and the asserted exit code state the same number.
- Actual: The test is named ...FailsWithExit120... and asserts CurlExitCode.TooLarge (100).

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

CurlExitCode.TooLarge is 100 (CURLE_TOO_LARGE), so the name was wrong. Renamed to ...FailsWithExit100..., and the assertion now pins the literal 100. Proof by hand: changing SmtpMailTransaction line 100 to ReadError made the test fail ("expected TooLarge, actual ReadError"); reverted. Smtp.UnitTests fast: 513 passed, 9 skipped, 0 failed. No production code changed.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Test renamed to Exit100 (TooLarge is 100) and asserts the literal; mutation of the exit code made it fail.
