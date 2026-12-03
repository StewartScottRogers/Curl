---
id: BL-6267
title: Close GF-0114: scp and sftp exit 2 where the reference exits 7 when the host refuses the connection
priority: Normal
assignee: Claude
pipeline: protocol
depends-on: []
touches: [Curl.Original.Protocol.Ssh.UnitLibrary, Curl.Original.Protocol.Ssh.UnitTests]
requirement: none
created: 2026-12-02
completed:
---
# BL-6267 — Close GF-0114: scp and sftp exit 2 where the reference exits 7 when the host refuses the connection

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0114 (scp and sftp exit 2 where the reference exits 7 when the host refuses the connection), so a later gap analysis measures each of `protocols:scp`, `protocols:sftp` as `match`.

## Context

- Finding: GF-0114, filed by the gap analysis office (ADR-0433).
- Area: protocols. Severity: Medium. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `protocols:scp`, `protocols:sftp`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/_PROTOCOLS.md` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Measured on windows at candidate 3795412497ff52af21ebee87f9469dd5e130ff95 against curl 8.23.0 (Schannel, libssh2/1.11.1). Both schemes are listed by Curl's curl -V. Reference: 'curl scp://127.0.0.1:1/' and 'curl sftp://127.0.0.1:1/' exit 7. Curl: both exit 2 (CURLE_FAILED_INIT). Reproduce from the repository root: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap

Suggestion, copied from the finding:

Find where the console path returns CURLE_FAILED_INIT for an scp or sftp URL and return CURLE_COULDNT_CONNECT (7) for a refused connection, as the reference does. Connection failures belong to the SSH protocol library: Curl.Original.Protocol.Ssh.UnitLibrary, with a focused test in Curl.Original.Protocol.Ssh.UnitTests that refuses 127.0.0.1:1 and expects exit 7 for both schemes. The exact seam is not yet located; the fixer confirms it before changing it.

## Acceptance criteria

- [ ] `protocols:scp`: Curl answers what curl 8.23.0 answers, `listed, exit 7`, so the item measures `match`.
- [ ] `protocols:sftp`: Curl answers what curl 8.23.0 answers, `listed, exit 7`, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 81a85478 5eeede67 1fd5de8c 28346828.
