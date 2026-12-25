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
completed: 2026-12-23
---
# BL-7249 — Generated --csharp and --powershell code leaves out -z conditions and sends Basic for --digest and --ntlm without saying so

## Goal

Generated code never differs from the command line without saying so.

## Context

Found while fixing BL-7188. Read in GeneratedRequest.cs only, not measured: -z conditions are not carried into the generated request, and --digest, --ntlm and --negotiate credentials are written as Basic. ADR-1800 says how a request that cannot be written is refused.

## Acceptance criteria

- [x] For -z, --digest, --ntlm and --negotiate the generated program does what curl does, or refuses, or names what was left out; it never sends Basic where curl would not.
- [x] A focused unit test in each changed library's own `.UnitTests` project pins the behaviour.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Reproduced by the new tests (12 failed before the fix). Cause: `GeneratedRequest` wrote `Basic` for any credentials and never read
`ITransferContext.TimeCondition`. Now ADR-1876: `Authorization` is written only where curl sends one before any challenge (also covers
`--anyauth`, `--aws-sigv4`, `--httpsig`); otherwise a comment names what was left out. `-z` is written as its header, and a comment says
the response is not checked. Not handled: on Windows curl refuses a `-z` date outside 1969-12-31 12:00 to 3001-01-01 (exit 43); the code
sends it. Gates: 100/100, 0 failing; unit 72 passed 1 skipped; Composition 90; Conformance.Extended 1751 passed 1 skipped.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 4136c534 892cfaac c271975f.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
