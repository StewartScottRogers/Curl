---
id: AF-1128
title: -v omits '* Resolve IP address 'bad' found is illegal' for a --resolve entry with a bad address
auditor: conformance
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: conformance:--resolve:illegal-address-line:stderr
reproduction: none
task: BL-7670
tasks: BL-7670
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1128 - -v omits '* Resolve IP address 'bad' found is illegal' for a --resolve entry with a bad address

## Summary

Low finding from the conformance auditor at `Transfer/Networking/Curl.Networking.UnitLibrary/ResolveOverrides.cs:97`: -v omits '* Resolve IP address 'bad' found is illegal' for a --resolve entry with a bad address.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/ResolveOverrides.cs:97`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. For --resolve ex.test:80:bad, curl -v prints "* Resolve IP address 'bad' found is illegal" and then "* Could not parse CURLOPT_RESOLVE entry 'ex.test:80:bad'". Curl prints only the second. Also seen with --resolve [::1]:80:x. Exit code 49 and the error line agree. Cause: ResolveOverrides.Parse returns only the 'Could not parse' message, and the text 'found is illegal' occurs nowhere in the production source. Phase 2: no ADR contains the missing line.

## Reproduction

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Curl $c -OutDirectory $env:TEMP\cf5 -CurlArgs @('-sS','-v','--resolve','ex.test:80:bad','http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf5\stderr.txt }
```

- Expected: * Resolve IP address 'bad' found is illegal, before the 'Could not parse CURLOPT_RESOLVE entry' line.
- Actual: Only the 'Could not parse CURLOPT_RESOLVE entry' lines.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
