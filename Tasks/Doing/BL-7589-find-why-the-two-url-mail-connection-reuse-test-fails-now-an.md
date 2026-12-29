---
id: BL-7589
title: Find why the two-URL mail connection reuse test fails now and then
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/ReusedStartTlsCertificateCheckTests.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7589 — Find why the two-URL mail connection reuse test fails now and then

## Goal

`RunAsync_TwoUrlsWithoutACheck_ReuseTheSecuredConnectionOnlyOverFtp` gives the same result on every run, and a fault in Curl behind it is fixed.

## Context

Its `smtp` case failed once on 2026-12-28 in a full local run by lane 3 (BL-7581), on a busy computer. It uses no proxy, passed 6 of 6 alone and passed in two later full runs. The cause is not known: it may be the test's stand-in server or a race in how Curl decides to reuse a connection.

## Acceptance criteria

- [ ] The cause is named in Notes from a reproduced failure, or Notes give the number of runs under load that did not reproduce it.
- [ ] When the cause is in Curl, it is fixed there and a unit test pins it; when it is in the test, the test no longer depends on timing and still fails if reuse is wrong.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: d3c72133 6e047156 c271975f efc6e1b7.
