---
id: BL-7249
title: Generated --csharp and --powershell code leaves out -z conditions and sends Basic for --digest and --ntlm without saying so
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/CodeGeneration]
requirement: none
created: 2026-12-23
completed:
---
# BL-7249 — Generated --csharp and --powershell code leaves out -z conditions and sends Basic for --digest and --ntlm without saying so

## Goal

Generated code never differs from the command line without saying so.

## Context

Found while fixing BL-7188. Read in GeneratedRequest.cs only, not measured: -z conditions are not carried into the generated request, and --digest, --ntlm and --negotiate credentials are written as Basic. ADR-1800 says how a request that cannot be written is refused.

## Acceptance criteria

- [ ] For -z, --digest, --ntlm and --negotiate the generated program does what curl does, or refuses, or names what was left out; it never sends Basic where curl would not.
- [ ] A focused unit test in each changed library's own `.UnitTests` project pins the behaviour.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 4136c534 892cfaac c271975f.
