---
id: BL-6956
title: Fix AF-1052: UdpChannelOpener_OpenFrom_BindsTheFirstFreePortOfTheRange ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.LocalBinding.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6956 — Fix AF-1052: UdpChannelOpener_OpenFrom_BindsTheFirstFreePortOfTheRange ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1052 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1052 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.LocalBinding.cs:471`

Location: `Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.LocalBinding.cs:471`

Line 483: Assert.Inconclusive($"Port {takenPort + 1}, after the one taken, belongs to another process.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.LocalBinding.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 483.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

The test now uses the OpenFromAHeldPortWithAFreeOneAfter helper BL-6955 added (a lost port race starts again with a new pair; twenty in a row fail, never inconclusive). The reproduction now finds no Assert.Inconclusive in TcpConnectorQuicTests.LocalBinding.cs. Proved by hand: making TcpDialer.BindLocalEnd step the port by 2 made the test fail; reverted. Curl.Networking.UnitTests fast: 5924 passed, 0 failed. No production change.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Inconclusive replaced by the retrying helper; proven by stepping the port by 2
