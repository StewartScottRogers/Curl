---
id: AF-1129
title: -v adds '* Invalid response header' after refusing an HTTP/0.9 first line that contains a colon
auditor: conformance
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: conformance:--verbose:http09-refusal-line-with-colon:stderr
reproduction: none
task: BL-7671
tasks: BL-7671
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1129 - -v adds '* Invalid response header' after refusing an HTTP/0.9 first line that contains a colon

## Summary

Low finding from the conformance auditor at `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs:984`: -v adds '* Invalid response header' after refusing an HTTP/0.9 first line that contains a colon.

## Evidence

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs:984`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. For the reply 'a:b\n', curl prints '* Received HTTP/0.9 when not allowed', '< a:b', '* closing connection #0'. Curl adds '* Invalid response header' after '< a:b'. For the reply 'ab\n' (no colon) both print that line, so the colon decides. Exit code 1 and the error line agree. Cause: ParseStatusLineReportingHttp09Refusal reports InvalidResponseHeader whatever the line holds, except for a line ending after an interim head. Phase 2: no ADR found that covers this refusal; ADR-0927 states a colon rule for CONNECT replies.

## Reproduction

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Response 'a:b\n' -Curl $c -OutDirectory $env:TEMP\cf6 -CurlArgs @('-sS','-v','http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf6\stderr.txt }
```

- Expected: '< a:b' is followed directly by '* closing connection #0'.
- Actual: '< a:b' is followed by '* Invalid response header' and then '* closing connection #0'.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
