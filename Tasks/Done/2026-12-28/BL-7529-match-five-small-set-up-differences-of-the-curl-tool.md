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
completed: 2026-12-28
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

- [x] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Fixed by session lane 3 on 2026-12-28 in 98f3530f90. The `--libcurl -` item is not done here: it belongs to BL-7519, which lane 4 handles.

Measured with curl 8.24.0 on Windows and Linux:

- `-T file` with a URL without a host (`http://`, `ftp://`, `file:`, `http:/`, `#f`): exit 3, `URL using bad/illegal format or missing URL`, and the run ends. `file:///` goes on. BL-7194 fixed the refusal at the same time; its line is kept.
- `%{url_effective}` is empty for every `-O` refusal, and for a refused option value when the URL as given has no scheme or does not parse.
- `-Z`: a transfer of the first batch refused while it is set up starts none. Each earlier one is reported with the code and libcurl's own text, the refused one last, later ones not at all. A refused `-G` query prints no line for earlier transfers of its own option group only.
- `-O` with `--disallow-username-in-url` and a user name in the URL: exit 67 as for the transfer, not 3 for the file name, and with `-Z --create-dirs` the
  directories come first. A `--create-dirs` directory that cannot be made: `-w` prints no file name, effective URL or scheme, and -1 for both identifiers.
  Both found by the comparison.
- A reply without a status line on a reused connection is `Invalid status line`, with and without `--http0.9`, and `-v` has curl's three lines for it.

Different and left, all rare:

- Past the first `-Z` batch curl repeats a refused transfer for ever (now in `Known-Upstream-Curl-Defects.md`); Curl reports it once. For a refused option value there it gives 43 where curl gives the first failure's code, and also reports the transfer after it.
- Without `-Z`, a refused option value together with a failing `-D`, `-F` or `--create-dirs`, and `-O` on a bad URL together with a failing `-D`: curl reports the file first, Curl the other.
- `--etag-save` in a directory that cannot be made: curl prints no `-w` text, Curl does.
- `--retry -x h:1 -U a%00:b` on a URL that does not parse: curl refuses the option, Curl the URL.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
- 2026-12-28: Doing -> Done. CI run 52302227845 passed
