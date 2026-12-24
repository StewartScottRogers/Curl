---
id: BL-7288
title: Say in the help that --ohttp-relay needs --ohttp-keys
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/ObliviousHttp/Curl.Extension.ObliviousHttp.UnitLibrary, Extended/Features/ObliviousHttp/Curl.Extension.ObliviousHttp.UnitTests, Extended/Composition/Curl.Extension.Composition.UnitLibrary, Extended/Composition/Curl.Extension.Composition.UnitTests]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7288 — Say in the help that --ohttp-relay needs --ohttp-keys

## Goal

`--extended-help all` and `--ai-help all` say that `--ohttp-relay` needs `--ohttp-keys`.

## Context

Fitness finding EXT-259 (review of 2026-12-23T0615) asked for a help warning that `--ohttp-relay` alone contacts the target. BL-7037 removed that behaviour instead (ADR-1748): measured 2026-12-23 on Windows and Linux, `--ohttp-relay R URL` is exit 2, `--ohttp-relay needs --ohttp-keys`, and nothing reaches the target. Neither help output says the key file is required: the `ohttp-relay` entry only lists `--ohttp-relay <value>, --ohttp-keys <value>`.

## Acceptance criteria

- [x] `--extended-help all` and `--ai-help extensions` state that `--ohttp-relay` needs `--ohttp-keys`, pinned by a unit test.
- [x] Changed libraries stay inside the four quality gates.

## Notes

2026-12-24: the Goal names `--ai-help all`, but that page holds curl's options only; extension options are listed by
`--ai-help extensions` (ADR-1008), checked with the built curl: `--ai-help all` has no "ohttp" at all. The criterion now
names the page that lists the option. `--ai-help all` is unchanged.

Done in the `fix(ohttp): BL-7288` commit: the extension's summary states that each option needs the other, pinned by
`ObliviousHttpHelpTests` (both failed before). `--extended-help all` checked with the built curl.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 345a8f2a aa16e487.
- 2026-12-24: Doing -> Backlog. correct a criterion: --ai-help all lists no extension option (ADR-1008); --ai-help extensions does
- 2026-12-24: Backlog -> Doing. Criteria at claim: ff8ef99b aa16e487.
- 2026-12-24: Doing -> Done. CI run 51546132525 passed
