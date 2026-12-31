---
id: AF-1127
title: A chunked request body is traced as two data events (8 + 5 bytes) where curl reports one of 13
auditor: conformance
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: conformance:--trace-ascii:chunked-upload-last-chunk:stdout
reproduction: none
task: BL-7669
tasks: BL-7669
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1127 - A chunked request body is traced as two data events (8 + 5 bytes) where curl reports one of 13

## Summary

Low finding from the conformance auditor at `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs:1121`: A chunked request body is traced as two data events (8 + 5 bytes) where curl reports one of 13.

## Evidence

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs:1121`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. With -H 'Transfer-Encoding: chunked' -d abc, curl -v prints '} [13 bytes data]' and Curl prints '} [8 bytes data]'. Against 8.24.0, --trace-ascii - shows '=> Send data, 13 bytes (0xd)' for curl and '=> Send data, 8 bytes (0x8)' followed by '=> Send data, 5 bytes (0x5)' for Curl, so standard output differs too. The same split occurs with -F (160 against 155 + 5) and with -v on -T file (20 against 15). The request bytes on the wire are identical. Cause: the closing chunk is reported as its own ReportDataSent event even when curl sends it with the last data chunk. Phase 2: explained by ADR-0046, whose event table prescribes one call per chunk and one for the closing chunk, citing BL-407; that does not match these references for these cases.

## Reproduction

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Curl $c -OutDirectory $env:TEMP\cf4 -CurlArgs @('-sS','-v','-H','Transfer-Encoding: chunked','-d','abc','http://127.0.0.1:18999/'); Select-String -Path $env:TEMP\cf4\stderr.txt -Pattern 'bytes data' }
```

- Expected: } [13 bytes data]
- Actual: } [8 bytes data]

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
