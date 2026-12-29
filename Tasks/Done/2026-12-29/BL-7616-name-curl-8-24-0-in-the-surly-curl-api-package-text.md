---
id: BL-7616
title: Name curl 8.24.0 in the Surly.Curl.Api package text
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Api/Curl.Api/README.md]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7616 — Name curl 8.24.0 in the Surly.Curl.Api package text

## Goal

Every packed README names the curl version that Curl matches, 8.24.0.

## Context

Found by the shift-end review of 2026-12-29 (`347077159a..e70289edee`) by reading the code; not reproduced yet. `Hosts/Api/Curl.Api/README.md:3` says 8.22.0, the Libcurl README 8.24.0. The text ships in `Surly.Curl.Api`, and a published version cannot be changed.

## Acceptance criteria

- [x] Every text that ships in a package, an archive or on a download page is searched for an older target version, and each is right.
- [x] A test or build check fails when a packed README names another version than the one `curl -V` gives.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Searched: the packed READMEs and csproj descriptions, `server.json`, the root `README.md` (in each curl archive), `DOWNLOAD.md`, `llms.txt`, the site pages, the `resources.json` texts, `--manual`, `--ai-help` and string literals in production code.
- Wrong and repaired: `Surly.Curl.Api`'s README said 8.22.0; the Libcurl README's `Options` line named 8.22.0 (its 327 option names equal those of 8.24.0's `easyoptions.c`; types and values were not compared).
- Right and left: "since" and "added in" lines (`--manual`, the SMB extension's and `--ai-help`'s), and XML doc comments, which name the curl a behaviour was measured on or a table was generated from. The XML comments were not re-measured one by one.
- The check is a test in `SurlyPackageMetadataTests`, seen failing before the README repair.
- No library's code changed, so `Measure-CodeQuality.ps1` was not run.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 1777c294 1785e165 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52610829716 passed
