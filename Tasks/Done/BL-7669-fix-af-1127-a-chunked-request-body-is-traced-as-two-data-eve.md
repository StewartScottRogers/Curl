---
id: BL-7669
title: Fix AF-1127: A chunked request body is traced as two data events (8 + 5 bytes) where curl reports one of 13
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7669 — Fix AF-1127: A chunked request body is traced as two data events (8 + 5 bytes) where curl reports one of 13

## Goal

The defect the audit office reported as AF-1127 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1127 (Low, conformance auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs:1121`

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs:1121`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. With -H 'Transfer-Encoding: chunked' -d abc, curl -v prints '} [13 bytes data]' and Curl prints '} [8 bytes data]'. Against 8.24.0, --trace-ascii - shows '=> Send data, 13 bytes (0xd)' for curl and '=> Send data, 8 bytes (0x8)' followed by '=> Send data, 5 bytes (0x5)' for Curl, so standard output differs too. The same split occurs with -F (160 against 155 + 5) and with -v on -T file (20 against 15). The request bytes on the wire are identical. Cause: the closing chunk is reported as its own ReportDataSent event even when curl sends it with the last data chunk. Phase 2: explained by ADR-0046, whose event table prescribes one call per chunk and one for the closing chunk, citing BL-407; that does not match these references for these cases.

Reproduction, from the finding:

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Curl $c -OutDirectory $env:TEMP\cf4 -CurlArgs @('-sS','-v','-H','Transfer-Encoding: chunked','-d','abc','http://127.0.0.1:18999/'); Select-String -Path $env:TEMP\cf4\stderr.txt -Pattern 'bytes data' }
```

- Expected: } [13 bytes data]
- Actual: } [8 bytes data]

The finding closes only when a later re-audit by the conformance auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Commit "fix(http): BL-7669 ...". Cause: HttpRequestBodyWriter reported a known-length chunked body's last piece and the closing chunk as two data events. The last piece is now held and reported with the closing chunk. Tests: ChunkedBodyDataEventTests.cs. ADR-0046 table row amended.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52884266074.
