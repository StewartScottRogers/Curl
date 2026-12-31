---
id: AF-1131
title: %{conn_id} prints -1 where curl prints 0 when --login-options is refused after a POP3 or SMTP connect
auditor: conformance
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: conformance:write-out:conn_id-bad-login-options:stdout
reproduction: none
task: BL-7673
tasks: BL-7673
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1131 - %{conn_id} prints -1 where curl prints 0 when --login-options is refused after a POP3 or SMTP connect

## Summary

Low finding from the conformance auditor at `Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs:391`: %{conn_id} prints -1 where curl prints 0 when --login-options is refused after a POP3 or SMTP connect.

## Evidence

Location: `Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs:391`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result for POP3; the SMTP case was measured against 8.24.0 only. With --login-options AUTH=+LOGIN on a pop3:// or smtp:// URL both exit 3, but -w '%{conn_id}' prints 0 in curl and -1 in Curl. %{num_connects} is 1 in both, so a connection was made. Cause: EndsBeforeAnyConnection treats every CurlExitCode.UrlMalformat result as ending before any connection, but this exit 3 comes after the connect. Phase 2: ADR-0060 records conn_id -1 for 'URL rejected, exit 3', which does not cover an exit 3 after a connection.

## Reproduction

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Pop3 -Curl $c -OutDirectory $env:TEMP\cf8 -CurlArgs @('-sS','-u','u:p','--login-options','AUTH=+LOGIN','-w','%{conn_id}','pop3://127.0.0.1:18999/1'); Get-Content $env:TEMP\cf8\stdout.bin }
```

- Expected: 0
- Actual: -1

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
