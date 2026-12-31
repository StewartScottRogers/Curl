---
id: AF-1074
title: ExecuteAsync_StatusLineCutByClose_ShowsItAndEndsAsCurlDoes never uses its cutLine parameter, so showing the line is unchecked
auditor: quality
severity: Medium
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests/WsCutStatusLineTests.cs:ExecuteAsync_StatusLineCutByClose_ShowsItAndEndsAsCurlDoes:name-lies
reproduction: none
task: BL-7564
tasks: BL-7564
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-30
closed-how: reliable-reaudit
closed-by: 2026-12-30_1323.md
---
# AF-1074 - ExecuteAsync_StatusLineCutByClose_ShowsItAndEndsAsCurlDoes never uses its cutLine parameter, so showing the line is unchecked

## Summary

Medium finding from the quality auditor at `Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests/WsCutStatusLineTests.cs:25`: ExecuteAsync_StatusLineCutByClose_ShowsItAndEndsAsCurlDoes never uses its cutLine parameter, so showing the line is unchecked.

## Evidence

Location: `Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests/WsCutStatusLineTests.cs:25`

Each DataRow gives the cut status line as cutLine, but the body never reads it. The assertions cover the exit code, the message and the last Info lines, so a handler that dropped the cut line would pass all four rows.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests/WsCutStatusLineTests.cs -Pattern 'cutLine' -SimpleMatch
```

- Expected: At least two matches: the parameter and an assertion that uses it.
- Actual: One match, line 25, the parameter declaration.

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | WsCutStatusLineTests.cs:36 asserts that events.Transcript contains the cut status line.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
