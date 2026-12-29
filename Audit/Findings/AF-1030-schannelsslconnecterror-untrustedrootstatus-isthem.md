---
id: AF-1030
title: SchannelSslConnectError_UntrustedRootStatus_IsTheMeasuredExit60Line never checks exit 60
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
key: quality:Transfer/Networking/Curl.Networking.UnitTests/SchannelUntrustedRootHandshakeMappingTests.cs:SchannelSslConnectError_UntrustedRootStatus_IsTheMeasuredExit60Line:name-lies
reproduction: none
task: BL-6934
tasks: BL-6934
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: reliable-reaudit
closed-by: 2026-12-28_1510.md
---
# AF-1030 - SchannelSslConnectError_UntrustedRootStatus_IsTheMeasuredExit60Line never checks exit 60

## Summary

High finding from the quality auditor at `Transfer/Networking/Curl.Networking.UnitTests/SchannelUntrustedRootHandshakeMappingTests.cs:21`: SchannelSslConnectError_UntrustedRootStatus_IsTheMeasuredExit60Line never checks exit 60. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitTests/SchannelUntrustedRootHandshakeMappingTests.cs:21`

The test's only assertion compares the text TlsFailureMessages.SchannelSslConnectError returns. Nothing in the body or any helper it calls checks 60 (CurlExitCode.PeerFailedVerification). The function it calls builds the SSL-connect-error message, and the exit code it is reported under is never checked.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/SchannelUntrustedRootHandshakeMappingTests.cs -Pattern 'PeerFailedVerification' -SimpleMatch
```

- Expected: A match: the test asserts exit 60 (PeerFailedVerification) next to the line text.
- Actual: No match: the test asserts only the message string.

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | The test now asserts PeerFailedVerification and 60.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
