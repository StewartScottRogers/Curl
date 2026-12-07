---
id: BL-6362
title: Fix AF-1012: Receive_ClientWithoutH3_ClosesWithTheTlsAlert only checks that the client failed somehow
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.Http3Server.UnitTests]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6362 — Fix AF-1012: Receive_ClientWithoutH3_ClosesWithTheTlsAlert only checks that the client failed somehow

## Goal

The defect the audit office reported as AF-1012 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1012 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Curl.Conformance.Http3Server.UnitTests/Http3ServerConnectionTests.cs:240`

Location: `Curl.Conformance.Http3Server.UnitTests/Http3ServerConnectionTests.cs:240`

The server alert is checked exactly ('Assert.AreEqual(TlsAlertDescription.NoApplicationProtocol, server.TlsFailure!.Alert);'), but on the client side, where the alert is received, only 'Assert.IsNotNull(client.Failure);' (line 249). A client that fails for any other reason, or receives a different alert, still passes.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Curl.Conformance.Http3Server.UnitTests/Http3ServerConnectionTests.cs -SimpleMatch -Pattern 'Assert.IsNotNull(client.Failure)'
```

- Expected: an exact check of the client's failure or alert
- Actual: line 249: Assert.IsNotNull(client.Failure);

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

The client check now asserts the CONNECTION_CLOSE crypto error code (0x100 + alert 120) and the message naming the alert.

## Log

- 2026-12-04: Created.
- 2026-12-04: Strengthened the client-side assertion; the reproduction no longer matches.
- 2026-12-04: Backlog -> Doing. lane work Criteria at claim: b49d23ab 9742157d.
- 2026-12-04: Doing -> Done. assertion strengthened
