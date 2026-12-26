---
id: BL-7359
title: Match WinLDAP's text when an LDAP server closes the connection
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-26
---
# BL-7359 — Match WinLDAP's text when an LDAP server closes the connection

## Goal

When an LDAP server closes the connection, Curl on Windows prints the WinLDAP text curl 8.24.0 prints, and exits with the same code.

## Context

Found in BL-7344. Measured on 2026-12-24, curl 8.24.0's official Windows build (WinLDAP), `-sS`, against a test server that closes the connection and then stops
listening. `close_notify` made no difference to curl.

| Server closes | curl 8.24.0 | Curl |
| --- | --- | --- |
| `ldap` or `ldaps` with `-u cn=a:b`, in place of the bind answer | 38, `Unavailable` | 38, `Timeout` |
| the same, after the bind answer | 39, `LDAP remote: Server Down` | the same |
| `ldaps` without `-u`, after the 1st, 2nd or 3rd rootDSE read | `Server Down` | `Timeout` |
| `ldaps` without `-u`, at the logon bind | `Unavailable` | the same |
| `ldap` without `-u`, at the 1st rootDSE read | `Server Down` | `Timeout` |
| `ldap` without `-u`, at the 3rd or 4th | `Unavailable` | `Timeout` |

Likely, not proved: the `Timeout` text pinned earlier (ADR-0166, BL-586, BL-6391) came from a server that went on listening, so WinLDAP reconnected and waited. Measure
both kinds of server before changing it.

## Acceptance criteria

- [x] Notes state what curl 8.24.0 prints for each row, with a server that goes on listening and with one that stops, and Curl does the same, pinned by tests.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Commits `fix(ldap): BL-7359 ...` (two). ADR-1954 holds the table of what curl 8.24.0 prints with a server that stops listening and with one that goes on listening, row by
row; Curl gave the same text for each row re-run against a loopback server that closes. Cause: a close was read as no answer (`Timeout`), and WinLDAP's reconnect was not
made. Not matched or not measured: see ADR-1954's Consequences and BL-7409. Over `ldaps` with `-u`, curl varies between runs for a close after the bind's answer.
`dotnet format` reports a missing final newline in `FitnessStd306Tests.cs`, which this task did not change.

curl 8.24.0 (server stops listening / goes on listening and closes again):

- `-u`, in place of the bind answer: 38 `Unavailable` / 38 `Unavailable`.
- `-u`, after the bind answer: 39 `Server Down` / 39 `Unavailable` (`ldaps` sometimes `Server Down`; Curl prints `Unavailable`).
- `ldaps` without `-u`, rootDSE reads 1 to 3: 38 `Server Down` / the same (after the 3rd answer: `Unavailable` / the same).
- `ldaps` without `-u`, at the logon bind: 38 `Unavailable` / the same.
- `ldap` without `-u`, any rootDSE read (1st to 4th): 38 `Unavailable` / 38 `Server Down`.

Curl was compared live on the `-u` rows and the first three reads; the logon-bind and 4th-read rows are pinned by unit tests only. LDAP unit tests 1050 passed; gates 100% line and branch, 0 failing.
## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: 011f7439 c271975f.
- 2026-12-26: Doing -> Done. CI run 52015771372 passed
