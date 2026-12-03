---
id: BL-6300
title: Port libtest 2095 and pass upstream cases 2095 and 1689 on Linux
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Conformance.LibTest.UnitLibrary/Lib2095.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed:
---
# BL-6300 — Port libtest 2095 and pass upstream cases 2095 and 1689 on Linux

## Goal

Upstream cases test2095 and test1689 pass through the conformance harness on Linux and are listed in `PassingUpstreamCases.txt`.

## Context

This is a follow-up from BL-6283 (deferred 2026-12-03, commit `bfe57f844a`). On Windows, both cases are correctly gated, by `!Schannel` and `Debug !win32`.

- **test2095** is skipped on every platform because libtest program 2095 is not ported. Port it from `tests/libtest/lib2095.c` at the curl-8_23_0 tag. It is one file that registers itself in the `LibTestPrograms` table.
- **test1689** has a styled-output stand-in, but nobody has run it on a real Unix. With the harness forced to Unix on Windows, it failed only because the styling code still detects Windows.

WSL Ubuntu on this machine has a .NET SDK 10.0.404 under `~/.dotnet10`, as BL-6272 found. Run `Curl.Conformance.UnitTests` there with `CURL_UPSTREAM_CASE=<n>` and `--filter "TestCategory=Manual"`.

## Acceptance criteria

- [ ] Libtest 2095 is ported with unit tests, and upstream test2095 passes through the manual runner (in WSL if it is gated off on Windows). The case is in `PassingUpstreamCases.txt`.
- [ ] Upstream test1689 passes through the manual runner in WSL and is in `PassingUpstreamCases.txt`. Or Notes give the measured reason it cannot, and the case stays out.
- [ ] `dotnet build -warnaserror` is clean, the Conformance fast tests are green on Windows, and every changed library's own test project with the quality collector shows the changed members passing.

## Notes

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 5455ac83 2bdbe08e 43ed1f19.
