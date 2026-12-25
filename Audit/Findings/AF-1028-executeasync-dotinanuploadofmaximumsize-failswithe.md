---
id: AF-1028
title: ExecuteAsync_DotInAnUploadOfMaximumSize_FailsWithExit120AfterDataAndSendsNoQuit asserts exit 100, not the 120 its name states
auditor: quality
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/SmtpProtocolHandlerSendFailureTests.cs:ExecuteAsync_DotInAnUploadOfMaximumSize_FailsWithExit120AfterDataAndSendsNoQuit:name-lies
reproduction: none
task: BL-6932
tasks: BL-6932
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1028 - ExecuteAsync_DotInAnUploadOfMaximumSize_FailsWithExit120AfterDataAndSendsNoQuit asserts exit 100, not the 120 its name states

## Summary

High finding from the quality auditor at `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/SmtpProtocolHandlerSendFailureTests.cs:328`: ExecuteAsync_DotInAnUploadOfMaximumSize_FailsWithExit120AfterDataAndSendsNoQuit asserts exit 100, not the 120 its name states. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/SmtpProtocolHandlerSendFailureTests.cs:328`

The name states exit 120, but the body asserts Assert.AreEqual(CurlExitCode.TooLarge, run.Result.ExitCode). CurlExitCode.TooLarge is 100. Either the name or the asserted code is wrong, and no assertion checks 120.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/SmtpProtocolHandlerSendFailureTests.cs -Pattern 'CurlExitCode.TooLarge, run.Result.ExitCode' -SimpleMatch
```

- Expected: The name and the asserted exit code state the same number.
- Actual: The test is named ...FailsWithExit120... and asserts CurlExitCode.TooLarge (100).

## Re-audits

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
