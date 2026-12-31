---
id: AF-1132
title: %{num_redirects} prints 0 where curl prints 1 when answering a SHA-256 Digest challenge fails with exit 94
auditor: conformance
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: conformance:write-out:num_redirects-digest-failure:stdout
reproduction: none
task: BL-7674
tasks: BL-7674
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1132 - %{num_redirects} prints 0 where curl prints 1 when answering a SHA-256 Digest challenge fails with exit 94

## Summary

Low finding from the conformance auditor at `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestPlan.cs:251`: %{num_redirects} prints 0 where curl prints 1 when answering a SHA-256 Digest challenge fails with exit 94.

## Evidence

Location: `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestPlan.cs:251`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. For a 401 with 'Digest ... algorithm=SHA-256, qop="auth"', both exit 94 with 'An authentication function returned an error', but -w '%{num_redirects}' prints 1 in curl and 0 in Curl. Curl counts the authentication resend in RedirectsFollowed + 1 at RequestPlan.cs:251, when the answering plan is built. The failure apparently happens before that plan exists, so the resend is not counted; I did not trace the failing path fully. Phase 2: no ADR found that explains it.

## Reproduction

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Response 'HTTP/1.1 401 U\r\nWWW-Authenticate: Digest realm=\"r\", nonce=\"abc\", algorithm=SHA-256, qop=\"auth\"\r\nContent-Length: 0\r\n\r\n' -Curl $c -OutDirectory $env:TEMP\cf9 -CurlArgs @('-sS','--digest','-u','a:b','-w','%{num_redirects} %{exitcode}','http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf9\stdout.bin }
```

- Expected: 1 94
- Actual: 0 94

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
