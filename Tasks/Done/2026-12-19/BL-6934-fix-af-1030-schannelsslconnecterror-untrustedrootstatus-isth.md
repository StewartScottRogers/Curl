---
id: BL-6934
title: Fix AF-1030: SchannelSslConnectError_UntrustedRootStatus_IsTheMeasuredExit60Line never checks exit 60
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/SchannelUntrustedRootHandshakeMappingTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6934 — Fix AF-1030: SchannelSslConnectError_UntrustedRootStatus_IsTheMeasuredExit60Line never checks exit 60

## Goal

The defect the audit office reported as AF-1030 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1030 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitTests/SchannelUntrustedRootHandshakeMappingTests.cs:21`

Location: `Transfer/Networking/Curl.Networking.UnitTests/SchannelUntrustedRootHandshakeMappingTests.cs:21`

The test's only assertion compares the text TlsFailureMessages.SchannelSslConnectError returns. Nothing in the body or any helper it calls checks 60 (CurlExitCode.PeerFailedVerification). The function it calls builds the SSL-connect-error message, and the exit code it is reported under is never checked.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/SchannelUntrustedRootHandshakeMappingTests.cs -Pattern 'PeerFailedVerification' -SimpleMatch
```

- Expected: A match: the test asserts exit 60 (PeerFailedVerification) next to the line text.
- Actual: No match: the test asserts only the message string.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

The test now also asserts `SchannelSslConnectExitCode` is `CurlExitCode.PeerFailedVerification` and that its value is 60, next to the message line. Proved by hand: with `TlsFailureMessages.SchannelSslConnectExitCode` changed so the untrusted-root message no longer maps to exit 60, the test failed (actual: SslConnectError); the change was reverted. Production code is unchanged, so no Measure-CodeQuality run applies. Curl.Networking.UnitTests fast tests: 5924 passed, 0 failed, 34 skipped.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Test now asserts exit 60 next to the message; mutation proven
