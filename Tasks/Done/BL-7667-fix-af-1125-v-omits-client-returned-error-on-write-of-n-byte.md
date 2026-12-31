---
id: BL-7667
title: Fix AF-1125: -v omits '* client returned ERROR on write of N bytes' when the -o file cannot be opened, for HTTP and FTP
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7667 — Fix AF-1125: -v omits '* client returned ERROR on write of N bytes' when the -o file cannot be opened, for HTTP and FTP

## Goal

The defect the audit office reported as AF-1125 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1125 (Low, conformance auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs:830`

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs:830`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. With -v -o nodir/x, curl writes '* client returned ERROR on write of 2 bytes' before '* closing connection #0'; Curl omits it. The final 'curl: (23)' line and exit code agree. Also missing with --trace-ascii, on each --retry attempt, for chunked and close-delimited bodies, and for FTP (Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs:3174). file:// and gopher print it. Cause, from reading: OutputFailureTransferEvents rewrites the handler's 'Failure writing output to destination' info line, but HttpResponseBodyReader.WriteFailed returns a plain exception without that info line, whereas HttpProtocolHandler.HeaderWriting.cs:79 uses HttpTransferException.Failf. Phase 2: ADR-0946 says Curl reports this line under -v, so the behaviour contradicts the ADR rather than being explained by it.

Reproduction, from the finding:

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Response 'HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nhi' -Curl $c -OutDirectory $env:TEMP\cf2 -CurlArgs @('-sS','-v','-o','no-such-dir/x','http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf2\stderr.txt }
```

- Expected: '* client returned ERROR on write of 2 bytes' appears before '* closing connection #0'.
- Actual: The line is missing; '* closing connection #0' follows the data line directly.

The finding closes only when a later re-audit by the conformance auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Fixed (lane 3). Cause: HttpResponseBodyReader.WriteFailed and FtpSession.WriteOutputAsync gave the write failure no -v line, so
OutputFailureTransferEvents had nothing to reword (ADR-0946 already decides the wording). Checked with the built curl against the
reproduction: the line now precedes '* closing connection #0'. Chunked bodies' further '* Failed reading ...' line is BL-7668.
Http 4018, Ftp 1595, Console 4419 unit tests passed.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52884266074.
