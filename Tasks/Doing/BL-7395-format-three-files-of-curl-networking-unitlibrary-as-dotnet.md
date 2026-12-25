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
completed:
---
# BL-7395 — Format three files of Curl.Networking.UnitLibrary as dotnet format asks

## Goal

`dotnet format --verify-no-changes` reports nothing for `Curl.Networking.UnitLibrary`.

## Context

`dotnet format` reports `CapsuleDatagramChannel.cs`, `HandBuiltCertificateVerifier.cs` and `OpenSslCommonNameRefusal.cs`.

## Acceptance criteria

- [ ] `dotnet format --verify-no-changes` is clean for the project.
- [ ] `git diff` shows only what the formatter changed.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-25: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: 30ccdf29 018d23e7 c271975f.
