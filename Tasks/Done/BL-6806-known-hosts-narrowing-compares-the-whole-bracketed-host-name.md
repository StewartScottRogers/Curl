---
id: BL-6806
title: known_hosts narrowing compares the whole bracketed host name, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Ssh/Curl.Ssh.UnitLibrary/HostKeys/KnownHostsFile.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6806 — known_hosts narrowing compares the whole bracketed host name, as curl 8.24.0

## Goal

A known_hosts entry `[name]:port` narrows the host-key list only when `name` equals the host, not when it is a prefix of it, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `libssh2: make the knownhost name check also verify length [19]` (`lib/vssh/libssh2.c` near line 680: `kh_name_size == strlen(hostname) && !strncmp(...)`), cases 3990 and 3991 (skipped: `<precheck>`). `KnownHostsFile.NamesHostForNarrowing` uses `host.StartsWith(name[1..end])`, so `[127.0.0]:22` narrows for host 127.0.0.1 and the first entry (another key type) wins. No SSH server here to run real curl; the source is the evidence.

## Acceptance criteria

- [x] `[127.0.0]:port` before `[127.0.0.1]:port` does not narrow for 127.0.0.1; the real entry is used and the connection succeeds.
- [x] A focused unit test in Curl.Ssh.UnitTests pins it.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

KnownHostsFile.NamesHostForNarrowing now compares name[1..end] == host (8.24.0 libssh2.c: length then strncmp). Unit tests in KnownHostsFileTests pin the prefix case before the whole-name entry. Cases 3990/3991 stay skipped (need an SSH server), so no ratchet line. Curl.Ssh.UnitLibrary measured from Curl.Ssh.UnitTests only: 0 failing members.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 72aa2435 b5000375 5f6ca825.
- 2026-12-16: Doing -> Done. Narrowing compares the whole bracketed name; tests and gates green
