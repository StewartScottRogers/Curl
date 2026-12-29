---
id: AF-1051
title: UdpChannelOpener_OpenFrom_WritesEachBusyPortThenTheLocalPortBound ends in Assert.Inconclusive, so it can pass as skipped
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
key: quality:Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.LocalBinding.cs:UdpChannelOpener_OpenFrom_WritesEachBusyPortThenTheLocalPortBound:ignored-test
reproduction: none
task: BL-6955
tasks: BL-6955
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: reliable-reaudit
closed-by: 2026-12-28_1510.md
---
# AF-1051 - UdpChannelOpener_OpenFrom_WritesEachBusyPortThenTheLocalPortBound ends in Assert.Inconclusive, so it can pass as skipped

## Summary

Low finding from the quality auditor at `Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.LocalBinding.cs:202`: UdpChannelOpener_OpenFrom_WritesEachBusyPortThenTheLocalPortBound ends in Assert.Inconclusive, so it can pass as skipped. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.LocalBinding.cs:202`

Line 217: Assert.Inconclusive($"Port {takenPort + 1}, after the one taken, belongs to another process.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.LocalBinding.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 217.

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | Ran the reproduction: no Assert.Inconclusive in TcpConnectorQuicTests.LocalBinding.cs.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
