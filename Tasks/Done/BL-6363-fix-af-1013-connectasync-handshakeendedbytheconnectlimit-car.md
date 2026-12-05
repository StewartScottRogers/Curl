---
id: BL-6363
title: Fix AF-1013: ConnectAsync_HandshakeEndedByTheConnectLimit_CarriesTheConnectTimings only checks that Connected is non-null
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitTests]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6363 — Fix AF-1013: ConnectAsync_HandshakeEndedByTheConnectLimit_CarriesTheConnectTimings only checks that Connected is non-null

## Goal

The defect the audit office reported as AF-1013 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1013 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Curl.Networking.UnitTests/TcpConnectorStd231Tests.cs:35`

Location: `Curl.Networking.UnitTests/TcpConnectorStd231Tests.cs:35`

The test's only assertion is 'Assert.IsNotNull(result.Timings?.Connected, "curl 8.23.0 reports a non-zero time_connect for it (GF-0113, test5029)");' (line 44). The manual clock fixes the value, but neither it nor the exit code or any other timing is checked, so a wrong time_connect passes.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Curl.Networking.UnitTests/TcpConnectorStd231Tests.cs -Pattern 'Assert' | Where-Object { $_.LineNumber -ge 35 -and $_.LineNumber -le 45 }
```

- Expected: an exact check of the connect timing and the result
- Actual: only line 44: Assert.IsNotNull(result.Timings?.Connected, ...)

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

The test now asserts the exit code and the exact ConnectTimings (Started 0, NameResolved 0, Connected 5 after the dial advances the clock, handshake null).

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. lane work Criteria at claim: b49d23ab 9742157d.
- 2026-12-04: Doing -> Done. mutant killed / assertion pinned; build, fast tests and quality clean
