---
id: BL-7676
title: Fix AF-1134: -v omits '* Gzip stream ended before completion' after a corrupt gzip header
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContentCodingDecoder.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7676 — Fix AF-1134: -v omits '* Gzip stream ended before completion' after a corrupt gzip header

## Goal

The defect the audit office reported as AF-1134 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1134 (Low, conformance auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContentCodingDecoder.cs:473`

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContentCodingDecoder.cs:473`

Reference: curl 8.24.0 (x86_64-w64-mingw32) libcurl/8.24.0 LibreSSL/4.4.1. curl 8.22.0 does not print the line, so this is behaviour of the newer reference. For a 'Content-Encoding: gzip' body that is not gzip, curl 8.24.0 -v prints '* Error while processing content unencoding: incorrect header check' and then '* Gzip stream ended before completion'. Curl prints only the first. Exit code 61 and the error line agree. Cause: line 473 throws the header-check failure and nothing adds the end-of-body line, although Finish() has that message for a cut stream. Phase 2: no ADR found.

Reproduction, from the finding:

Run from the repository root:

```powershell
foreach ($c in $env:CURL_8_24_0, (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Response 'HTTP/1.1 200 OK\r\nContent-Encoding: gzip\r\nContent-Length: 7\r\n\r\nnotgzip' -Curl $c -OutDirectory $env:TEMP\cf11 -CurlArgs @('-sS','-v','--compressed','http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf11\stderr.txt }  # set CURL_8_24_0 to a curl 8.24.0 executable first
```

- Expected: '* Gzip stream ended before completion' appears before '* closing connection #0'.
- Actual: The line is missing.

The finding closes only when a later re-audit by the conformance auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Commit "fix(http): BL-7668 BL-7676 ...". Cause: a deflate or gzip stream that ended early did not say curl 8.24.0's "<Coding> stream ended before completion" line. HttpContentCodingDecoder now names it. Tests: HttpProtocolHandlerTests.ChunkedDecoderFailure.cs. No ADR.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52884266074.
