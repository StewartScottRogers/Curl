---
id: AF-1133
title: -v for a refused HTTP upload resume omits curl's info line and says 'closing connection' where curl leaves it intact
auditor: conformance
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: conformance:--continue-at:refused-upload-verbose-lines:stderr
reproduction: none
task: BL-7675
tasks: BL-7675
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1133 - -v for a refused HTTP upload resume omits curl's info line and says 'closing connection' where curl leaves it intact

## Summary

Low finding from the conformance auditor at `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseRefusals.cs:23`: -v for a refused HTTP upload resume omits curl's info line and says 'closing connection' where curl leaves it intact.

## Evidence

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseRefusals.cs:23`

Reference: curl 8.24.0 (x86_64-w64-mingw32) libcurl/8.24.0 LibreSSL/4.4.1. curl 8.22.0 still resumed such uploads, so it cannot show this. For -C 3 -T file and -C - -T file, curl 8.24.0 -v prints '* HTTP upload cannot be resumed' and '* Connection #0 to host 127.0.0.1:18999 left intact'. Curl prints '* closing connection #0' and no info line. Exit code 43 and the 'curl: (43)' line agree. Cause: ThrowIfRefused throws framing.ResumeFailure without an info line, and the connection is then closed. Phase 2: ADR-1531 decides the exit 43 and its message, and says only 8.22.0 was available to measure; it does not mention these -v lines.

## Reproduction

Run from the repository root:

```powershell
Set-Content $env:TEMP\cf10.txt 'file body'; foreach ($c in $env:CURL_8_24_0, (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Curl $c -OutDirectory $env:TEMP\cf10 -CurlArgs @('-sS','-v','-C','3','-T',"$env:TEMP\cf10.txt",'http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf10\stderr.txt }  # set CURL_8_24_0 to a curl 8.24.0 executable first
```

- Expected: * HTTP upload cannot be resumed, then * Connection #0 to host 127.0.0.1:18999 left intact
- Actual: * closing connection #0

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
