---
id: BL-7269
title: Wrap the -v warning for an output file that could not be opened as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/OutputFileOpenFailureTransferEvents.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.TransferEvents.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7269 — Wrap the -v warning for an output file that could not be opened as curl does

## Goal

Under `-v`, the `Warning: Failed to open the file` line that comes before `* client returned ERROR on write of N bytes` is wrapped at the terminal width, as curl 8.24.0 wraps it.

## Context

Found by BL-7229. Measured on Windows on 2026-12-23 with curl 8.24.0 and the built Curl, `-v -O -J --output-dir <long path>` with a `Content-Disposition` name already taken: curl wraps the warning over three `Warning:` lines; Curl writes it on one. `OutputFileOpenFailureTransferEvents.WriteWarning` writes the line unwrapped; other paths use `WarningLineWrapper`.

## Acceptance criteria

- [ ] A focused unit test in `Curl.Console.UnitTests` pins the wrapped lines for a long path.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 91171dff c271975f.
