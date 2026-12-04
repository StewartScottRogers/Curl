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
completed:
---
# BL-6344 — Run upstream case 506 through the manual runner and add it to the passing list or record why not

## Goal

Upstream case 506 (program lib506, already ported as `Lib506`) is either listed in `PassingUpstreamCases.txt` or has a measured reason recorded for staying out.

## Context

The gap run 2026-12-03_1618 reported 160 cases as "libtest program not ported". On review of the repository, that was a measurement artefact: 156 of those programs have a `LibNNNN.cs` in `Curl.Conformance.LibTest.UnitLibrary`, and `lib520`, `lib524`, `lib542` (`LibOneVerboseTransfer`) and `cli_ev_download` (`CliEvDownload`) are ported too. 159 of the 160 cases are already in `Curl.Conformance.UnitTests/PassingUpstreamCases.txt`; only 506 is not. Lib506 and its tests exist (`Curl.Conformance.LibTest.UnitTests/Lib504To509Tests.cs`).

## Acceptance criteria

- [ ] `CURL_UPSTREAM_CASE=506` run with `--filter "TestCategory=Manual"` on Curl.Conformance.UnitTests, and the result stated in Notes.
- [ ] When it passes, `506` is added in order to `PassingUpstreamCases.txt` and the ratchet test is green; when it does not, Notes give the measured reason and the case stays out (a product fix beyond a few lines is filed as its own task instead).
- [ ] `dotnet build -warnaserror` clean and the Curl.Conformance.UnitTests fast tests green.

## Notes

## Log

- 2026-12-03: Created.
