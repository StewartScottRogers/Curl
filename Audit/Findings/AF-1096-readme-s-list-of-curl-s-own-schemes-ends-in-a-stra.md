---
id: AF-1096
title: README's list of curl's own schemes ends in a stray 'ADR-1263).' and omits tftp, ws and wss
auditor: truthfulness
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: truthfulness:README.md:original-protocol-list:false-statement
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
# AF-1096 - README's list of curl's own schemes ends in a stray 'ADR-1263).' and omits tftp, ws and wss

## Summary

High finding from the truthfulness auditor at `README.md:23`: README's list of curl's own schemes ends in a stray 'ADR-1263).' and omits tftp, ws and wss. Reported by an auditor flagged unreliable in 2026-12-28_1510.md.

## Evidence

Location: `README.md:23`

The Original list ends '`smtp`, `smtps`, `telnet`,' and the next line is 'ADR-1263).', a fragment of a removed sentence. Curl serves tftp (TftpProtocolHandler.cs:135) and ws and wss (WsProtocolHandler.cs:69), and curl -V lists all three. An agent reading the README would conclude that Curl does not serve them.

## Reproduction

Run from the repository root:

```powershell
([regex]::Matches((Get-Content README.md -Raw), '`(tftp|ws|wss)`')).Count; Select-String -Path README.md -Pattern '^\s*ADR-1263\)'; & 'Hosts/Curl/Curl.Console/bin/Debug/net10.0/curl.exe' -q -V | Select-String 'Protocols:'
```

- Expected: 3 or more scheme mentions and no stray 'ADR-1263).' line
- Actual: 0 mentions, the stray 'ADR-1263).' line, and a -V Protocols line that ends 'telnet tftp ws wss'

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | tftp, ws and wss are all in the README list (count 3), the stray 'ADR-1263)' text is gone, and the list matches `curl -V`.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
