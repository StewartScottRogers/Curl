---
id: AF-1095
title: ADR-1281 says curl -V lists smb and smbs and --proto knows them; neither is true
auditor: truthfulness
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: truthfulness:Documentation/Planning/Decisions/ADR-1281-smb-and-smbs-are-served-as-in-the-openssl-reference-build.md:smb-in-curl-protocols:stale-adr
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
# AF-1095 - ADR-1281 says curl -V lists smb and smbs and --proto knows them; neither is true

## Summary

High finding from the truthfulness auditor at `Documentation/Planning/Decisions/ADR-1281-smb-and-smbs-are-served-as-in-the-openssl-reference-build.md:11`: ADR-1281 says curl -V lists smb and smbs and --proto knows them; neither is true. Reported by an auditor flagged unreliable in 2026-12-28_1510.md.

## Evidence

Location: `Documentation/Planning/Decisions/ADR-1281-smb-and-smbs-are-served-as-in-the-openssl-reference-build.md:11`

The Decision says '`curl -V` lists `smb` and `smbs` on every platform' and places the client in Curl.Original.Protocol.Smb.UnitLibrary. The Decisions README index still marks it Accepted. ADR-1528 decision 2 moved SMB out of curl's protocol set into an extension without naming ADR-1281. The project is now Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary, and the -V Protocols line has no smb.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path 'Documentation/Planning/Decisions/ADR-1281-*.md' -Pattern 'curl -V'; (& 'Hosts/Curl/Curl.Console/bin/Debug/net10.0/curl.exe' -q -V | Select-String -Pattern '\bsmbs?\b' | Measure-Object).Count; Test-Path 'Original/Protocols/Smb'
```

- Expected: At least one -V line naming smb, and True for the Original Smb folder
- Actual: The ADR line, then 0 and False

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | ADR-1281 line 4 now notes that the extended protocol serves smb and that `curl -V` no longer lists it. The smb count in `curl -V` is 0 and Original/Protocols/Smb does not exist.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
