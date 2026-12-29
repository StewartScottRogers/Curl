---
id: AF-1012
title: Receive_ClientWithoutH3_ClosesWithTheTlsAlert only checks that the client failed somehow
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
key: quality:Curl.Conformance.Http3Server.UnitTests/Http3ServerConnectionTests.cs:Receive_ClientWithoutH3_ClosesWithTheTlsAlert:weak-assertion
reproduction: none
task: BL-6362
tasks: BL-6362
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-28
closed-how: reliable-reaudit
closed-by: 2026-12-28_1510.md
---
# AF-1012 - Receive_ClientWithoutH3_ClosesWithTheTlsAlert only checks that the client failed somehow

## Summary

Low finding from the quality auditor at `Curl.Conformance.Http3Server.UnitTests/Http3ServerConnectionTests.cs:240`: Receive_ClientWithoutH3_ClosesWithTheTlsAlert only checks that the client failed somehow.

## Evidence

Location: `Curl.Conformance.Http3Server.UnitTests/Http3ServerConnectionTests.cs:240`

The server alert is checked exactly ('Assert.AreEqual(TlsAlertDescription.NoApplicationProtocol, server.TlsFailure!.Alert);'), but on the client side, where the alert is received, only 'Assert.IsNotNull(client.Failure);' (line 249). A client that fails for any other reason, or receives a different alert, still passes.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Curl.Conformance.Http3Server.UnitTests/Http3ServerConnectionTests.cs -SimpleMatch -Pattern 'Assert.IsNotNull(client.Failure)'
```

- Expected: an exact check of the client's failure or alert
- Actual: line 249: Assert.IsNotNull(client.Failure);

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | Ran Select-String -SimpleMatch 'Assert.IsNotNull(client.Failure)' on the nested Conformance/Http3Server Http3ServerConnectionTests.cs: 0 matches. The test now asserts NoApplicationProtocol, IsClosed, the error code and the message exactly.
- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | Ran the reproduction: no match. Lines 249-250 now assert the exact CryptoError plus NoApplicationProtocol code.

## Log

- 2026-12-04: filed proposed.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
