---
id: AF-1125
title: -v omits '* client returned ERROR on write of N bytes' when the -o file cannot be opened, for HTTP and FTP
auditor: conformance
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: conformance:--output:open-failure-verbose-line:stderr
reproduction: none
task: BL-7667
tasks: BL-7667
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1125 - -v omits '* client returned ERROR on write of N bytes' when the -o file cannot be opened, for HTTP and FTP

## Summary

Low finding from the conformance auditor at `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs:830`: -v omits '* client returned ERROR on write of N bytes' when the -o file cannot be opened, for HTTP and FTP.

## Evidence

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs:830`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. With -v -o nodir/x, curl writes '* client returned ERROR on write of 2 bytes' before '* closing connection #0'; Curl omits it. The final 'curl: (23)' line and exit code agree. Also missing with --trace-ascii, on each --retry attempt, for chunked and close-delimited bodies, and for FTP (Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs:3174). file:// and gopher print it. Cause, from reading: OutputFailureTransferEvents rewrites the handler's 'Failure writing output to destination' info line, but HttpResponseBodyReader.WriteFailed returns a plain exception without that info line, whereas HttpProtocolHandler.HeaderWriting.cs:79 uses HttpTransferException.Failf. Phase 2: ADR-0946 says Curl reports this line under -v, so the behaviour contradicts the ADR rather than being explained by it.

## Reproduction

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Response 'HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nhi' -Curl $c -OutDirectory $env:TEMP\cf2 -CurlArgs @('-sS','-v','-o','no-such-dir/x','http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf2\stderr.txt }
```

- Expected: '* client returned ERROR on write of 2 bytes' appears before '* closing connection #0'.
- Actual: The line is missing; '* closing connection #0' follows the data line directly.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
