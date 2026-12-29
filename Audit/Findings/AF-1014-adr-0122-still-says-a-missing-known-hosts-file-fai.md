---
id: AF-1014
title: ADR-0122 still says a missing known_hosts file fails with exit 2; the code connects and exits 60 since ADR-1536
auditor: truthfulness
severity: High
status: closed
reason: Re-audit 2026-12-28_1510.md: a second consecutive re-audit by its own auditor found the reproduction no longer reproduces (2026-12-19_0307.md, 2026-12-28_1510.md).
key: truthfulness:Documentation/Planning/Decisions/ADR-0122-scp-and-sftp-offer-each-platform-curls-libssh2-algorithms-and-build-every-libssh2-and-libssh-algorithm.md:known-hosts-missing-exit:stale-adr
reproduction: none
task: BL-6364
tasks: BL-6364
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-28
closed-how: consecutive
closed-by: 2026-12-19_0307.md, 2026-12-28_1510.md
---
# AF-1014 - ADR-0122 still says a missing known_hosts file fails with exit 2; the code connects and exits 60 since ADR-1536

## Summary

High finding from the truthfulness auditor at `Documentation/Planning/Decisions/ADR-0122-scp-and-sftp-offer-each-platform-curls-libssh2-algorithms-and-build-every-libssh2-and-libssh-algorithm.md:279`: ADR-0122 still says a missing known_hosts file fails with exit 2; the code connects and exits 60 since ADR-1536.

## Evidence

Location: `Documentation/Planning/Decisions/ADR-0122-scp-and-sftp-offer-each-platform-curls-libssh2-algorithms-and-build-every-libssh2-and-libssh-algorithm.md:279`

Find-AdrNumberMismatches.ps1 exit-not-in-code candidate (ADR-0122 line 279: 'the Decision states exit 2; the code it names (SshAlgorithmPreferences, SshProtocolHandler, SshHostKeyChecker) produces exit 18, 60, 79 and never 2'). ADR-0122 (Status: Accepted, no supersession note) says: 'The console, not the handler, resolves the default `~/.ssh/known_hosts` and fails with `curl: Could not find a known_hosts file` and exit 2 when it is missing and `-k` was not given.' No .cs file in Curl.Console, Curl.Engine.UnitLibrary or Curl.Original.Protocol.Ssh.UnitLibrary contains that message (count 0). Curl.Console.UnitTests/ParallelRunFailedInitEndsRunTests.cs:12 says: 'Since curl 8.23.0 a missing known_hosts file no longer fails the transfer with exit 2 before it connects (BL-6267, ADR-1536): the host-key check refuses it with exit 60'. CurlCompositionSshTests.cs:158-162 asserts exit 60 and that the server was connected to. ADR-1536 says 'KnownHostsFileMissingFailure, its two message constants and the run-ending special case for it are gone'. ADR-0242 carries 'the missing-file exit 2 is superseded by ADR-1536' in its status, but ADR-0122 does not.

## Reproduction

Run from the repository root:

```powershell
(Select-String -Path Documentation/Planning/Decisions/ADR-0122-*.md -SimpleMatch 'Could not find a known_hosts file').Count; (Get-ChildItem -Recurse -Filter *.cs -Path Curl.Console,Curl.Engine.UnitLibrary,Curl.Original.Protocol.Ssh.UnitLibrary | Select-String -SimpleMatch 'Could not find a known_hosts file').Count
```

- Expected: Either 0 and 0 (the ADR no longer states the exit-2 rule, or it is marked superseded by ADR-1536), or n and >0 (the code still raises it)
- Actual: 1 and 0: the ADR states the exit-2 refusal and no production code raises it

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | Ran the reproduction: (Select-String ADR-0122-*.md -SimpleMatch 'Could not find a known_hosts file').Count = 0. The code count = 0 as written (the flat paths Curl.Console etc. no longer exist) and 0 with the nested paths Hosts/Curl/Curl.Console, Transfer/Engine/Curl.Engine.UnitLibrary, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary. ADR-0122's Status and line 279 now say the exit-2 refusal 'is superseded by ADR-1536 ... a missing file now ends in the host-key check's exit 60'. The only remaining mention is the Context's record of the measured message (lines 89-90, split across a line break).
- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | Both reproduction counts are 0. The second search names paths that moved in the nested layout, so I also searched every *.cs file for the message and found 0 matches. ADR-0122's Status line and line 279 now say the refusal is superseded by ADR-1536 and ends in exit 60.

## Log

- 2026-12-04: filed proposed.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: a second consecutive re-audit by its own auditor found the reproduction no longer reproduces (2026-12-19_0307.md, 2026-12-28_1510.md).
