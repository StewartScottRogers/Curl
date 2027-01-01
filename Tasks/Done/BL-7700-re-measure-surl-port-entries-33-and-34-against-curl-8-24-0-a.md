---
id: BL-7700
title: Re-measure Surl port entries 33 and 34 against curl 8.24.0 and fix what differs
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ldap, Wire/Http3]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7700 — Re-measure Surl port entries 33 and 34 against curl 8.24.0 and fix what differs

## Goal

A refused --http3-only connection writes curl's message, and --ssl-reqd over ldap:// opens the connections curl opens.

## Context

Surl Documentation/Conformance/CurlPort/Port-Board-Handoff.md (sibling checkout ../Surl, or gh api repos/StewartScottRogers/Surl/contents/<path>), asked for by the Surly Cookbook Author on 2027-01-01. Surl measured port commit b2557fd against curl 8.21.0; Curl targets 8.24.0, which decides where they differ. The named upstream cases are already on PassingUpstreamCases.txt, but Surl ran them against its own surl server.

## Acceptance criteria

- [x] The Notes give, for each entry, what curl 8.24.0 and Curl each did, or why it could not be measured.
- [x] Every entry that differs is fixed with a focused unit test, or an ADR records why the difference stays.

## Notes

Measured 2027-01-01 on win-x64 against curl 8.24.0 (the official mingw build), loopback only.

- Entry 33 (`-sS -k --http3-only https://127.0.0.1:<port>/`, nothing on UDP): curl and Curl both exit 56 with
  `curl: (56) Failed to connect to 127.0.0.1:<port> after <n> ms: Failure when receiving data from the peer`; the
  `-v` lines match in wording. Already fixed by BL-6912; pinned by
  `ConnectMultiplexedAsync_WhenAReceiveFailsInTheSchannelBuild_FailsWithExit56AndEndsWithFailedToConnect`.
- Entry 34 (`--ssl-reqd ldap://`, with and without `-u`): curl exits 4 after one connection; Curl (before) exited 4
  after two. A refused URL (`??bogus`, exit 3) differed the same way. Fixed in b3f04763ec: the URL is read and
  `--ssl-reqd` refused before WinLDAP's own connection opens; both now open one. Tests in `Cgr013Tests` and
  `ExecuteAsync_WinLdapRefusedUrl_ConnectsSendsNothingAndFailsWith3`, whose old expectation of two connections was
  wrong. No ADR: Curl now does what curl does.
- Gates for `Curl.Original.Protocol.Ldap.UnitLibrary` from its own unit tests: 100% line and branch, 0 failing
  members. 1074 tests pass.
Stopped 2027-01-01 at the factory's close. Its commits reached GitHub with the factory-close push and have not been through CI. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: ebd72390 24a62064.
- 2027-01-01: Doing -> Backlog. Released unstarted: C: nearly full, coordinator told lane 2 to stop after BL-7699
- 2027-01-01: Backlog -> Doing. Criteria at claim: ebd72390 24a62064.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
