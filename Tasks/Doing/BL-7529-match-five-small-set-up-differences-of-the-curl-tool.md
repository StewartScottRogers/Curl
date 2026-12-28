---
id: BL-7529
title: Match five small set-up differences of the curl tool
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.Upload.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7529 — Match five small set-up differences of the curl tool

## Goal

Five small differences from curl 8.24.0 are gone.

## Context

Found by session lane 3 on 2026-12-28 during BL-7499 and BL-7502, all measured with curl 8.24.0 on Windows and Linux; the `touches` are a guess.

- `-T a http://`: curl ends with exit 3; Curl uploads to `http://a/`.
- `%{url_effective}` is empty in curl when `-O` or `--interface if!` is refused on a URL that does not parse; Curl prints the URL.
- `-Z --interface if!` with several URLs: curl reports only the first; Curl adds an exit 42 line for each of the others.
- `--http0.9` and a reply without a status line on a reused connection: curl says `Invalid status line`, Curl `Version mismatch (from HTTP/1 to HTTP/0)`.
- `--libcurl -` without a URL writes an empty sample in curl (also in BL-7519: do it in one of the two).

## Acceptance criteria

- [ ] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
