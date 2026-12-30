---
id: AF-1126
title: -v omits '* Failed reading the chunked-encoded stream' when --max-filesize stops a chunked body
auditor: conformance
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: conformance:--max-filesize:chunked-read-failure-line:stderr
reproduction: none
task: BL-7668
tasks: BL-7668
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1126 - -v omits '* Failed reading the chunked-encoded stream' when --max-filesize stops a chunked body

## Summary

Low finding from the conformance auditor at `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs:763`: -v omits '* Failed reading the chunked-encoded stream' when --max-filesize stops a chunked body.

## Evidence

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs:763`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. For --max-filesize 2 on a chunked 5-byte body, both print '* Exceeded the maximum allowed file size (2) with 2 bytes', and curl then prints '* Failed reading the chunked-encoded stream'. Curl omits the second line. Exit code 63, stdout 'he' and the error line agree. Cause, from reading: the filter in WriteChunkDataAsync adds the chunked line only for ReceivedDataWriteFailed, BadContentEncoding and BrotliStreamEndedBeforeCompletion, so the file-size failure passes through without it. Phase 2: no ADR found.

## Reproduction

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Response 'HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n5\r\nhello\r\n0\r\n\r\n' -Curl $c -OutDirectory $env:TEMP\cf3 -CurlArgs @('-sS','-v','--max-filesize','2','http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf3\stderr.txt }
```

- Expected: '* Failed reading the chunked-encoded stream' appears before '* closing connection #0'.
- Actual: The line is missing.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
