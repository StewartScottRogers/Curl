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
completed: 2026-12-28
---
# BL-7091 — Decide whether --remove-on-error may delete messages that --retry kept

## Goal

What `--remove-on-error` does to acknowledged messages in the `-o` file is decided and pinned.

## Context

Left over from BL-6989 (ADR-1692): `--retry` now keeps them, but `--remove-on-error` still deletes the file when the transfer finally fails. The user asked for the removal, so keeping today's behaviour may be right.

## Acceptance criteria

- [x] A test pins the behaviour, and an ADR and the option help state it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Decided and done on 2026-12-28 by session lane 3 in 2dcb83081f; ADR-2028. `--remove-on-error` keeps deleting the `-o` file when the transfer finally fails, acknowledged messages included, because the user asked for exactly that.

A test pins it with and without `--retry`. `--ai-help output` says in the option's section that such messages are lost with the file and how to keep them. `--help --remove-on-error` and `--manual` stay curl's bytes, so they do not mention it (ADR-1008). No behaviour changed.

## Log

- 2026-12-22: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 5e5ec570 c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52337934725 passed
