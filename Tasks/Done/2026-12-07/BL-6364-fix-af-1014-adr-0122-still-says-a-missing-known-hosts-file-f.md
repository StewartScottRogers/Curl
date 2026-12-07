---
id: BL-6364
title: Fix AF-1014: ADR-0122 still says a missing known_hosts file fails with exit 2; the code connects and exits 60 since ADR-1536
priority: High
assignee: Claude
pipeline: docs
depends-on: []
touches: [Documentation/Planning/Decisions/ADR-0122-scp-and-sftp-offer-each-platform-curls-libssh2-algorithms-and-build-every-libssh2-and-libssh-algorithm.md]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6364 — Fix AF-1014: ADR-0122 still says a missing known_hosts file fails with exit 2; the code connects and exits 60 since ADR-1536

## Goal

The defect the audit office reported as AF-1014 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1014 (High, truthfulness auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Documentation/Planning/Decisions/ADR-0122-scp-and-sftp-offer-each-platform-curls-libssh2-algorithms-and-build-every-libssh2-and-libssh-algorithm.md:279`

Location: `Documentation/Planning/Decisions/ADR-0122-scp-and-sftp-offer-each-platform-curls-libssh2-algorithms-and-build-every-libssh2-and-libssh-algorithm.md:279`

Find-AdrNumberMismatches.ps1 exit-not-in-code candidate (ADR-0122 line 279: 'the Decision states exit 2; the code it names (SshAlgorithmPreferences, SshProtocolHandler, SshHostKeyChecker) produces exit 18, 60, 79 and never 2'). ADR-0122 (Status: Accepted, no supersession note) says: 'The console, not the handler, resolves the default `~/.ssh/known_hosts` and fails with `curl: Could not find a known_hosts file` and exit 2 when it is missing and `-k` was not given.' No .cs file in Curl.Console, Curl.Engine.UnitLibrary or Curl.Original.Protocol.Ssh.UnitLibrary contains that message (count 0). Curl.Console.UnitTests/ParallelRunFailedInitEndsRunTests.cs:12 says: 'Since curl 8.23.0 a missing known_hosts file no longer fails the transfer with exit 2 before it connects (BL-6267, ADR-1536): the host-key check refuses it with exit 60'. CurlCompositionSshTests.cs:158-162 asserts exit 60 and that the server was connected to. ADR-1536 says 'KnownHostsFileMissingFailure, its two message constants and the run-ending special case for it are gone'. ADR-0242 carries 'the missing-file exit 2 is superseded by ADR-1536' in its status, but ADR-0122 does not.

Reproduction, from the finding:

Run from the repository root:

```powershell
(Select-String -Path Documentation/Planning/Decisions/ADR-0122-*.md -SimpleMatch 'Could not find a known_hosts file').Count; (Get-ChildItem -Recurse -Filter *.cs -Path Curl.Console,Curl.Engine.UnitLibrary,Curl.Original.Protocol.Ssh.UnitLibrary | Select-String -SimpleMatch 'Could not find a known_hosts file').Count
```

- Expected: Either 0 and 0 (the ADR no longer states the exit-2 rule, or it is marked superseded by ADR-1536), or n and >0 (the code still raises it)
- Actual: 1 and 0: the ADR states the exit-2 refusal and no production code raises it

The finding closes only when a later re-audit by the truthfulness auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Interactive session takes the docs fix Criteria at claim: b49d23ab 9742157d.
- 2026-12-04: ADR-0122's Status now says the missing known_hosts exit 2 is superseded by ADR-1536, and the Decision sentence no longer quotes the removed message; the reproduction prints 0 and 0. Docs only: the tree's build and fast tests are green in CI at df43f2b253.
- 2026-12-04: Doing -> Done. Docs corrected; reproduction gives the expected result
