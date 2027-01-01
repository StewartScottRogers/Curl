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
completed:
---
# BL-7701 — Re-measure Surl port entries 40 and 41 against curl 8.24.0 and fix what differs

## Goal

Upstream test2500 and test2503 write their HTTP/3 response on Windows against surl, and SMB session setup on macOS names the operating system curl names.

## Context

Surl Documentation/Conformance/CurlPort/Port-Board-Handoff.md (sibling checkout ../Surl, or gh api repos/StewartScottRogers/Surl/contents/<path>), asked for by the Surly Cookbook Author on 2027-01-01. Surl measured port commit b2557fd against curl 8.21.0; Curl targets 8.24.0, which decides where they differ. The named upstream cases are already on PassingUpstreamCases.txt, but Surl ran them against its own surl server.

## Acceptance criteria

- [ ] The Notes give, for each entry, what curl 8.24.0 and Curl each did, or why it could not be measured.
- [ ] Every entry that differs is fixed with a focused unit test, or an ADR records why the difference stays.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: ebd72390 24a62064.
