---
id: BL-7670
title: Fix AF-1128: -v omits '* Resolve IP address 'bad' found is illegal' for a --resolve entry with a bad address
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ResolveOverrides.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7670 — Fix AF-1128: -v omits '* Resolve IP address 'bad' found is illegal' for a --resolve entry with a bad address

## Goal

The defect the audit office reported as AF-1128 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1128 (Low, conformance auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/ResolveOverrides.cs:97`

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/ResolveOverrides.cs:97`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. For --resolve ex.test:80:bad, curl -v prints "* Resolve IP address 'bad' found is illegal" and then "* Could not parse CURLOPT_RESOLVE entry 'ex.test:80:bad'". Curl prints only the second. Also seen with --resolve [::1]:80:x. Exit code 49 and the error line agree. Cause: ResolveOverrides.Parse returns only the 'Could not parse' message, and the text 'found is illegal' occurs nowhere in the production source. Phase 2: no ADR contains the missing line.

Reproduction, from the finding:

Run from the repository root:

```powershell
foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & .\Record-CurlExchange.ps1 -Port 18999 -Curl $c -OutDirectory $env:TEMP\cf5 -CurlArgs @('-sS','-v','--resolve','ex.test:80:bad','http://127.0.0.1:18999/'); Get-Content $env:TEMP\cf5\stderr.txt }
```

- Expected: * Resolve IP address 'bad' found is illegal, before the 'Could not parse CURLOPT_RESOLVE entry' line.
- Actual: Only the 'Could not parse CURLOPT_RESOLVE entry' lines.

The finding closes only when a later re-audit by the conformance auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Commits "fix(networking): BL-7670 ..." and "fix(console): BL-7670 ...". Cause: neither the connector nor the tool's own refusal of a malformed --resolve entry reported "Resolve IP address '<addr>' found is illegal". Tests: TcpConnectorTests.Overrides.cs, CurlCommandRunnerMalformedResolveTests.cs. No ADR.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52884266074.
