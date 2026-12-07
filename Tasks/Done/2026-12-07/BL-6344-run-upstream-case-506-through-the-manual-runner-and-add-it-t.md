---
id: BL-6344
title: Run upstream case 506 through the manual runner and add it to the passing list or record why not
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
model: sonnet
created: 2026-12-03
completed: 2026-12-03
---
# BL-6344 — Run upstream case 506 through the manual runner and add it to the passing list or record why not

## Goal

Upstream case 506 (program lib506, already ported as `Lib506`) is either listed in `PassingUpstreamCases.txt` or has a measured reason recorded for staying out.

## Context

The gap run 2026-12-03_1618 reported 160 cases as "libtest program not ported". On review of the repository, that was a measurement artefact: 156 of those programs have a `LibNNNN.cs` in `Curl.Conformance.LibTest.UnitLibrary`, and `lib520`, `lib524`, `lib542` (`LibOneVerboseTransfer`) and `cli_ev_download` (`CliEvDownload`) are ported too. 159 of the 160 cases are already in `Curl.Conformance.UnitTests/PassingUpstreamCases.txt`; only 506 is not. Lib506 and its tests exist (`Curl.Conformance.LibTest.UnitTests/Lib504To509Tests.cs`).

## Acceptance criteria

- [x] `CURL_UPSTREAM_CASE=506` run with `--filter "TestCategory=Manual"` on Curl.Conformance.UnitTests, and the result stated in Notes.
- [x] When it passes, `506` is added in order to `PassingUpstreamCases.txt` and the ratchet test is green; when it does not, Notes give the measured reason and the case stays out (a product fix beyond a few lines is filed as its own task instead).
- [x] `dotnet build -warnaserror` clean and the Curl.Conformance.UnitTests fast tests green.

## Notes

2026-12-03: `CURL_UPSTREAM_CASE=506` with `--filter "TestCategory=Manual"` ran: verdict Skipped (Inconclusive), "test506 is skipped: the case needs Curl without the feature threaded-resolver". Upstream test506 has `!threaded-resolver` in its features; Curl reports threaded-resolver, so the runner skips it by design. 506 stays out of `PassingUpstreamCases.txt`; Lib506 itself is ported and unit tested. Not a product gap, so no fix filed.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: efb3c9a4 c27dfe13 b4edae8b.
- 2026-12-03: Doing -> Done. 506 measured: skipped by the runner (needs no threaded-resolver); stays off the passing list
