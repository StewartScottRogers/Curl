---
id: AF-1099
title: Requirements.md says smb is served as in the OpenSSL reference build; it is an extension curl no longer has
auditor: truthfulness
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: truthfulness:Documentation/Product/Requirements.md:smb-served-as-in-reference-build:false-statement
reproduction: none
task: BL-7571
tasks: BL-7571
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1099 - Requirements.md says smb is served as in the OpenSSL reference build; it is an extension curl no longer has

## Summary

Low finding from the truthfulness auditor at `Documentation/Product/Requirements.md:11`: Requirements.md says smb is served as in the OpenSSL reference build; it is an extension curl no longer has. Reported by an auditor flagged unreliable in 2026-12-28_1510.md.

## Evidence

Location: `Documentation/Product/Requirements.md:11`

The introduction says '`smb://` and `smbs://` are served by the SMB handler, as in the OpenSSL reference build (ADR-1281)'. ADR-1528 records that curl 8.23.0 dropped SMB and that Curl now serves it only as an extended protocol. With CURL_EXTENSIONS=0, Curl answers as the reference does: exit 1, Protocol "smb" not supported. README.md and Documentation/Protocols.md already list SMB as an extension.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path 'Documentation/Product/Requirements.md' -Pattern 'smb://' -Context 0,1; $env:CURL_EXTENSIONS='0'; & 'Hosts/Curl/Curl.Console/bin/Debug/net10.0/curl.exe' -q -sS smb://127.0.0.1:1/s/f; "exit $LASTEXITCODE"; Remove-Item Env:CURL_EXTENSIONS
```

- Expected: smb still served with extensions off, if it were part of curl's own protocols
- Actual: curl: (1) Protocol "smb" not supported; exit 1

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Requirements.md:11-13 now says smb is served by the extended protocol and is not in curl's own set. With CURL_EXTENSIONS=0 Curl exits 1 with 'Protocol "smb" not supported'.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
