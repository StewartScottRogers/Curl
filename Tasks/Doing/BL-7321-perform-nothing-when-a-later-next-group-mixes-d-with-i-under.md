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
completed:
---
# BL-7321 — Perform nothing when a later --next group mixes -d with -I under -Z

## Goal

A later `--next` group that mixes `-d` with `-I` under `-Z` makes no request, as curl 8.24.0 does.

## Context

Seen while fixing BL-7204 (ADR-1901, "Not modelled"). That conflict is found while the groups run, so the earlier groups have already started; curl 8.24.0 was measured only for `-F` with `-d` under `-Z`, so measure this one first. Start at `TransferGroupsInOrderAsync` and `CurlCommandRunner.RefusedNextGroup.cs`.

## Acceptance criteria

- [ ] `curl -sS -Z URL --next -I -d c URL2` makes the requests and prints the lines curl 8.24.0 does.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins it.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 819e0287 39a9cb7f.
