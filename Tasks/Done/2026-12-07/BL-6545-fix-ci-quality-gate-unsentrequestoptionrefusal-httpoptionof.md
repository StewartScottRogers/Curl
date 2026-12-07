---
id: BL-6545
title: Fix CI quality gate UnsentRequestOptionRefusal.HttpOptionOf complexity
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/UnsentRequestOptionRefusal.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6545 — Fix CI quality gate UnsentRequestOptionRefusal.HttpOptionOf complexity

## Goal

CI's `Quality gates (windows-latest)` passes again: `UnsentRequestOptionRefusal.HttpOptionOf` is within the complexity gate.

## Context

CI run 47890300781 on `097c31080a` (2026-12-07) failed `Quality gates (windows-latest)` with one member, `UnsentRequestOptionRefusal.HttpOptionOf(HttpRequestOptions) is outside a gate: complexity`, added by BL-6527 (EXT-170). Its lane skipped the Abstractions measure (it runs over 45 minutes). No behaviour change; `CodeMetricsConfig.txt` unchanged.

## Acceptance criteria

- [x] `HttpOptionOf` is split into one small helper per option family, each at complexity well under 10, with the same answers.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Protocol.Abstractions.UnitTests`.
- [x] The next CI `Quality gates (windows-latest)` lists no `UnsentRequestOptionRefusal` member.

## Notes

- 2026-12-07: split into CookieOptionOf, UserAgentOptionOf and RefererOptionOf joined by `??` (same order, same answers). Abstractions tests 1823 passed. The last criterion is ticked when CI's quality job on the pushed commit is green; the task stays in Doing until then.- 2026-12-07: CI run 47897752622 on `8208032697` passed `Quality gates (windows-latest)` with no failing member, and Windows, Linux and macOS `Build and test`; merged to master in PR #475.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 9e264ce3 4e8425d8 17d69528.
- 2026-12-07: Doing -> Done. CI quality gate green on 8208032697 (run 47897752622)
