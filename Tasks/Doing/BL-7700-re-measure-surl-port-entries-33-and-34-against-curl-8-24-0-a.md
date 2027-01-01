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
completed:
---
# BL-7700 — Re-measure Surl port entries 33 and 34 against curl 8.24.0 and fix what differs

## Goal

A refused --http3-only connection writes curl's message, and --ssl-reqd over ldap:// opens the connections curl opens.

## Context

Surl Documentation/Conformance/CurlPort/Port-Board-Handoff.md (sibling checkout ../Surl, or gh api repos/StewartScottRogers/Surl/contents/<path>), asked for by the Surly Cookbook Author on 2027-01-01. Surl measured port commit b2557fd against curl 8.21.0; Curl targets 8.24.0, which decides where they differ. The named upstream cases are already on PassingUpstreamCases.txt, but Surl ran them against its own surl server.

## Acceptance criteria

- [ ] The Notes give, for each entry, what curl 8.24.0 and Curl each did, or why it could not be measured.
- [ ] Every entry that differs is fixed with a focused unit test, or an ADR records why the difference stays.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: ebd72390 24a62064.
- 2027-01-01: Doing -> Backlog. Released unstarted: C: nearly full, coordinator told lane 2 to stop after BL-7699
- 2027-01-01: Backlog -> Doing. Criteria at claim: ebd72390 24a62064.
