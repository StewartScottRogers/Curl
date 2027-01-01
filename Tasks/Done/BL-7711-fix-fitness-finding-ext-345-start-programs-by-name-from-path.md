---
id: BL-7711
title: Fix fitness finding EXT-345: start programs by name from PATH only, never the current directory
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Programs, Extended/Protocols/McpClient, Extended/Protocols/Plugin, Extended/Features/OsCredentialStore]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7711 — Fix fitness finding EXT-345: start programs by name from PATH only, never the current directory

## Goal

mcp+stdio, the OS credential store and curl-proto helpers never run a program from the current directory.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0647.md (commit db80dd30b), reviewing v1.0.2, finding EXT-345 (High, security): mcp+stdio:// runs a program from the current directory ahead of PATH. The report gives the commands, expected and actual.

## Acceptance criteria

- [x] A focused unit test reproduces the finding, failing without the fix and passing with it.
- [x] The report acceptance check is met: no planted file runs, a name only in the current directory ends with exit 7, a name on PATH runs from its full path.
- [x] Every other place Curl starts a program by name was checked for the same lookup, and the Notes name each one.

## Notes

Cause: the bare name went to `Process.Start`, which looks in curl's own directory and the current directory before `PATH`. `ProgramPathSearch` (`Curl.Extension.Abstractions.Programs`) now gives the full path from an absolute `PATH` directory or nothing (ADR-2052). Without the fix the new tests in McpClient, OsCredentialStore and Plugin fail.

Every place Curl starts a program (searched for `Process.Start`, `ProcessStartInfo` and native imports of `exec*`, `posix_spawn` and `CreateProcess`; there are only three):

- `mcp+stdio://` (`McpServerProcessStarter`): had the fault; fixed.
- `--user-from-keychain` (`ProcessCommandRunner`): `secret-tool` on Linux had the fault; fixed. `/usr/bin/security` on macOS is a full path, and Windows calls the Credential Manager in process.
- `curl-proto-<scheme>` helpers (`HelperProgramSearch`): searched `PATH` only and started a full path, but took relative `PATH` entries such as `.`; fixed.
- No program is started by: `--ssh-jump` and ssh (in process, no ProxyCommand), `--libcurl` and the other code generators (they write text), password prompts (no askpass), OAuth 2, Curl.Mcp.

curl 8.24.0's `lib` and `src` hold no call that starts a program, so nothing of curl's own behaviour is changed.

Stopped 2027-01-01 at the factory's close. Its work is on master and tagged v1.0.3. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: f0a8beaf ee53bda4 bc6dcb26.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
