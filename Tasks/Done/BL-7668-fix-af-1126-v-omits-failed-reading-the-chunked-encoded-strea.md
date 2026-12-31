---
id: BL-7668
title: Fix AF-1126: -v omits '* Failed reading the chunked-encoded stream' when --max-filesize stops a chunked body
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7668 — Fix AF-1126: -v omits '* Failed reading the chunked-encoded stream' when --max-filesize stops a chunked body

## Goal

The defect the audit office reported as AF-1126 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1126 (Low, conformance auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs:763`

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs:763`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. For --max-filesize 2 on a chunked 5-byte body, both print '* Exceeded the maximum allowed file size (2) with 2 bytes', and curl then prints '* Failed reading the chunked-encoded stream'. Curl omits the second line. Exit code 63, stdout 'he' and the error line agree. Cause, from reading: the filter in WriteChunkDataAsync adds the chunked line only for ReceivedDataWriteFailed, BadContentEncoding and BrotliStreamEndedBeforeCompletion, so the file-size failure passes through without it. Phase 2: no ADR found.

Reproduction, from the finding:

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Response 'HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n5\r\nhello\r\n0\r\n\r\n' -Curl $c -OutDirectory $env:TEMP\cf3 -CurlArgs @('-sS','-v','--max-filesize','2','http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf3\stderr.txt }
```

- Expected: '* Failed reading the chunked-encoded stream' appears before '* closing connection #0'.
- Actual: The line is missing.

The finding closes only when a later re-audit by the conformance auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Commit "fix(http): BL-7668 BL-7676 ...". Cause: a chunked body's write failure never added curl's "Failed reading the chunked-encoded stream" line. HttpTransferException.LinesAfterBodyFailure now carries it and it is reported after the failure's own line. Tests: HttpProtocolHandlerTests.ChunkedDecoderFailure.cs. No ADR.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52884266074.
