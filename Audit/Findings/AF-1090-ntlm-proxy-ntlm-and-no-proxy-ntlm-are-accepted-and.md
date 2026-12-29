---
id: AF-1090
title: --ntlm, --proxy-ntlm and --no-proxy-ntlm are accepted and the request is sent, where curl 8.24.0 refuses them with exit 2
auditor: conformance
severity: High
status: rejected
reason: Rejected by Stewart (2026-12-28: "reject it"): kept on purpose. curl 8.24.0 dropped NTLM; Curl keeps it as an extension that is on by default, so scripts that use --ntlm keep working (ADR-1641, ADR-1644). With CURL_EXTENSIONS=0 Curl refuses it as curl does.
key: conformance:--ntlm:installed-libcurl-refusal:exit-code
reproduction: none
task: none
tasks:
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1090 - --ntlm, --proxy-ntlm and --no-proxy-ntlm are accepted and the request is sent, where curl 8.24.0 refuses them with exit 2

## Summary

High finding from the conformance auditor at `CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineOptionTable.cs:115`: --ntlm, --proxy-ntlm and --no-proxy-ntlm are accepted and the request is sent, where curl 8.24.0 refuses them with exit 2.

## Evidence

Location: `CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineOptionTable.cs:115`

Reference: curl 8.24.0 (x86_64-w64-mingw32) libcurl/8.24.0 LibreSSL/4.4.1; curl 8.23.0 (Windows) Schannel also refuses --ntlm and --proxy-ntlm. Seed 4592, cases 216 and 248, both reduced to '--ntlm URL'. curl: exit 2, 'curl: option --ntlm: the installed libcurl version does not support this', no request. Curl: exit 0 and a GET is sent; with -u user:pw it sends 'Authorization: NTLM ...'. --proxy-ntlm and --no-proxy-ntlm behave the same way. With CURL_EXTENSIONS=0 Curl refuses all three with exit 2 and curl's text, so the default NTLM extension is the cause. Gap/Baselines/platform-exclusions.json does not list these options, so the difference is reported. Phase 2: explained by ADR-1641 (decision 2) and ADR-1644: NTLM left curl in 8.24.0 and is deliberately kept as an extension that is on by default, so scripts naming --ntlm keep working.

## Reproduction

Run from the repository root:

```powershell
dotnet build Hosts/Curl/Curl.Console -c Release -nologo -v q; $o = Join-Path $env:TEMP 'af-ntlm'; & .\Record-CurlExchange.ps1 -Port 18471 -Curl C:\Windows\System32\curl.exe -OutDirectory "$o\curl" -CurlArgs @('--ntlm','http://127.0.0.1:18471/'); & .\Record-CurlExchange.ps1 -Port 18471 -Curl (Resolve-Path Hosts/Curl/Curl.Console/bin/Release/net10.0/curl.exe).Path -OutDirectory "$o\candidate" -CurlArgs @('--ntlm','http://127.0.0.1:18471/'); Get-Content "$o\curl\exitcode.txt","$o\candidate\exitcode.txt"
```

- Expected: 2 and 2 (the reference must be a curl without NTLM: 8.24.0, or the Windows 8.23.0 in System32 used here; Git's 8.22.0 still accepts it)
- Actual: 2 (curl) and 0 (Curl)

## Re-audits

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> deferred (Stewart), to reject it.
- 2026-12-28: deferred -> rejected (Stewart). Rejected by Stewart (2026-12-28: "reject it"): kept on purpose. curl 8.24.0 dropped NTLM; Curl keeps it as an extension that is on by default, so scripts that use --ntlm keep working (ADR-1641, ADR-1644). With CURL_EXTENSIONS=0 Curl refuses it as curl does.
