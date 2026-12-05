---
id: BL-6421
title: --create-dirs makes the output directories when -T names a missing file (exit 26), as curl 8.23.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6421 — --create-dirs makes the output directories when -T names a missing file (exit 26), as curl 8.23.0 does

## Goal

`curl --create-dirs -o a/b/out -T missing.txt <url>` creates the directories `a/b` before exiting 26 (read error), exactly as curl 8.23.0 does.

## Context

Found while doing BL-6417 (d3856a9d02). The reference, `C:\Windows\System32\curl.exe` 8.23.0, creates the `-o` directories before exiting 26 for `-T missing.txt`; Curl creates none. Start in `Hosts/Curl/Curl.Console/CurlCommandRunner.cs`. Measure with `Record-CurlExchange.ps1` before pinning.

## Acceptance criteria

- [x] With `--create-dirs -o <newdir>/out -T <missing file>`, Curl exits 26 and `<newdir>` exists afterwards, as curl 8.23.0 leaves it (measured with `Record-CurlExchange.ps1`).
- [x] A focused unit test in `Curl.Console.UnitTests` pins it, platform-neutral.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 9e241ee1 58ceb70a efc6e1b7.
- 2026-12-05: Measured System32 curl 8.23.0: -s --create-dirs -o a/b/out -T missing.txt exits 26 and leaves a/b; also under --output-dir; none without -o. Curl now calls CreateOutputDirectoriesBeforeRefusingAsync on the cannot-open path. Tests in CurlCommandRunnerCreateDirsRefusedUrlTests; build clean, Curl.Console.UnitTests 3674 pass, quality 0 failing.
- 2026-12-05: Doing -> Done. --create-dirs makes -o directories before exit 26 for a missing -T file
