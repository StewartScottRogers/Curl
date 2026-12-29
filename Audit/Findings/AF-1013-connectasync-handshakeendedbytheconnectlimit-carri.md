---
id: AF-1013
title: ConnectAsync_HandshakeEndedByTheConnectLimit_CarriesTheConnectTimings only checks that Connected is non-null
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
key: quality:Curl.Networking.UnitTests/TcpConnectorStd231Tests.cs:ConnectAsync_HandshakeEndedByTheConnectLimit_CarriesTheConnectTimings:weak-assertion
reproduction: none
task: BL-6363
tasks: BL-6363
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-28
closed-how: reliable-reaudit
closed-by: 2026-12-28_1510.md
---
# AF-1013 - ConnectAsync_HandshakeEndedByTheConnectLimit_CarriesTheConnectTimings only checks that Connected is non-null

## Summary

Low finding from the quality auditor at `Curl.Networking.UnitTests/TcpConnectorStd231Tests.cs:35`: ConnectAsync_HandshakeEndedByTheConnectLimit_CarriesTheConnectTimings only checks that Connected is non-null.

## Evidence

Location: `Curl.Networking.UnitTests/TcpConnectorStd231Tests.cs:35`

The test's only assertion is 'Assert.IsNotNull(result.Timings?.Connected, "curl 8.23.0 reports a non-zero time_connect for it (GF-0113, test5029)");' (line 44). The manual clock fixes the value, but neither it nor the exit code or any other timing is checked, so a wrong time_connect passes.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Curl.Networking.UnitTests/TcpConnectorStd231Tests.cs -Pattern 'Assert' | Where-Object { $_.LineNumber -ge 35 -and $_.LineNumber -le 45 }
```

- Expected: an exact check of the connect timing and the result
- Actual: only line 44: Assert.IsNotNull(result.Timings?.Connected, ...)

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | Ran the reproduction on the nested path Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorStd231Tests.cs: lines 44-45 assert OperationTimedOut and new ConnectTimings(Started: 0, NameResolved: 0, Connected: 5, TlsHandshakeCompleted: null) exactly.
- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | The test now asserts the exact value new ConnectTimings(0, 0, 5, null).

## Log

- 2026-12-04: filed proposed.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
