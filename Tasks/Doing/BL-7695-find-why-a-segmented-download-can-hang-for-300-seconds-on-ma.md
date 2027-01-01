---
id: BL-7695
title: Find why a segmented download can hang for 300 seconds on macOS
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Api]
requirement: none
created: 2027-01-01
completed:
---
# BL-7695 — Find why a segmented download can hang for 300 seconds on macOS

## Goal

A segmented download through Curl.Api ends with a result or an error; it cannot wait for ever.

## Context

Reported by the Surly Cookbook Author on 2027-01-01 (message 20270101T074450Z), from Surly Documentation/Working/Flaky-Recipes.md. Recipe segments-download-a-file-in-parallel-ranges-in-csharp hangs 300 s on macOS and prints nothing (4 runs, last Surly CI run 52204266596); the .NET runtime itself was stuck.

## Acceptance criteria

- [ ] The Notes say which code path could hang, or what was ruled out and how.
- [ ] A unit test fails without the fix and passes with it, or the Notes say why no defect in Curl was found.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 789ff1f8 b37c5107.
