---
id: AF-1134
title: -v omits '* Gzip stream ended before completion' after a corrupt gzip header
auditor: conformance
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: conformance:--compressed:corrupt-gzip-end-line:stderr
reproduction: none
task: BL-7676
tasks: BL-7676
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1134 - -v omits '* Gzip stream ended before completion' after a corrupt gzip header

## Summary

Low finding from the conformance auditor at `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContentCodingDecoder.cs:473`: -v omits '* Gzip stream ended before completion' after a corrupt gzip header.

## Evidence

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContentCodingDecoder.cs:473`

Reference: curl 8.24.0 (x86_64-w64-mingw32) libcurl/8.24.0 LibreSSL/4.4.1. curl 8.22.0 does not print the line, so this is behaviour of the newer reference. For a 'Content-Encoding: gzip' body that is not gzip, curl 8.24.0 -v prints '* Error while processing content unencoding: incorrect header check' and then '* Gzip stream ended before completion'. Curl prints only the first. Exit code 61 and the error line agree. Cause: line 473 throws the header-check failure and nothing adds the end-of-body line, although Finish() has that message for a cut stream. Phase 2: no ADR found.

## Reproduction

Run from the repository root:

```powershell
foreach ($c in $env:CURL_8_24_0, (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Response 'HTTP/1.1 200 OK\r\nContent-Encoding: gzip\r\nContent-Length: 7\r\n\r\nnotgzip' -Curl $c -OutDirectory $env:TEMP\cf11 -CurlArgs @('-sS','-v','--compressed','http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf11\stderr.txt }  # set CURL_8_24_0 to a curl 8.24.0 executable first
```

- Expected: '* Gzip stream ended before completion' appears before '* closing connection #0'.
- Actual: The line is missing.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
