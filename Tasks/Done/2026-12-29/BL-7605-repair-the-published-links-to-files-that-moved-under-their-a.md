---
id: BL-7605
title: Repair the published links to files that moved under their area folders
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [.github/release/New-ResourcesJson.ps1, .github/release/Test-ResourcesJson.ps1, .github/site]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7605 — Repair the published links to files that moved under their area folders

## Goal

Every link to a file of this repository that Curl publishes opens that file.

## Context

Found by lane 5 in BL-7600. The projects moved under their solution folders (ADR-1540), but the `docs` addresses that `.github/release/New-ResourcesJson.ps1` writes into `resources.json`, and `.github/site/mcp/index.html`, still name `blob/master/Curl.Mcp/README.md`, `Curl.Api/` and `Libcurl/`. The next full release publishes them.

## Acceptance criteria

- [x] Every `blob/master/`, `tree/master/` and `raw` address of this repository in `.github/`, `README.md`, `DOWNLOAD.md`, `llms.txt`, the package READMEs, project files and installers names a file or folder that exists; the list of what was checked is in Notes.
- [x] `Test-ResourcesJson.ps1` fails when a `docs` address names a file that the repository does not have, and is seen to fail on one.
- [x] Nothing under `Audit/`, `Gap/` or in a guard file is changed; a dead link there is named in Notes.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Checked: the tracked files under `.github/`, every `README.md`, `DOWNLOAD.md`, `llms.txt`, both installers and every `*.csproj`, `*.props`, `*.targets` and `server.json`, for `blob/`, `tree/`, `raw` and `raw.githubusercontent.com` addresses of this repository, each against the branch it names.
- Repaired: five `docs` addresses in `New-ResourcesJson.ps1` and one link in `.github/site/mcp/index.html`.
- Also repaired: the relative links of the four packed READMEs were dead after the move; they are now full `blob/master/` addresses, which nuget.org can open. One link in `Curl.Api.UnitLibrary/README.md` is repaired too.
- Left: `.github/gaps/fixtures/*.json` name made-up findings on the `gap` branch; they are test data, not published links. `make-coverage-report.cs` builds its address from the commit.
- `Audit/`, `.claude/` and `ci.yml` hold no `master` address of this repository; `Gap/` holds only the same made-up `gap` branch findings, in its format document and fixtures.
- Dry run on made-up files: `Test-ResourcesJson.ps1` passed, then failed with the old `Libcurl/README.md` address put back.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 09d7d537 bb51a524 2fa075f0 efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52572380273 passed
