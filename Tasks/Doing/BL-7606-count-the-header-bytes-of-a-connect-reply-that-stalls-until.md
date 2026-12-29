---
id: BL-7606
title: Count the header bytes of a CONNECT reply that stalls until --connect-timeout as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7606 — Count the header bytes of a CONNECT reply that stalls until --connect-timeout as curl does

## Goal

When a proxy's CONNECT reply stalls until `--connect-timeout`, `%{size_header}` and `%{num_headers}` are curl 8.24.0's.

## Context

Left over from BL-7599, whose Notes hold the measurements. For an FTP data connection curl reports `%{size_header}` 51 and Curl 59, with one more header line in Curl; an `http` transfer through `-p` differs the same way, 32 against 40. The CONNECT reader in `Curl.Networking` counts the unfinished part.

## Acceptance criteria

- [ ] curl 8.24.0 is measured on Windows and Linux for a reply that stalls inside the status line, inside a header line, after a whole line and before the blank line, for `http` with `-p` and for an FTP data connection, and Curl's counts are the same.
- [ ] The BL-7587 and BL-7599 cases still match.
- [ ] Unit tests pin the counts.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 47022065 72a959b2 a14c359b c271975f efc6e1b7.
