---
id: BL-7091
title: Decide whether --remove-on-error may delete messages that --retry kept
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console]
requirement: none
created: 2026-12-22
completed:
---
# BL-7091 — Decide whether --remove-on-error may delete messages that --retry kept

## Goal

What `--remove-on-error` does to acknowledged messages in the `-o` file is decided and pinned.

## Context

Left over from BL-6989 (ADR-1692): `--retry` now keeps them, but `--remove-on-error` still deletes the file when the transfer finally fails. The user asked for the removal, so keeping today's behaviour may be right.

## Acceptance criteria

- [ ] A test pins the behaviour, and an ADR and the option help state it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 5e5ec570 c271975f efc6e1b7.
