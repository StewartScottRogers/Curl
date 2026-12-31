---
id: BL-7675
title: Fix AF-1133: -v for a refused HTTP upload resume omits curl's info line and says 'closing connection' where curl leaves it intact
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseRefusals.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7675 — Fix AF-1133: -v for a refused HTTP upload resume omits curl's info line and says 'closing connection' where curl leaves it intact

## Goal

The defect the audit office reported as AF-1133 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1133 (Low, conformance auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseRefusals.cs:23`

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseRefusals.cs:23`

Reference: curl 8.24.0 (x86_64-w64-mingw32) libcurl/8.24.0 LibreSSL/4.4.1. curl 8.22.0 still resumed such uploads, so it cannot show this. For -C 3 -T file and -C - -T file, curl 8.24.0 -v prints '* HTTP upload cannot be resumed' and '* Connection #0 to host 127.0.0.1:18999 left intact'. Curl prints '* closing connection #0' and no info line. Exit code 43 and the 'curl: (43)' line agree. Cause: ThrowIfRefused throws framing.ResumeFailure without an info line, and the connection is then closed. Phase 2: ADR-1531 decides the exit 43 and its message, and says only 8.22.0 was available to measure; it does not mention these -v lines.

Reproduction, from the finding:

Run from the repository root:

```powershell
Set-Content $env:TEMP\cf10.txt 'file body'; foreach ($c in $env:CURL_8_24_0, (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Curl $c -OutDirectory $env:TEMP\cf10 -CurlArgs @('-sS','-v','-C','3','-T',"$env:TEMP\cf10.txt",'http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf10\stderr.txt }  # set CURL_8_24_0 to a curl 8.24.0 executable first
```

- Expected: * HTTP upload cannot be resumed, then * Connection #0 to host 127.0.0.1:18999 left intact
- Actual: * closing connection #0

The finding closes only when a later re-audit by the conformance auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Commit "fix(http): BL-7675 ...". Cause: the -T resume refusal carried no info line and closed the connection. It now says "HTTP upload cannot be resumed" and leaves the connection intact, as curl 8.24.0 does. The -d -C refusal is unchanged (curl 8.24.0 prints no info lines for it). Test: HttpProtocolHandlerTests.UploadResume.cs. No ADR.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52884266074.
