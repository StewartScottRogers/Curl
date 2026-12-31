---
id: BL-7671
title: Fix AF-1129: -v adds '* Invalid response header' after refusing an HTTP/0.9 first line that contains a colon
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7671 — Fix AF-1129: -v adds '* Invalid response header' after refusing an HTTP/0.9 first line that contains a colon

## Goal

The defect the audit office reported as AF-1129 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1129 (Low, conformance auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs:984`

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs:984`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. For the reply 'a:b\n', curl prints '* Received HTTP/0.9 when not allowed', '< a:b', '* closing connection #0'. Curl adds '* Invalid response header' after '< a:b'. For the reply 'ab\n' (no colon) both print that line, so the colon decides. Exit code 1 and the error line agree. Cause: ParseStatusLineReportingHttp09Refusal reports InvalidResponseHeader whatever the line holds, except for a line ending after an interim head. Phase 2: no ADR found that covers this refusal; ADR-0927 states a colon rule for CONNECT replies.

Reproduction, from the finding:

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Response 'a:b\n' -Curl $c -OutDirectory $env:TEMP\cf6 -CurlArgs @('-sS','-v','http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf6\stderr.txt }
```

- Expected: '< a:b' is followed directly by '* closing connection #0'.
- Actual: '< a:b' is followed by '* Invalid response header' and then '* closing connection #0'.

The finding closes only when a later re-audit by the conformance auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Commit "fix(http): BL-7671 ...". Cause: HttpResponseHeadReader added "Invalid response header" to every refused HTTP/0.9 first line; curl 8.24.0 adds it only when the line holds no colon. Test: FitnessStd396Tests.cs. No ADR.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52884266074.
