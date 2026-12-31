---
id: AF-0920
title: Surviving mutant: the MCP stdio process starter can set UseShellExecute, which cannot redirect the server's streams
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Curl.Extended.Protocol.McpClient.UnitLibrary/Stdio/McpServerProcessStarter.cs:Start-false:surviving-mutant
reproduction: mutation Curl.Extended.Protocol.McpClient.UnitLibrary/Stdio/McpServerProcessStarter.cs:26:false
task: BL-5655
tasks: BL-5655
found: 2026-11-20
found-at: e78a1e70bbba7541cf5f1abfedb0ef1c8ae8e2a0
scorecard: 2026-11-20_1740.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-0920 - Surviving mutant: the MCP stdio process starter can set UseShellExecute, which cannot redirect the server's streams

## Summary

Medium finding from the quality auditor at `Curl.Extended.Protocol.McpClient.UnitLibrary/Stdio/McpServerProcessStarter.cs:26`: Surviving mutant: the MCP stdio process starter can set UseShellExecute, which cannot redirect the server's streams.

## Evidence

Location: `Curl.Extended.Protocol.McpClient.UnitLibrary/Stdio/McpServerProcessStarter.cs:26`

`UseShellExecute = false,` mutated to `true` survived Curl.Extended.Protocol.McpClient.UnitTests. With RedirectStandardInput/Output set, Process.Start then throws InvalidOperationException, so every mcp+stdio:// transfer fails to start its server (exit 7). The class is [ExcludeFromCodeCoverage] as a thin Process adapter (ADR-1031), so no test constructs its ProcessStartInfo; a test of the start-info it builds, without starting a process, would pin it.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Curl.Extended.Protocol.McpClient.UnitLibrary/Stdio/McpServerProcessStarter.cs:26:false -Member Start -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: outcome killed
- Actual: outcome survived

## Re-audits

- 2026-11-21 | 2026-11-21_0114.md | not re-audited | Ran the -Site .../Stdio/McpServerProcessStarter.cs:26:false -Member Start command: outcome site-missing, no mutant ran. UseShellExecute = false now sits in BuildStartInfo (line 36), not in Start, so the site could not be found: not re-audited.
- 2026-11-21 | 2026-11-21_0835.md | not re-audited | Ran the -Site command (McpServerProcessStarter.cs:26:false, member Start): outcome site-missing. UseShellExecute = false now sits in BuildStartInfo at line 35; for information, -Site ...McpServerProcessStarter.cs:35:false -Member BuildStartInfo was killed, but the finding's own site could not be run, so not re-audited.
- 2026-11-21 | 2026-11-21_1740.md | not re-audited | Ran the -Site command: outcome site-missing. McpServerProcessStarter.cs:26 is now the '?? throw new InvalidOperationException' line; the start info moved to BuildStartInfo, and no 'false' site is left in Start. Not re-audited.
- 2026-11-22 | 2026-11-22_0210.md | not re-audited | Ran the -Site command: outcome site-missing (resolvedLine null). Start() no longer holds the start info; it calls BuildStartInfo, where 'UseShellExecute = false,' is now line 35. Not re-audited. Separately I ran -Site Curl.Extended.Protocol.McpClient.UnitLibrary/Stdio/McpServerProcessStarter.cs:35:false -Member BuildStartInfo: outcome killed.
- 2026-11-22 | 2026-11-22_1351.md | not re-audited | Ran the -Site command. Outcome site-missing: Start no longer holds UseShellExecute; it moved to the internal BuildStartInfo (McpServerProcessStarter.cs:34, UseShellExecute = false), so no 'false' site exists in member Start. Not re-audited.
- 2026-11-22 | 2026-11-22_1817.md | not re-audited | Not re-audited. I ran the -Site command: outcome site-missing. Start no longer sets UseShellExecute; it is in BuildStartInfo now (UseShellExecute = false further down), and the class is [ExcludeFromCodeCoverage] (ADR-1031). I re-ran it at the new line (-Site ...McpServerProcessStarter.cs:35:false -Member BuildStartInfo) and the outcome was still site-missing, so the mutant was never applied.
- 2026-11-25 | 2026-11-25_1306.md | not re-audited | Ran the -Site command: outcome site-missing, no mutant ran. Start now calls BuildStartInfo; UseShellExecute = false sits at McpServerProcessStarter.cs:35 in BuildStartInfo, outside member Start. Not re-audited.
- 2026-12-04 | 2026-12-04_1412.md | not re-audited | -Site Curl.Extended.Protocol.McpClient.UnitLibrary/Stdio/McpServerProcessStarter.cs:26:false -Member Start gave outcome site-missing: Start still exists but holds no 'false' site. Not re-audited.
- 2026-12-19 | 2026-12-19_0307.md | not re-audited | Ran the -Site command (McpServerProcessStarter.cs:26:false, -Member Start): outcome site-missing. The code moved to BuildStartInfo, so this site was not re-audited.
- 2026-12-28 | 2026-12-28_1510.md | not re-audited | Ran the -Site command: outcome site-missing, because the code has moved. Not re-audited.
- 2026-12-30 | 2026-12-30_1323.md | not re-audited | Ran the -Site command: site-missing. Start in McpServerProcessStarter.cs no longer holds a `false`.

## Log

- 2026-11-20: filed proposed.
