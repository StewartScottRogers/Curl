---
id: BL-6417
title: --create-dirs creates the output directories even when the URL is malformed (exit 3), as System32 curl 8.23.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6417 — --create-dirs creates the output directories even when the URL is malformed (exit 3), as System32 curl 8.23.0 does

## Goal

`curl --create-dirs -o d/e/f.txt "http://127.0.0.1:$Port/x"` (a URL whose port does not parse) creates `d/e` and exits 3, as the reference does; Curl exits 3 and creates nothing.

## Context

Seen while measuring BL-6384 on 2026-12-04: System32 curl 8.23.0 run with `-s --create-dirs -o <dir>日本語.txt "http://127.0.0.1:$Port/x"` (literal `$Port`) exited 3 and left `<dir>日本語` behind; Curl's built `curl.exe` exited 3 with no directory. Measure on Linux too (the OpenSSL build) and check `tool_operate.c` for where the directories are made before the URL is parsed.

## Acceptance criteria

- [x] A focused unit test in `Curl.Console.UnitTests` pins the directories created for a malformed URL with `--create-dirs`, matching the measured reference on each platform.
- [x] Build clean; fast tests green; quality gates hold for Curl.Console.

## Notes

Measured 2026-12-05 with System32 curl 8.23.0 on Windows (`-s --create-dirs -o d/e/f.txt URL`): a port that does not parse (`$Port`, 99999), `http://a b/x`, `-G` with a bad URL and a malformed `--resolve` all exit 3 or 49 and leave `d/e`; a `[bad` glob and a scheme-less unsupported URL differ (the glob fails before, `nosuch://` exits 1 after). Curl now creates the `-o` directories first for a refused URL, a refused `-G` query and a malformed `--resolve`. `-T` of a missing file (curl: exit 26, directories made) is left for a follow-up.


## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: a48b8777 2953ebd2.
- 2026-12-05: Doing -> Done. --create-dirs makes the -o directories before a refused URL, as curl 8.23.0
