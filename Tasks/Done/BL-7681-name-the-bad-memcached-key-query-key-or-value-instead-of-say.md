---
id: BL-7681
title: Name the bad memcached key, query key or value instead of saying no command was found (Surly EXT-342)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Memcached]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7681 — Name the bad memcached key, query key or value instead of saying no command was found (Surly EXT-342)

## Goal

A memcached URL that names a command but has a bad key, query key or value fails with a message that names the bad part.

## Context

Surly's fitness review of v1.0.1, finding EXT-342 (Low): https://github.com/StewartScottRogers/Surly/blob/master/DockerServerTests/reports/Curl-Fitness-Review-2026-12-30T1825.md . `MemcachedProtocolHandler` answers every parse failure with `No memcached command found in the URL`. Repros: `/set/a%0d%0adelete%20k`, `/set/k?exptime=99999999999`, `/set/k?nosuch=1`, `/get/k?flags=abc`.

## Acceptance criteria

- [x] Each of the four repro URLs still exits 3 with nothing sent, and its message names the bad part (the key, the query key or the value), pinned by unit tests.
- [x] A URL that names no command still gives `No memcached command found in the URL`.
- [x] `dotnet build` and the fast tests are green.

## Notes

- Cause: `MemcachedUrlCommand.Parse` returned only null, so the handler had one message for every failure. It now gives a refusal naming the key, number or query key (the commit `fix(memcached): BL-7681`). A path that names no command, or has the wrong number of segments for it (`/get`, `/get/a/b`), still gives the old message. No ADR: ADR-1999 decides the exit code, not the wording.
- Verified: Memcached 183, Extension.Composition 132, Conformance.Extended 1942 (1 skipped) passed; library 100% line and branch, 0 failing members; format clean. The full solution was not built.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 9b9f124b 432fbdce d265299d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52884266074.
