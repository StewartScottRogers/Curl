---
id: BL-6597
title: Fix CI failure Parse_CacertNamingADanglingSymbolicLink_SaysDoesNotExistAndExitsWithFailedInit on Linux
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitTests/FitnessStd374Tests.cs]
requirement: none
created: 2026-12-09
completed:
---
# BL-6597 — Fix CI failure Parse_CacertNamingADanglingSymbolicLink_SaysDoesNotExistAndExitsWithFailedInit on Linux

## Goal

`FitnessStd374Tests.Parse_CacertNamingADanglingSymbolicLink_SaysDoesNotExistAndExitsWithFailedInit` passes on Windows, Linux and macOS, and pins curl 8.23.0's real line on each.

## Context

CI run 48322183879 (commit `a1d1ae9af9`, job `Build and test (ubuntu-latest)`) failed: `Assert.AreEqual($"curl: The file '{link}' provided to --cacert does not exist", result.Refusal.StandardErrorLines[0])` - strings differ in length (expected 108, actual 73), first difference at index 73, i.e. right after the link path. The test came from the STD-374 fix (Tasks/Done, `FitnessStd374Tests.cs`). Find what the Linux build prints for a --cacert dangling symlink (the expected line is what curl 8.23.0 prints - check the STD-374 task Notes for the measurement) and fix the product or the test so each platform pins curl's answer. Windows passed in the same run.

## Acceptance criteria

- [ ] The test passes on Linux (CI) with the product printing curl 8.23.0's line for a dangling --cacert symlink there.
- [ ] `dotnet build -warnaserror` is clean and the `Curl.Cli.UnitTests` fast tests are green.

## Notes

## Log

- 2026-12-09: Created.
