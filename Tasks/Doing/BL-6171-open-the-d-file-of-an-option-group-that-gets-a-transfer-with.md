---
id: BL-6171
title: Open the -D file of an option group that gets a transfer with no URL after a skipped --etag-save glob
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6162]
touches: [Curl.Console/CurlCommandRunner.NoUrlTransfers.cs, Curl.Console.UnitTests/CurlCommandRunnerEtagSkippedTransferTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6171 — Open the -D file of an option group that gets a transfer with no URL after a skipped --etag-save glob

## Goal

A `-D` file of an option group that gets a transfer with no URL is opened as curl 8.22.0 opens it.

## Context

BL-6162 added those transfers (`CurlCommandRunner.NoUrlTransfers.cs`, ADR-1509). curl's
`create_single` (`src/tool_operate.c`) calls `setup_headerfile` before `select_next_url` finds no
URL, so the file is created, or truncated or appended to; measured 2026-11-29:
`--etag-save nodir/x 'U/{a,a2}' --next U/b --next -D hdr.txt U/d` leaves `hdr.txt`.

## Acceptance criteria

- [ ] The command above leaves the same `hdr.txt` bytes as curl 8.22.0, measured with an existing file too.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [ ] ADR-1509's "Not copied yet" section states what is true afterwards.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 89b318da 6062d7e5 584a4d46 3d836d5e.
