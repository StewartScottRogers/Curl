---
id: BL-6955
title: Fix AF-1051: UdpChannelOpener_OpenFrom_WritesEachBusyPortThenTheLocalPortBound ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.LocalBinding.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6955 — Fix AF-1051: UdpChannelOpener_OpenFrom_WritesEachBusyPortThenTheLocalPortBound ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1051 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1051 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.LocalBinding.cs:202`

Location: `Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.LocalBinding.cs:202`

Line 217: Assert.Inconclusive($"Port {takenPort + 1}, after the one taken, belongs to another process.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.LocalBinding.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 217.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

The test no longer ends in Assert.Inconclusive. A new helper, OpenFromAHeldPortWithAFreeOneAfter, holds a port, opens the two-port range through UdpChannelOpener.OpenFrom, and when another process took the next port in the moment between probe and open it starts again with a new pair; twenty lost races in a row throw AssertFailedException, so the test can only pass or fail. The remaining Assert.Inconclusive in that file (line 483) is BL-6956's test, done next. Proved by hand: removing the "trying next" report from TcpDialer.BindLocalEnd made the test fail; reverted. Curl.Networking.UnitTests fast: 5924 passed, 0 failed. No production change.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Inconclusive replaced by a retrying helper; proven by dropping the trying-next line
