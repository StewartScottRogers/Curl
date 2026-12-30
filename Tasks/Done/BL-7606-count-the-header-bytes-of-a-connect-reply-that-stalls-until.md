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
completed: 2026-12-30
---
# BL-7606 — Count the header bytes of a CONNECT reply that stalls until --connect-timeout as curl does

## Goal

When a proxy's CONNECT reply stalls until `--connect-timeout`, `%{size_header}` and `%{num_headers}` are curl 8.24.0's.

## Context

Left over from BL-7599, whose Notes hold the measurements. For an FTP data connection curl reports `%{size_header}` 51 and Curl 59, with one more header line in Curl; an `http` transfer through `-p` differs the same way, 32 against 40. The CONNECT reader in `Curl.Networking` counts the unfinished part.

## Acceptance criteria

- [x] curl 8.24.0 is measured on Windows and Linux for a reply that stalls inside the status line, inside a header line, after a whole line and before the blank line, for `http` with `-p` and for an FTP data connection, and Curl's counts are the same.
- [x] The BL-7587 and BL-7599 cases still match.
- [x] Unit tests pin the counts.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Commit: the `fix(networking): BL-7606` commit. Cause: a CONNECT reply a time limit cut short counted every ended line; curl 8.24.0 takes a line only once a byte of the next has arrived that does not fold onto it. ADR-2037 amended; no new ADR.
- Measured 2026-12-29, curl 8.24.0 official Windows build and `curlimages/curl:8.24.0`, `-p -x`, `-m 2`, `http` and an FTP data connection, `-D -`: stall inside the status line, after it, inside a header line, after a whole line, before the blank line, and after a folded line. `%{size_header}`, `%{num_headers}` and `%{http_connect}` are the same on all three. `http` with `-i` too.
- The BL-7587 and BL-7599 cases: their unit tests in Networking, Engine and Console pass; not re-measured one by one.
- BL-7621's second criterion point (the CONNECT counts under `-i` and Linux `-D -`) is met by this.
- The one difference seen, `%{http_code}` 229 for curl's 000 on a stalled FTP data CONNECT, is BL-7634.
- Gates: Networking 100% lines; the one failing member found (`TakenByCurl`, a branch no input takes) was fixed, and a Networking coverage run shows it at 100% lines and branches.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 47022065 72a959b2 a14c359b c271975f efc6e1b7.
- 2026-12-30: Doing -> Done. CI run 52703436527 passed
