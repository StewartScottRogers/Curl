---
id: BL-6921
title: Fix CI failure job Build and test (ubuntu-latest): Cgr223 garbage-record read pins one OpenSSL version's error code
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/Cgr223Tests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6921 — Fix CI failure job Build and test (ubuntu-latest): Cgr223 garbage-record read pins one OpenSSL version's error code

## Goal

The Linux row of the Cgr223 garbage-record read test holds on any OpenSSL version, so CI on ubuntu-latest is green.

## Context

CI run 50466553381 at 282c6a1c9e failed on ubuntu-latest: the runner's OpenSSL reports error:0A000139 (record layer failure) where BL-6910 (ADR-1664) pinned 0A000119 from a container probe. Product behaviour (pass OpenSSL's own error string through) is intended; the test pinned a version-specific code. FitnessStd497Tests.cs pins the exact 0A000119 formatting platform-independently.

## Acceptance criteria

- [x] The Linux expectation in Cgr223Tests.cs pins only Curl's own text, not the OpenSSL error code.
- [x] A platform-independent unit test still pins the exact 0A000119 formatting.
- [x] Curl.Networking.UnitTests fast tests pass and the build is clean with -warnaserror.

## Notes

The Linux branch does not run on Windows; build is clean and 5915 fast tests pass here. FitnessStd497Tests line 37 already pins the exact 0A000119 formatting platform-independently.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: 83dad049 81a755eb f2413aab.
- 2026-12-19: Doing -> Done. Linux expectation no longer pins one OpenSSL version's error code
