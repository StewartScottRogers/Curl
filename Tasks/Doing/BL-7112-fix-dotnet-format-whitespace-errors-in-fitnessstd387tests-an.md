---
id: BL-7112
title: Fix dotnet format whitespace errors in FitnessStd387Tests and FitnessStd417Tests
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/FitnessStd387Tests.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd417Tests.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7112 — Fix dotnet format whitespace errors in FitnessStd387Tests and FitnessStd417Tests

## Goal

`dotnet format Hosts/Curl/Curl.Console.UnitTests --verify-no-changes` is clean.

## Context

Measured 2026-12-22 (BL-7004): it reports WHITESPACE errors at `FitnessStd387Tests.cs(58,6)` and `FitnessStd417Tests.cs(43,21)`, exit 2.

## Acceptance criteria

- [ ] `dotnet format Hosts/Curl/Curl.Console.UnitTests --verify-no-changes` exits 0.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 2d409bcf.
