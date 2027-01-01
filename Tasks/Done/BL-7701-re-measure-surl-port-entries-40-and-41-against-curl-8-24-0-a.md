---
id: BL-7701
title: Re-measure Surl port entries 40 and 41 against curl 8.24.0 and fix what differs
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/Smb, Transfer/Engine/Curl.Engine.UnitLibrary]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7701 — Re-measure Surl port entries 40 and 41 against curl 8.24.0 and fix what differs

## Goal

Upstream test2500 and test2503 write their HTTP/3 response on Windows against surl, and SMB session setup on macOS names the operating system curl names.

## Context

Surl Documentation/Conformance/CurlPort/Port-Board-Handoff.md (sibling checkout ../Surl, or gh api repos/StewartScottRogers/Surl/contents/<path>), asked for by the Surly Cookbook Author on 2027-01-01. Surl measured port commit b2557fd against curl 8.21.0; Curl targets 8.24.0, which decides where they differ. The named upstream cases are already on PassingUpstreamCases.txt, but Surl ran them against its own surl server.

## Acceptance criteria

- [x] The Notes give, for each entry, what curl 8.24.0 and Curl each did, or why it could not be measured.
- [x] Every entry that differs is fixed with a focused unit test, or an ADR records why the difference stays.

## Notes

Surl's port commit b2557fd is dated 2026-12-16; measured here 2027-01-01 with the current tree.

- Entry 40 (upstream test2500 `--http3` and test2503 `--http3-only -w '%{header_json}\n'`, win-x64): run with
  `--include --cacert --resolve` against a loopback HTTP/3 server on real UDP (a throwaway host of
  `Curl.Conformance.Http3Server`, self-signed certificate). curl 8.24.0 and Curl both exit 0 and write the same bytes of
  response (and header JSON). No difference, so nothing to fix. Not measured against surl's own HTTP/3 gateway, which
  only Surl's test runner hosts: the failure Surl saw could not be reproduced or ruled out there. Surl re-running the two
  cases with a current Curl build would settle it. Both cases are on `PassingUpstreamCases.txt`.
- Entry 41 (SMB operating system name, osx-arm64): not measured, no macOS host. Curl sends
  `aarch64-apple-darwin25.0.0`; Surl's paired static 8.21.0 build names `aarch64-apple-darwin`. The difference stays,
  ADR-2051. Pinned by `SmbCurlOperatingSystemTests.For_IsTheVersionLinesTriple`.
Stopped 2027-01-01 at the factory's close. Its commits reached GitHub with the factory-close push and have not been through CI. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: ebd72390 24a62064.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
