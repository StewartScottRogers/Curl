---
id: BL-7621
title: Word a failed -D - write on Linux as curl's OpenSSL build does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console]
requirement: none
created: 2026-12-29
completed:
---
# BL-7621 — Word a failed -D - write on Linux as curl's OpenSSL build does

## Goal

With `-D -` and stdout closed, Curl on Linux writes the error text of the platform's curl 8.24.0, and a stalled CONNECT reply under `-i` gives curl's header count.

## Context

Found by lane 4 during BL-7619; the measurements are in its Notes. The exit codes match.

1. Linux, `-D -`, stdout closed, with or without a tunnel: curl says `curl: (23) Failure writing output to destination, passed N returned 0`. Curl says `curl: Failed writing headers to -`, then `curl: (23) client returned ERROR on write of N bytes`, which is the text of curl on Windows (`DumpHeaderOutputStream`).
2. `-i`, a stalled CONNECT reply and stdout closed: both exit 28, but curl reports `%{size_header}` 34 and one header, Curl 51 and two.

## Acceptance criteria

- [ ] curl 8.24.0 is measured on Windows and Linux for both points, and Curl's text and counts are the same on each.
- [ ] Unit tests pin each platform's text.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 1251311e 81c1a307 c271975f efc6e1b7.
