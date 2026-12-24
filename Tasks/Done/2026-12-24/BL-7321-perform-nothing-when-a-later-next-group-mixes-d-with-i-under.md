---
id: BL-7321
title: Perform nothing when a later --next group mixes -d with -I under -Z
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7321 — Perform nothing when a later --next group mixes -d with -I under -Z

## Goal

A later `--next` group that mixes `-d` with `-I` under `-Z` makes no request, as curl 8.24.0 does.

## Context

Seen while fixing BL-7204 (ADR-1901, "Not modelled"). That conflict is found while the groups run, so the earlier groups have already started; curl 8.24.0 was measured only for `-F` with `-d` under `-Z`, so measure this one first. Start at `TransferGroupsInOrderAsync` and `CurlCommandRunner.RefusedNextGroup.cs`.

## Acceptance criteria

- [x] `curl -sS -Z URL --next -I -d c URL2` makes the requests and prints the lines curl 8.24.0 does.
- [x] A focused unit test in `Curl.Console.UnitTests` pins it.

## Notes

- 2026-12-24 (session lane 7): fixed in the `fix(console): BL-7321` commit, ADR-1911. curl 8.24.0 makes no request and
  fails each earlier transfer after the warning; the built curl (native AOT, Windows) matches it in the twelve
  `-d` with `-I` or `--no-head` cases compared. Past `--parallel-max` it still differs: follow-up task filed.
  `RunAsync_RequestMethodsConflictInALaterGroup...` (BL-519) pinned the old behaviour and hung the test host, so it now
  covers the past-`--parallel-max` case. Console 4004 tests passed. Linux was not compared with a Linux curl.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 819e0287 39a9cb7f.
- 2026-12-24: Doing -> Done. CI run 51607833278 passed
