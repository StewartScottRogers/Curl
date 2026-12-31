---
id: BL-7674
title: Fix AF-1132: %{num_redirects} prints 0 where curl prints 1 when answering a SHA-256 Digest challenge fails with exit 94
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestPlan.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7674 — Fix AF-1132: %{num_redirects} prints 0 where curl prints 1 when answering a SHA-256 Digest challenge fails with exit 94

## Goal

The defect the audit office reported as AF-1132 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1132 (Low, conformance auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestPlan.cs:251`

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestPlan.cs:251`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. For a 401 with 'Digest ... algorithm=SHA-256, qop="auth"', both exit 94 with 'An authentication function returned an error', but -w '%{num_redirects}' prints 1 in curl and 0 in Curl. Curl counts the authentication resend in RedirectsFollowed + 1 at RequestPlan.cs:251, when the answering plan is built. The failure apparently happens before that plan exists, so the resend is not counted; I did not trace the failing path fully. Phase 2: no ADR found that explains it.

Reproduction, from the finding:

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Response 'HTTP/1.1 401 U\r\nWWW-Authenticate: Digest realm=\"r\", nonce=\"abc\", algorithm=SHA-256, qop=\"auth\"\r\nContent-Length: 0\r\n\r\n' -Curl $c -OutDirectory $env:TEMP\cf9 -CurlArgs @('-sS','--digest','-u','a:b','-w','%{num_redirects} %{exitcode}','http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf9\stdout.bin }
```

- Expected: 1 94
- Actual: 0 94

The finding closes only when a later re-audit by the conformance auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Commit "fix(http): BL-7674 ...". Cause: WithAuthorizationFailure did not count the resend in RedirectsFollowed. Measured on Git's Schannel curl 8.22.0: "1 94" for --digest, --anyauth and --proxy-digest with a SHA-256 qop=auth challenge. Test: AuthenticationFailureWriteOutTests.cs. No ADR.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52884266074.
