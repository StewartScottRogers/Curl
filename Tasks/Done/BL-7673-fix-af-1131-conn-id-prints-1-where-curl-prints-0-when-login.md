---
id: BL-7673
title: Fix AF-1131: %{conn_id} prints -1 where curl prints 0 when --login-options is refused after a POP3 or SMTP connect
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7673 — Fix AF-1131: %{conn_id} prints -1 where curl prints 0 when --login-options is refused after a POP3 or SMTP connect

## Goal

The defect the audit office reported as AF-1131 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1131 (Low, conformance auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs:391`

Location: `Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs:391`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result for POP3; the SMTP case was measured against 8.24.0 only. With --login-options AUTH=+LOGIN on a pop3:// or smtp:// URL both exit 3, but -w '%{conn_id}' prints 0 in curl and -1 in Curl. %{num_connects} is 1 in both, so a connection was made. Cause: EndsBeforeAnyConnection treats every CurlExitCode.UrlMalformat result as ending before any connection, but this exit 3 comes after the connect. Phase 2: ADR-0060 records conn_id -1 for 'URL rejected, exit 3', which does not cover an exit 3 after a connection.

Reproduction, from the finding:

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Pop3 -Curl $c -OutDirectory $env:TEMP\cf8 -CurlArgs @('-sS','-u','u:p','--login-options','AUTH=+LOGIN','-w','%{conn_id}','pop3://127.0.0.1:18999/1'); Get-Content $env:TEMP\cf8\stdout.bin }
```

- Expected: 0
- Actual: -1

The finding closes only when a later re-audit by the conformance auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Commits "fix(console,engine): BL-7672 BL-7673 ..." and its complexity refactor. Cause: every exit 3 was taken to end before any connection, so a POP3 or SMTP --login-options refusal after connecting did not keep its number. A report with a connection count now keeps it, in the tool and in ManagedEasyTransfer. Verified with the built curl against Record-CurlExchange.ps1 -Pop3 (conn_id 0). Test: CurlCommandRunnerRefusedAfterConnectIdTests.cs. No ADR.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52884266074.
