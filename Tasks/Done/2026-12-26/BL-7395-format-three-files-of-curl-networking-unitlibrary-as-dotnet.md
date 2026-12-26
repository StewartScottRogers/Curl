---
id: BL-7395
title: Format three files of Curl.Networking.UnitLibrary as dotnet format asks
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/CapsuleDatagramChannel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltCertificateVerifier.cs, Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslCommonNameRefusal.cs]
requirement: none
created: 2026-12-25
completed: 2026-12-26
---
# BL-7395 — Format three files of Curl.Networking.UnitLibrary as dotnet format asks

## Goal

`dotnet format --verify-no-changes` reports nothing for `Curl.Networking.UnitLibrary`.

## Context

`dotnet format` reports `CapsuleDatagramChannel.cs`, `HandBuiltCertificateVerifier.cs` and `OpenSslCommonNameRefusal.cs`.

## Acceptance criteria

- [x] `dotnet format --verify-no-changes` is clean for the project.
- [x] `git diff` shows only what the formatter changed.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Commit ffdaa9a020: the only change is the final newline of each of the three files. Networking unit tests 7668 passed, 39 skipped; quality gates 0 failing members; `dotnet format --verify-no-changes` clean.

## Log

- 2026-12-25: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: 30ccdf29 018d23e7 c271975f.
- 2026-12-26: Doing -> Done. CI run 51906224883 passed
