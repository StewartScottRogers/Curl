---
id: AF-1130
title: %{conn_id} and %{xfer_id} print 0 for a --skip-existing transfer where curl prints -1
auditor: conformance
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: conformance:write-out:conn_id-skip-existing:stdout
reproduction: none
task: BL-7672
tasks: BL-7672
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1130 - %{conn_id} and %{xfer_id} print 0 for a --skip-existing transfer where curl prints -1

## Summary

Low finding from the conformance auditor at `Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs:384`: %{conn_id} and %{xfer_id} print 0 for a --skip-existing transfer where curl prints -1.

## Evidence

Location: `Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs:384`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. With --skip-existing and an existing -o file, -w '%{conn_id} %{xfer_id}' prints '-1 -1' in curl and '0 0' in Curl. The skipped transfer also uses up a number: against 8.24.0 the next URL in the same run printed '0 0' in curl and '1 1' in Curl. Cause, from reading: SkipExistingOutputFileAsync returns TransferResult.Success(0), and UsedAConnection treats any result not refused before connecting as having used a connection. Phase 2: no ADR found that explains it; ADR-0060 gives conn_id -1 for a URL rejected before connecting.

## Reproduction

Run from the repository root:

```powershell
Set-Content $env:TEMP\cf7-exists.txt x; foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & $c -sS --skip-existing -o $env:TEMP\cf7-exists.txt -w '%{conn_id} %{xfer_id}' http://127.0.0.1:18999/ }
```

- Expected: -1 -1
- Actual: 0 0

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
